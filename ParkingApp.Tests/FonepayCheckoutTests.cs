using System.Net;
using System.Security.Cryptography;
using System.Text;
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
/// Fonepay Checkout (rider intent payments) against a fake Fonepay server:
/// the RSA signature (checked against the sample in Fonepay's document), the
/// login → call sequence, token reuse and refresh, the request bodies and the
/// status mapping, and that only riders are offered it.
/// </summary>
public class FonepayCheckoutTests
{
    private const string Reference = "3f2a9c1e-7b4d-4e0a-9c55-2d1b8e6f4a10";
    private const string Label = "3F2A9C1E7B4D4E0A9C552D1B8E6F4A";

    // A throwaway key made for these tests only.
    private static readonly RSA TestKey = RSA.Create(2048);
    private static readonly string PrivateKey = Convert.ToBase64String(TestKey.ExportPkcs8PrivateKey());

    private static readonly FonepayCheckoutSettings Settings = new()
    {
        Username = "user",
        Password = "secret",
        TerminalId = "4271420000001762",
        PrivateKey = PrivateKey
    };

    private const string LoginOk = """{ "username": "user", "accessToken": "Bearer tok-1" }""";

    private const string IntentOk = """
        { "qrString": "000201010212QRSTRING", "qrMessage": "000201010212QRSTRING", "status": "Success",
          "prn": "3F2A9C1E7B4D4E0A9C552D1B8E6F4A", "websocketId": "ws://x" }
        """;

    // The sample from Fonepay's "Checkout Intent Flow" v1.9, section 9.2.
    private const string DocPrivateKey =
        "MIIEvAIBADANBgkqhkiG9w0BAQEFAASCBKYwggSiAgEAAoIBAQCZ8er5XOzlVkQC0BykjWkmv6k8XLL64DLK9ahoUc0hvDFWV1S14RMvE8op9nZuvf0CQANaOcXmFZzV/1QAGbWWy02ArsmoZZoYytycXjhFkwKh5TNLRUcXGSa2zoP+aMMOiwHO6uOBDSUoDrn9NOyoDPp7z29xY8KOoMdvab+kd5m0Z3+V32qpo6t96T9VhcHc4IuE6BQo0BvrehEVU3d39BljWFA1dqq/618wMZLbOK1WIKwq2e6Caa3qqq/7CtnFF7XCUB/D9U/N/NIxmfsq4XCVPdpYZ3MouTcsijRYYGtsbgS31di/hIDG1tXJkR8+eXia9HZw+spgruRCH4i/AgMBAAECggEAWGbFakDkgKXTFFJxwES8N1YkVtdcqBgK0uXSuWUQCOlK46vupysCmywgEYzIYbuUCLC9vBgk/oU2tOSUViJtVpSUgurcPmlp3gbQPLMWWU2cW1+E3xp/QlJdGujofzWlnTpR5YKY9kiYJ7KdNzwnEjGxvVtXQaPp24GURPRS6pwlTadRceOMFWRSCWpuHg2k5fKTHuxu/2dRnXvdaOlICXZUjYPlQNQVvee3LQfyLleDF5E3HZDZ8v56KEBGPv8dHErEK2jVqwtTzoYe8yMwjkf9w5MqsJiaZloon8LfhZGgs6T277pzz1DkH+xGdkx/uMN5Ma2ZKoZxKpTsnjuVEQKBgQDkqg0ORzhy7rTmp4b5Z24OIMzIjTI/zCXxFoiUfLHSL1M6br7mfhGPSNZ3TIAvJ+5wUJd8iTf9GtH5+8f9aRf8LeclxLXIn822Kq2rFfO0f5FSfVypA9U2pfN6Wl4EG1geHbfJe/aEiQzCRir4x0jUkhDXP4FoT7tt/Be8+urmJQKBgQCsWTA7uUCGO7ZTqVzZGkTLliacR3pPNrSU44R6yBD+arEu0POsz1gAhyOQeVnOwQFxgFR6CzuOoqzLw39FV8CHA6I9h/8yzckAMPnCcCk8ttGe3WnyDnGXhRhTP7iig9nMmSHF0gglcPoUxzkCeO+roC78xeohrdPmOp6IWoJkEwKBgEaNhXu7U9p6doyYchfv5tArJKRYlIGEvsw1VKzkEIW2nmpwEyzRBx/7rFig3QgvvO0goK0HNaQ9qz4DhsBUtdbUXvaTTDd7vyAO6QjZvBkcJz2ZeoaXrSiwaYB983Y27ahVKQjc28Im+y3SMp4R9xHHg7S2XnpN55nW54gir2mVAoGAH76Bss5pQxAmgfxU3KwI9dKfI/PKZGK4GiBZ21+UObgfEHduGmtKUzaQ52BimUFVablwVdZRzvDJkPJeM8B49qVFsb2l1I6wsfdTWWvdPJCTxYYUqH/ejkD2fQbklBJjAFtILC6GT5ciiMc1Ce6KfnsPjIFLoY5p1CMB5i19jL8CgYA2zJDGiehQz7q8M5GvoIydxAF/maaytcDVklaA7VlAJl5kMqm2zR7ckSAdFwQwT1Q/opxrPNGlwKYkjTg7oEHqoa4fghEwIDPCyX8JjmwKo2uEjPM8LwTwrwF++CmAJhtDlXlxgx5X5GM+PYqcBGOq0eqFrol/36v6d72Xx/5ITg==";

