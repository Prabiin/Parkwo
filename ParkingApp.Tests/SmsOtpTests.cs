using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using ParkingApp.Application.Auth.Interfaces;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Sms.Commands;
using ParkingApp.Infrastructure.Sms;

namespace ParkingApp.Tests;

public class SmsOtpTests
{
    [Fact]
    public void A_test_send_needs_a_message()
    {
        var validator = new SendSmsCommandValidator();

        var result = validator.Validate(new SendSmsCommand("9812345678", "  "));

        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("Message is required"));
    }

    [Fact]
    public void A_test_send_needs_only_a_number_and_a_message()
    {
        var validator = new SendSmsCommandValidator();

        var result = validator.Validate(new SendSmsCommand("+977-98-1234-5678", "Your parking is booked."));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("Your parking is booked.", 720)]
    [InlineData("तपाईंको पार्किङ बुक भयो।", 402)]
    [InlineData("Booked at Thamel पार्किङ", 402)]
    public void The_length_limit_follows_the_text(string message, int expected)
        => Assert.Equal(expected, SendSmsCommandValidator.MaxLengthFor(message));

    [Fact]
    public void A_nepali_message_over_402_characters_is_rejected()
    {
        var validator = new SendSmsCommandValidator();

        var result = validator.Validate(new SendSmsCommand("9812345678", new string('क', 403)));

        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("403 of 402"));
    }

    [Theory]
    [InlineData("nsms_liv_abc", "live")]
    [InlineData("nsms_test_abc", "test")]
    [InlineData("something_else", "unknown")]
    [InlineData(null, "none")]
    public void The_key_type_is_read_from_its_prefix(string? key, string expected)
        => Assert.Equal(expected, NestSmsSettings.KeyTypeOf(key));

    [Fact]
    public async Task The_console_and_the_otp_sender_use_the_same_key()
    {
        var settings = new NestSmsSettings { ApiKey = "nsms_liv_shared", TemplateId = Guid.NewGuid() };
        async Task<string?> KeySentBy(Func<NestSmsClient, Task> act)
        {
            using var handler = new RecordingHandler(Ok());
            using var http = new HttpClient(handler) { BaseAddress = new Uri("https://auth.nestsms.com/api/") };
            await act(new NestSmsClient(http, settings, NullLogger<NestSmsClient>.Instance));
            return handler.ApiKey;
        }

        var consoleKey = await KeySentBy(c => new SendSmsCommandHandler(c, settings, new NoopAuditWriter(), NoopDbContext.Create())
            .Handle(new SendSmsCommand("9812345678", "hello")));
        var otpKey = await KeySentBy(c => new NestSmsOtpSender(c, settings, NullLogger<NestSmsOtpSender>.Instance)
            .SendAsync("9812345678", "123456"));

        Assert.Equal("nsms_liv_shared", consoleKey);
        Assert.Equal(consoleKey, otpKey);

        static HttpResponseMessage Ok() => new(HttpStatusCode.Accepted) { Content = new StringContent("{\"success\":true}") };
    }

    [Fact]
    public void A_plain_message_of_720_characters_is_allowed()
    {
        var validator = new SendSmsCommandValidator();

        Assert.True(validator.Validate(new SendSmsCommand("9812345678", new string('a', 720))).IsValid);
    }

    [Fact]
    public async Task A_test_send_fills_the_provider_fields_itself()
    {
        var client = new FakeNestSmsClient();
        var handler = new SendSmsCommandHandler(
            client,
            new NestSmsSettings { ApiKey = "nsms_test_key", SenderId = "PARKWO" },
            new NoopAuditWriter(),
            NoopDbContext.Create());

        var result = await handler.Handle(new SendSmsCommand("9812345678", "नमस्ते"));

        Assert.True(result.IsSuccess);
        Assert.Equal("v1/sms/send", client.Path);
        Assert.Equal("transactional", client.Payload!["message_type"]);
        Assert.False(client.Payload.ContainsKey("type")); // NestSMS detects encoding itself
        Assert.Equal("PARKWO", client.Payload["sender_id"]);
        Assert.False(client.Payload.ContainsKey("template_id"));
    }

    [Fact]
    public async Task An_otp_uses_a_verified_template_and_the_live_key()
    {
        var client = new FakeNestSmsClient();
        var templateId = Guid.NewGuid();
        var sender = new NestSmsOtpSender(
            client,
            new NestSmsSettings { TemplateId = templateId, AppName = "Parkwo" },
            NullLogger<NestSmsOtpSender>.Instance);

        await sender.SendAsync("+977 98-1234-5678", "123456");

        Assert.Equal("v1/sms/send", client.Path);
        Assert.Equal("9812345678", client.Payload!["to"]);
        Assert.Equal("otp", client.Payload["message_type"]);
        Assert.Equal(templateId.ToString(), client.Payload["template_id"]);
        Assert.False(client.Payload.ContainsKey("type"));

        var variables = Assert.IsType<Dictionary<string, string>>(client.Payload["variables"]);
        Assert.Equal("123456", variables["otp"]);
        Assert.Equal("Parkwo", variables["app_name"]);
    }

    [Fact]
    public async Task A_failed_nest_sms_response_throws_so_the_handler_can_cancel_the_otp()
    {
        var client = new FakeNestSmsClient(new NestSmsResponse(
            400,
            JsonSerializer.SerializeToElement(new { success = false, error = "OTP_REQUIRES_TEMPLATE", code = "OTP_REQUIRES_TEMPLATE" }),
            "live"));
        var sender = new NestSmsOtpSender(
            client,
            new NestSmsSettings { TemplateId = Guid.NewGuid() },
            NullLogger<NestSmsOtpSender>.Instance);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendAsync("9812345678", "123456"));

        Assert.Contains("OTP_REQUIRES_TEMPLATE", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_delivery_report_query_is_appended_to_the_provider_path()
    {
        using var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true}")
        });
        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://auth.nestsms.com/api/")
        };
        var client = new NestSmsClient(
            http,
            new NestSmsSettings { ApiKey = "nsms_test_key" },
            NullLogger<NestSmsClient>.Instance);

        await client.GetAsync(
            "v1/sms/dlr/550e8400-e29b-41d4-a716-446655440000",
            query: new Dictionary<string, string?> { ["limit"] = "100", ["offset"] = "0" });

        Assert.Equal(
            "https://auth.nestsms.com/api/v1/sms/dlr/550e8400-e29b-41d4-a716-446655440000?limit=100&offset=0",
            handler.RequestUri?.ToString());
        Assert.Equal("nsms_test_key", handler.ApiKey);
    }

    private sealed class RecordingHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }

        public string? ApiKey { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            ApiKey = request.Headers.GetValues("X-API-Key").Single();
            return Task.FromResult(response);
        }
    }

    private sealed class NoopAuditWriter : ParkingApp.Application.BackOffice.Audit.IBackOfficeAuditWriter
    {
        public Task RecordAsync(string action, string entityType, Guid? entityId = null, string? details = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    /// <summary>A context whose SaveChangesAsync does nothing; the SMS handler touches nothing else.</summary>
    private class NoopDbContext : System.Reflection.DispatchProxy
    {
        public static IApplicationDbContext Create() => Create<IApplicationDbContext, NoopDbContext>();

        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args)
            => method?.ReturnType == typeof(Task<int>) ? Task.FromResult(0) : null;
    }

    private sealed class FakeNestSmsClient(NestSmsResponse? response = null) : INestSmsClient
    {
        public string? Path { get; private set; }

        public IReadOnlyDictionary<string, object?>? Payload { get; private set; }

        public Task<NestSmsResponse> PostAsync(
            string path,
            IReadOnlyDictionary<string, object?> payload,
            CancellationToken cancellationToken = default)
        {
            Path = path;
            Payload = payload;
            return Task.FromResult(response ?? new NestSmsResponse(
                200, JsonSerializer.SerializeToElement(new { success = true }), "live"));
        }

        public Task<NestSmsResponse> GetAsync(
            string path,
            IReadOnlyDictionary<string, string?>? query = null,
            CancellationToken cancellationToken = default)
        {
            Path = path;
            return Task.FromResult(response ?? new NestSmsResponse(
                200, JsonSerializer.SerializeToElement(new { success = true }), "test"));
        }
    }
}
