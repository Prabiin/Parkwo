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
/// Fonepay merchant Dynamic QR API, against a fake Fonepay server. Checks the
/// request signature against the vectors in Fonepay's integration document,
/// the QR and status request bodies, the status mapping, and that riders
/// never see Fonepay.
/// </summary>
public class FonepayTests
{
    private const string Reference = "3f2a9c1e-7b4d-4e0a-9c55-2d1b8e6f4a10";
    private const string Prn = "3F2A9C1E7B4D4E0A9C55";

    // The key from Fonepay's integration document, so its vectors apply.
    private const string DocKey = "a7e3512f5032480a83137793cb2021dc";

    private static readonly FonepaySettings Settings = new()
    {
        MerchantCode = "NBQM",
        Username = "user",
        Password = "secret",
        SecretKey = DocKey
    };

    private const string QrOk = """
        { "success": true, "qrMessage": "000201010212QRSTRING", "status": "CREATED",
          "statusCode": 201, "merchantWebSocketUrl": "wss://x", "thirdpartyQrWebSocketUrl": "wss://y" }
        """;

    [Fact]
    public void The_signature_matches_fonepays_documented_qr_vector()
        => Assert.Equal(
            "43d2f0939e58e038c3122cc1e65f86af01998dce3e9f70a41a664dc0dbd45dfd74b4c4cbb77afef8a5ae9854ab48fcbd7edfc93156f663a8c60f28830eaca7d7",
            FonepayPaymentGateway.Sign(DocKey, "14", "5d76d323-d1f6-4a38-8231-0063f9581c98", "NBQM", "test1", "test2"));

    [Fact]
    public void The_signature_matches_fonepays_documented_status_vector()
        => Assert.Equal(
            "de5fd3bbbd7d36c766a47c0a137e41de7587028d2f6e3deacb5bebe30992326876a6fba4f9ccfd55a1d302a81aba94733d6c1db04f749483be63b619a9b032b7",
            FonepayPaymentGateway.Sign(DocKey, "5d76d323-d1f6-4a38-8231-0063f9581c98", "NBQM"));

    [Theory]
    [InlineData(15050, "150.5")]
    [InlineData(15000, "150")]
    [InlineData(15025, "150.25")]
    [InlineData(1, "0.01")]
    public void Amounts_go_as_rupees_without_trailing_zeros(long paisa, string expected)
        => Assert.Equal(expected, FonepayPaymentGateway.FormatAmount(paisa));

    [Fact]
    public void The_prn_fits_fonepays_twenty_characters()
    {
        Assert.Equal(Prn, FonepayPaymentGateway.PrnFor(Reference));
        Assert.Equal(FonepayPaymentGateway.PrnLength, Prn.Length);
    }