    private const string DocSignature =
        "fHW33XDUG5YxxSjjBRGaTqV0r4bULleKTOh57U/5y2UXN6wIhGQlU81CqZMtoNnYB6HP6EoCnpWhR/Qwl9wCqGmdCkWiv7IF2+7zm2vIH5cdTxM9u6hs5hrN1+Bah8h5CD5suViNmxBI5GGWodxAzE9Wz51dMyFRquzP3tEc/rFjOH+NNlPn9iQzaAr1Rwm4J/+CiZRHj6oflbMwXAK8nhmnoNJUDtyv5ZkDF/eGquysNONoFjY89EJY2GHJL4jjicxJOz91r9k/pjgCMxI+cfoJIho/r69RHX2SmiFmvuf9OLkKgybQYGrDUjpwBuDm4SN9KZxRqq1FBdQTbCETVg==";

    [Fact]
    public void The_signature_matches_fonepays_documented_sample()
        => Assert.Equal(DocSignature,
            FonepayCheckoutGateway.Sign(DocPrivateKey, """{"username": "esewa","password": "password"}"""));

    [Fact]
    public void A_pem_formatted_key_signs_the_same_as_the_bare_one()
    {
        var pem = "-----BEGIN PRIVATE KEY-----\n" + string.Join('\n', DocPrivateKey.Chunk(64).Select(c => new string(c)))
                  + "\n-----END PRIVATE KEY-----";

        Assert.Equal(DocSignature,
            FonepayCheckoutGateway.Sign(pem, """{"username": "esewa","password": "password"}"""));
    }

    [Fact]
    public void An_unusable_key_is_refused_at_startup()
        => Assert.Throws<InvalidOperationException>(() => FonepayCheckoutGateway.EnsureUsableKey("not-a-key"));

    [Fact]
    public void The_reference_label_is_thirty_alphanumerics()
    {
        Assert.Equal(Label, FonepayCheckoutGateway.ReferenceFor(Reference));
        Assert.Matches("^[A-Z0-9]{30}$", Label);
    }

    [Theory]
    [InlineData("+977 9841234567", "9841234567")]
    [InlineData("9841234567", "9841234567")]
    [InlineData("984-123-4567", "9841234567")]
    [InlineData("12345", null)]
    [InlineData(null, null)]
    public void The_mobile_header_uses_ten_local_digits(string? phone, string? expected)
        => Assert.Equal(expected, FonepayCheckoutGateway.LocalMobile(phone));

