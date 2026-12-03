using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Payments.Queries.GetPaymentGateways;
using ParkingApp.Domain.Common.Enums;
using ParkingApp.Infrastructure.Payments;

namespace ParkingApp.Tests;

/// <summary>
/// Fonepay dynamic QR, against a fake FoneBiz API (Fonepay has no sandbox,
/// so a real call moves real money). Checks the login → QR sequence, the
/// header and token quirks, token reuse, and that riders never see Fonepay.
/// </summary>
public class FonepayTests
{
    private const string Reference = "3f2a9c1e-7b4d-4e0a-9c55-2d1b8e6f4a10";

    private static readonly FonepaySettings Settings = new()
    {
        Username = "user",
        Password = "secret",
        CorporateCode = "X7PB5BG",
        LinkedMerchantId = 2027332,
        SubMerchantId = 345678,
        TerminalId = 234567
    };

    private static string LoginOk(string token = "abc123", int expireTime = 31200)
        => JsonSerializer.Serialize(new { accessToken = $"BEARER {token}", expireTime });

    private const string QrOk = """
        { "message": "Dynamic QR code generated", "code": "0", "isSuccess": true,
          "data": { "success": true, "qrMessage": "000201010212QRSTRING", "amount": 150.5, "websocketId": "ws-1" } }
        """;