    [Fact]
    public async Task A_qr_request_is_signed_and_returns_the_qr_for_the_staff_screen()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK, QrOk));

        var handoff = await Create(fonepay).InitiateAsync(Reference, 15050, "Walk-in", PaymentFlowEnum.Prepaid, null, null, null);

        Assert.Equal(PaymentGatewayEnum.Fonepay, handoff.Gateway);
        Assert.Equal(PaymentHandoffModeEnum.QrCode, handoff.Mode);
        Assert.Equal("000201010212QRSTRING", handoff.Payload);
        Assert.Equal(Prn, handoff.GatewayPaymentId); // what the status check asks about

        var request = Assert.Single(fonepay.Requests);
        Assert.Equal(FonepaySettings.DevBaseUrl + "thirdPartyDynamicQrDownload", request.Url);
        var body = request.Body;
        Assert.Equal("150.5", body.GetProperty("amount").GetString()); // rupees, not paisa
        Assert.Equal(Prn, body.GetProperty("prn").GetString());
        Assert.Equal("NBQM", body.GetProperty("merchantCode").GetString());
        Assert.Equal("ParkwoParking", body.GetProperty("remarks1").GetString());
        Assert.Equal(Prn, body.GetProperty("remarks2").GetString());
        Assert.Equal("user", body.GetProperty("username").GetString());
        Assert.Equal("secret", body.GetProperty("password").GetString());
        Assert.Equal(
            FonepayPaymentGateway.Sign(DocKey, "150.5", Prn, "NBQM", "ParkwoParking", Prn),
            body.GetProperty("dataValidation").GetString());
    }

    [Fact]
    public async Task An_overstay_qr_is_labelled_as_such()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK, QrOk));

        await Create(fonepay).InitiateAsync(Reference, 5000, "Overstay", PaymentFlowEnum.Overstay, null, null, null);

        Assert.Equal("ParkwoOverstay", fonepay.Requests[0].Body.GetProperty("remarks1").GetString());
    }

    [Fact]
    public async Task Requests_carry_a_content_length_and_a_user_agent()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK, QrOk));

        await Create(fonepay).InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null);

        Assert.All(fonepay.Requests, r => Assert.True(r.ContentLength > 0));
        Assert.All(fonepay.Requests, r => Assert.Equal(FonepayPaymentGateway.UserAgent, r.UserAgent));
    }

    [Fact]
    public async Task A_refused_qr_is_a_gateway_error_with_fonepays_message()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.NotAcceptable,
            """{ "documentation": "https://docs", "errorCode": 406, "message": "Data Validation Failed" }"""));

        var ex = await Assert.ThrowsAsync<PaymentGatewayException>(() =>
            Create(fonepay).InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null));

        Assert.Contains("Data Validation Failed", ex.Message);
    }

    [Fact]
    public async Task A_reply_without_a_qr_is_a_gateway_error()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK, """{ "success": false, "message": "Merchant inactive" }"""));

        var ex = await Assert.ThrowsAsync<PaymentGatewayException>(() =>
            Create(fonepay).InitiateAsync(Reference, 10000, "a", PaymentFlowEnum.Prepaid, null, null, null));

        Assert.Contains("Merchant inactive", ex.Message);
    }

    [Fact]
    public async Task A_paid_qr_settles_with_fonepays_trace_id()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.OK,
            """{ "fonepayTraceId": 8823, "paymentStatus": "success", "prn": "3F2A9C1E7B4D4E0A9C55" }"""));

        var status = await Create(fonepay).LookupAsync(Prn);

        Assert.Equal(PaymentStatusEnum.Completed, status.Status);
        Assert.Equal("8823", status.TransactionId);

        var request = Assert.Single(fonepay.Requests);
        Assert.Equal(FonepaySettings.DevBaseUrl + "thirdPartyDynamicQrGetStatus", request.Url);
        Assert.Equal(Prn, request.Body.GetProperty("prn").GetString());
        Assert.Equal(
            FonepayPaymentGateway.Sign(DocKey, Prn, "NBQM"),
            request.Body.GetProperty("dataValidation").GetString());
    }

    [Theory]
    [InlineData("success", PaymentStatusEnum.Completed)]
    [InlineData("SUCCESS", PaymentStatusEnum.Completed)]
    [InlineData("failed", PaymentStatusEnum.Failed)]
    [InlineData("pending", PaymentStatusEnum.Initiated)]
    [InlineData("something-new", PaymentStatusEnum.Initiated)]
    [InlineData(null, PaymentStatusEnum.Initiated)]
    public void Only_fonepays_success_settles(string? word, PaymentStatusEnum expected)
        => Assert.Equal(expected, FonepayPaymentGateway.MapStatus(word));

    [Fact]
    public async Task A_failed_status_check_is_a_gateway_error_not_a_settlement()
    {
        var fonepay = new FakeFonepay((HttpStatusCode.NotAcceptable,
            """{ "errorCode": 406, "message": "Invalid prn" }"""));

        var ex = await Assert.ThrowsAsync<PaymentGatewayException>(() => Create(fonepay).LookupAsync(Prn));

        Assert.Contains("Invalid prn", ex.Message);
    }

    [Fact]
    public void The_issued_qr_is_kept_on_the_attempt_so_it_can_be_shown_again()
    {
        var payment = ParkingApp.Domain.Payment.Create(
            Guid.NewGuid(), null, PaymentGatewayEnum.Fonepay, 15000, PaymentMethodEnum.Online);
        var overstay = ParkingApp.Domain.OverstayPayment.Create(
            Guid.NewGuid(), null, PaymentGatewayEnum.Fonepay, 5000, PaymentMethodEnum.Online);

        payment.AttachGatewayPaymentId(Prn, "000201010212QRSTRING");
        overstay.AttachGatewayPaymentId(Prn, "000201010212QRSTRING");

        Assert.Equal("000201010212QRSTRING", payment.QrPayload);
        Assert.Equal(Prn, payment.GatewayPaymentId);
        Assert.Equal("000201010212QRSTRING", overstay.QrPayload);
    }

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

        // A lost Fonepay QR is shown again from the stored copy; a Khalti
        // checkout is never re-opened that way.
        Assert.True(PaymentGateways.CanReissueHandoff(PaymentGatewayEnum.Fonepay));
        Assert.False(PaymentGateways.CanReissueHandoff(PaymentGatewayEnum.Khalti));
    }

    private static FonepayPaymentGateway Create(FakeFonepay fonepay)
        => new(
            new HttpClient(fonepay) { BaseAddress = new Uri(Settings.BaseUrl) },
            Settings,
            NullLogger<FonepayPaymentGateway>.Instance);

    private sealed record Recorded(string Url, JsonElement Body, long? ContentLength, string? UserAgent);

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