    [Fact]
    public async Task A_payment_logs_in_then_returns_the_bank_app_payload()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK, LoginOk), (HttpStatusCode.OK, IntentOk));

        var handoff = await Create(fonepay).InitiateAsync(Reference, 15050, "Parking", PaymentFlowEnum.Prepaid, null, null, null);

        Assert.Equal(PaymentGatewayEnum.FonepayCheckout, handoff.Gateway);
        Assert.Equal(PaymentHandoffModeEnum.DeepLink, handoff.Mode);
        Assert.Equal("000201010212QRSTRING", handoff.Payload);
        Assert.Equal(Label, handoff.GatewayPaymentId);

        Assert.Equal(2, fonepay.Requests.Count);
        var login = fonepay.Requests[0];
        Assert.Equal(FonepayCheckoutSettings.DevBaseUrl + "login", login.Url);
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("user:secret")), login.Authorization);
        Assert.Equal("user", login.Json.GetProperty("username").GetString());
        AssertSigned(login);

        var intent = fonepay.Requests[1];
        Assert.Equal(FonepayCheckoutSettings.DevBaseUrl + "generate-intent-qr", intent.Url);
        Assert.Equal("Bearer tok-1", intent.Authorization); // "Bearer " not doubled
        Assert.Equal(150.5m, intent.Json.GetProperty("amount").GetDecimal()); // rupees, not paisa
        Assert.Equal(Label, intent.Json.GetProperty("referenceLabel").GetString());
        Assert.Equal(Label[..16], intent.Json.GetProperty("billId").GetString());
        Assert.Equal("4271420000001762", intent.Json.GetProperty("terminalId").GetString());
        Assert.Equal("QR", intent.Json.GetProperty("paymentMode").GetString());
        Assert.Equal("INTENT_QR", intent.Json.GetProperty("qrType").GetString());
        AssertSigned(intent);
    }

    [Fact]
    public async Task The_token_is_reused_and_refreshed_once_when_rejected()
    {
        var fonepay = new FakeFonepay(
            (HttpStatusCode.OK, LoginOk),
            (HttpStatusCode.OK, IntentOk),
            (HttpStatusCode.Unauthorized, "{}"),
            (HttpStatusCode.OK, """{ "accessToken": "Bearer tok-2" }"""),
            (HttpStatusCode.OK, IntentOk));
        var gateway = Create(fonepay, new FonepayCheckoutTokenCache());

        await gateway.InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null);
        await gateway.InitiateAsync(Reference, 10000, "b", PaymentFlowEnum.Prepaid, null, null, null);

        Assert.Equal(5, fonepay.Requests.Count); // login, QR, rejected QR, login, QR
        Assert.Equal("Bearer tok-1", fonepay.Requests[2].Authorization);
        Assert.Equal("Bearer tok-2", fonepay.Requests[4].Authorization);
    }

    [Fact]
    public async Task A_refused_payment_is_a_gateway_error_with_fonepays_reason()
    {
        var fonepay = new FakeFonepay(
            (HttpStatusCode.OK, LoginOk),
            (HttpStatusCode.BadRequest,
                """{ "message": { "referenceLabel": "Reference label must contain only alphanumeric characters" }, "status": 400 }"""));

        var ex = await Assert.ThrowsAsync<PaymentGatewayException>(() =>
            Create(fonepay).InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null));

        Assert.Contains("referenceLabel: Reference label must contain only alphanumeric characters", ex.Message);
    }

    [Fact]
    public async Task A_failed_login_is_a_gateway_error()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.Unauthorized, """{ "message": "Bad credentials", "status": 401 }"""));

        var ex = await Assert.ThrowsAsync<PaymentGatewayException>(() =>
            Create(fonepay).InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null));

        Assert.Contains("Bad credentials", ex.Message);
    }

    [Fact]
    public async Task A_paid_payment_settles_with_the_trace_id_and_amount()
    {
        var fonepay = new FakeFonepay(
            (HttpStatusCode.OK, LoginOk),
            (HttpStatusCode.OK, """
                { "prn": "3F2A9C1E7B4D4E0A9C552D1B8E6F4A", "merchantCode": "4271420000001762", "paymentStatus": "success",
                  "fonepayTraceId": 3301232, "requestedAmount": "150.50", "totalTransactionAmount": "150.50" }
                """));

        var status = await Create(fonepay).LookupAsync(Label);

        Assert.Equal(PaymentStatusEnum.Completed, status.Status);
        Assert.Equal("3301232", status.TransactionId);
        Assert.Equal(15050, status.AmountPaisa);

        var check = fonepay.Requests[1];
        Assert.Equal(FonepayCheckoutSettings.DevBaseUrl + "thirdPartyDynamicQrGetStatus", check.Url);
        Assert.Equal(Label, check.Json.GetProperty("referenceLabel").GetString());
        Assert.Equal("4271420000001762", check.Json.GetProperty("terminalId").GetString());
        AssertSigned(check);
    }

    [Theory]
    [InlineData("pending", PaymentStatusEnum.Initiated)]
    [InlineData("failed", PaymentStatusEnum.Failed)]
    public async Task An_unpaid_payment_does_not_settle(string word, PaymentStatusEnum expected)
    {
        var fonepay = new FakeFonepay(
            (HttpStatusCode.OK, LoginOk),
            (HttpStatusCode.OK, $$"""{ "paymentStatus": "{{word}}" }"""));

        var status = await Create(fonepay).LookupAsync(Label);

        Assert.Equal(expected, status.Status);
        Assert.Null(status.TransactionId);
    }

    [Fact]
    public async Task The_bank_list_is_signed_over_an_empty_body_and_skips_unopenable_banks()
    {
        var fonepay = new FakeFonepay(
            (HttpStatusCode.OK, LoginOk),
            (HttpStatusCode.OK, """
                { "bankDetails": [
                    { "bankName": "Laxmi Sunrise", "bankCode": "LXBLNPKA", "bankIcon": "https://x/icon.png",
                      "packageName": "com.lxblnpka.app", "intentScheme": "LXBLNPKA://payment" },
                    { "bankName": "No App Bank", "bankCode": "NOAPP" }
                ] }
                """));

        var banks = await Create(fonepay).GetBanksAsync("+977 9841234567");

        var bank = Assert.Single(banks);
        Assert.Equal("LXBLNPKA://payment", bank.IntentScheme);
        Assert.Equal("com.lxblnpka.app", bank.PackageName);

        var request = fonepay.Requests[1];
        Assert.Equal(FonepayCheckoutSettings.DevBaseUrl + "banks/list", request.Url);
        Assert.Equal("INTENT", request.Headers["paymentMode"]);
        Assert.Equal("9841234567", request.Headers["mobileNo"]);
        AssertSigned(request);
    }

    [Fact]
    public async Task Only_riders_are_offered_fonepay_checkout()
    {
        var handler = new GetPaymentGatewaysQueryHandler(
        [
            new StubGateway(PaymentGatewayEnum.Khalti),
            new StubGateway(PaymentGatewayEnum.Fonepay),
            new StubGateway(PaymentGatewayEnum.FonepayCheckout)
        ]);

        var rider = (await handler.Handle(new GetPaymentGatewaysQuery())).Value!;
        var staff = (await handler.Handle(new GetPaymentGatewaysQuery(ForStaff: true))).Value!;

        Assert.Equal([PaymentGatewayEnum.Khalti, PaymentGatewayEnum.FonepayCheckout], rider.Gateways.Select(g => g.Gateway));
        Assert.Equal([PaymentGatewayEnum.Khalti, PaymentGatewayEnum.Fonepay], staff.Gateways.Select(g => g.Gateway));
        Assert.True(PaymentGateways.IsRiderOnly(PaymentGatewayEnum.FonepayCheckout));
        Assert.False(PaymentGateways.IsStaffOnly(PaymentGatewayEnum.FonepayCheckout));
    }

    /// <summary>The signature header verifies against our public key over the exact body sent.</summary>
    private static void AssertSigned(Recorded request)
        => Assert.True(TestKey.VerifyData(
            Encoding.UTF8.GetBytes(request.Body),
            Convert.FromBase64String(request.Headers["signature"]),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1));

    private static FonepayCheckoutGateway Create(FakeFonepay fonepay, FonepayCheckoutTokenCache? tokens = null)
        => new(
            new HttpClient(fonepay) { BaseAddress = new Uri(Settings.BaseUrl) },
            Settings,
            tokens ?? new FonepayCheckoutTokenCache(),
            NullLogger<FonepayCheckoutGateway>.Instance);

    private sealed record Recorded(string Url, string? Authorization, string Body, Dictionary<string, string> Headers)
    {
        public JsonElement Json => JsonDocument.Parse(Body).RootElement;
    }

    private sealed class FakeFonepay(params (HttpStatusCode Status, string Body)[] replies) : HttpMessageHandler
    {
        private int next;

        public List<Recorded> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value));

            Requests.Add(new Recorded(request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), body, headers));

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