    [Fact]
    public async Task One_call_logs_in_then_returns_the_qr_for_the_staff_screen()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK, LoginOk()), (HttpStatusCode.OK, QrOk));
        var gateway = Create(fonepay);

        var handoff = await gateway.InitiateAsync(Reference, 15050, "Walk-in", PaymentFlowEnum.Prepaid, null, null, null);

        Assert.Equal(PaymentHandoffModeEnum.QrCode, handoff.Mode);
        Assert.Equal("000201010212QRSTRING", handoff.Payload);
        Assert.Equal(Reference, handoff.GatewayPaymentId);

        Assert.Equal(2, fonepay.Requests.Count);
        var login = fonepay.Requests[0];
        Assert.EndsWith("/corporate/auth/authentication/corporate-login", login.Url);
        Assert.Null(login.Authorization);
        Assert.Equal("X7PB5BG", login.Body.GetProperty("corporateCode").GetString());

        var qr = fonepay.Requests[1];
        Assert.EndsWith("/corporate/api/v1/merchant-collection/linked-merchants/2027332/qr/dynamic", qr.Url);
        Assert.Equal("Bearer abc123", qr.Authorization); // login said "BEARER abc123"
        Assert.Equal("https://fonebiz.fonepay.com", qr.Origin);
        Assert.Equal("https://fonebiz.fonepay.com/", qr.Referer);
        Assert.Equal(150.5m, qr.Body.GetProperty("amount").GetDecimal()); // rupees, not paisa
        Assert.Equal("3F2A9C1E7B4D", qr.Body.GetProperty("remarks").GetString());
        Assert.Equal(345678, qr.Body.GetProperty("subMerchantId").GetInt64());
        Assert.Equal(234567, qr.Body.GetProperty("terminalId").GetInt64());
    }

    [Fact]
    public async Task Requests_carry_a_content_length_not_a_chunked_body()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK, LoginOk()), (HttpStatusCode.OK, QrOk));

        await Create(fonepay).InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null);

        // FoneBiz answers a chunked (length-less) body with a bare 500.
        Assert.All(fonepay.Requests, r => Assert.True(r.ContentLength > 0));
        // ...and a login without a User-Agent the same way.
        Assert.All(fonepay.Requests, r => Assert.Equal(FonepayPaymentGateway.UserAgent, r.UserAgent));
    }

    [Fact]
    public async Task The_token_is_reused_until_it_expires()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK, LoginOk()), (HttpStatusCode.OK, QrOk), (HttpStatusCode.OK, QrOk));
        var gateway = Create(fonepay);

        await gateway.InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null);
        await gateway.InitiateAsync(Reference, 10000, "b", PaymentFlowEnum.Overstay, null, null, null);

        Assert.Equal(3, fonepay.Requests.Count); // one login, two QRs
    }

    [Fact]
    public async Task A_rejected_token_triggers_one_fresh_login_and_retry()
    {
        var fonepay = new FakeFonepay(
            (HttpStatusCode.OK, LoginOk("old")),
            (HttpStatusCode.Unauthorized, "{}"),
            (HttpStatusCode.OK, LoginOk("new")),
            (HttpStatusCode.OK, QrOk));
        var gateway = Create(fonepay);

        var handoff = await gateway.InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null);

        Assert.Equal("000201010212QRSTRING", handoff.Payload);
        Assert.Equal("Bearer new", fonepay.Requests[3].Authorization);
    }

    [Fact]
    public async Task A_failed_qr_is_a_gateway_error_with_fonepays_message()
    {
        var fonepay = new FakeFonepay(
            (HttpStatusCode.OK, LoginOk()),
            (HttpStatusCode.OK, """{ "message": "Terminal inactive", "isSuccess": false }"""));
        var gateway = Create(fonepay);

        var ex = await Assert.ThrowsAsync<PaymentGatewayException>(() =>
            gateway.InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null));

        Assert.Contains("Terminal inactive", ex.Message);
    }

    [Fact]
    public async Task A_failed_login_is_a_gateway_error()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.Unauthorized, """{ "message": "Bad credentials" }"""));

        var ex = await Assert.ThrowsAsync<PaymentGatewayException>(() =>
            Create(fonepay).InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null));

        // Fonepay's own reason reaches the staff screen, not just the status.
        Assert.Contains("Bad credentials", ex.Message);
    }

    [Fact]
    public async Task Lookup_never_settles_a_fonepay_payment()
    {
        var status = await Create(new FakeFonepay()).LookupAsync(Reference);

        Assert.Equal(PaymentStatusEnum.Initiated, status.Status);
    }

    [Theory]
    [InlineData("BEARER abc", "abc")]
    [InlineData("Bearer abc", "abc")]
    [InlineData("abc", "abc")]
    [InlineData("  ", null)]
    public void The_scheme_is_stripped_from_the_login_token(string raw, string? expected)
        => Assert.Equal(expected, FonepayPaymentGateway.StripScheme(raw));

    [Fact]
    public async Task Riders_never_see_fonepay_but_staff_do()
    {
        var handler = new GetPaymentGatewaysQueryHandler(
            [new StubGateway(PaymentGatewayEnum.Khalti), new StubGateway(PaymentGatewayEnum.Fonepay)]);

        var rider = (await handler.Handle(new GetPaymentGatewaysQuery())).Value!;
        var staff = (await handler.Handle(new GetPaymentGatewaysQuery(ForStaff: true))).Value!;

        Assert.Equal([PaymentGatewayEnum.Khalti], rider.Gateways.Select(g => g.Gateway));
        Assert.Equal([PaymentGatewayEnum.Khalti, PaymentGatewayEnum.Fonepay], staff.Gateways.Select(g => g.Gateway));
        Assert.True(PaymentGateways.IsStaffOnly(PaymentGatewayEnum.Fonepay));
        Assert.False(PaymentGateways.IsStaffOnly(PaymentGatewayEnum.Khalti));

        // A lost Fonepay QR is drawn again for the same attempt; a Khalti
        // checkout is never re-opened that way.
        Assert.True(PaymentGateways.CanReissueHandoff(PaymentGatewayEnum.Fonepay));
        Assert.False(PaymentGateways.CanReissueHandoff(PaymentGatewayEnum.Khalti));
    }

    private static FonepayPaymentGateway Create(FakeFonepay fonepay)
        => new(
            new HttpClient(fonepay) { BaseAddress = new Uri(Settings.BaseUrl) },
            Settings,
            new FonepayTokenCache(),
            NullLogger<FonepayPaymentGateway>.Instance);

    private sealed record Recorded(string Url, string? Authorization, string? Origin, string? Referer, JsonElement Body, long? ContentLength = null, string? UserAgent = null);

    private sealed class FakeFonepay(params (HttpStatusCode Status, string Body)[] replies) : HttpMessageHandler
    {
        private int next;

        public List<Recorded> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var contentLength = request.Content?.Headers.ContentLength;
            var body = request.Content is null
                ? default
                : JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken)).RootElement.Clone();

            Requests.Add(new Recorded(
                request.RequestUri!.ToString(),
                request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("Origin", out var o) ? o.Single() : null,
                request.Headers.Referrer?.ToString(),
                body,
                contentLength,
                request.Headers.UserAgent.ToString()));

            var (status, text) = replies[next++];
            return new HttpResponseMessage(status) { Content = new StringContent(text) };
        }
    }

    private sealed class StubGateway(PaymentGatewayEnum gateway) : IPaymentGateway
    {
        public PaymentGatewayEnum Gateway => gateway;

        public Task<PaymentHandoffRequest> InitiateAsync(string reference, long amountPaisa, string description,
            PaymentFlowEnum flow, string? customerName, string? customerEmail, string? customerPhone,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<GatewayPaymentStatus> LookupAsync(string gatewayPaymentId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
