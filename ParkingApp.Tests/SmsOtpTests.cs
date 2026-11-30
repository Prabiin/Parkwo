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
    public void An_otp_test_send_requires_a_template()
    {
        var validator = new SendSmsCommandValidator();

        var result = validator.Validate(new SendSmsCommand(
            "9812345678", null, null, null, null, "text", "otp"));

        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("template_id", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_raw_transactional_test_send_is_allowed_without_a_template()
    {
        var validator = new SendSmsCommandValidator();

        var result = validator.Validate(new SendSmsCommand(
            "+977-98-1234-5678", "Your parking is booked.", null, null, null, "text", "transactional"));

        Assert.True(result.IsValid);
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

        Assert.Equal("v2/sms/send", client.Path);
        Assert.False(client.UseConsoleKey);
        Assert.Equal("9812345678", client.Payload!["to"]);
        Assert.Equal("otp", client.Payload["message_type"]);
        Assert.Equal(templateId.ToString(), client.Payload["template_id"]);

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
            new NestSmsSettings { ConsoleApiKey = "nsms_test_key" },
            NullLogger<NestSmsClient>.Instance);

        await client.GetAsync(
            "v1/sms/dlr/550e8400-e29b-41d4-a716-446655440000",
            useConsoleKey: true,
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

    private sealed class FakeNestSmsClient(NestSmsResponse? response = null) : INestSmsClient
    {
        public string? Path { get; private set; }

        public bool UseConsoleKey { get; private set; }

        public IReadOnlyDictionary<string, object?>? Payload { get; private set; }

        public Task<NestSmsResponse> PostAsync(
            string path,
            IReadOnlyDictionary<string, object?> payload,
            bool useConsoleKey,
            CancellationToken cancellationToken = default)
        {
            Path = path;
            Payload = payload;
            UseConsoleKey = useConsoleKey;
            return Task.FromResult(response ?? new NestSmsResponse(
                200, JsonSerializer.SerializeToElement(new { success = true }), "live"));
        }

        public Task<NestSmsResponse> GetAsync(
            string path,
            bool useConsoleKey,
            IReadOnlyDictionary<string, string?>? query = null,
            CancellationToken cancellationToken = default)
        {
            Path = path;
            UseConsoleKey = useConsoleKey;
            return Task.FromResult(response ?? new NestSmsResponse(
                200, JsonSerializer.SerializeToElement(new { success = true }), "test"));
        }
    }
}
