using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Payments.Queries.GetPaymentGateways;
using ParkingApp.Domain.Common.Enums;
using Xunit;

namespace ParkingApp.Tests;

public class PaymentMethodTests
{
    [Fact]
    public async Task Cash_Is_Offered_Even_When_No_Gateway_Is_Configured()
    {
        var handler = new GetPaymentGatewaysQueryHandler(Array.Empty<IPaymentGateway>());

        var result = await handler.Handle(new GetPaymentGatewaysQuery());

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Empty(result.Value.Gateways);
        Assert.NotNull(result.Value.Methods);
        Assert.Contains(result.Value.Methods, m => m.Method == PaymentMethodEnum.Cash);
        Assert.DoesNotContain(result.Value.Methods, m => m.Method == PaymentMethodEnum.Online);
    }

    [Fact]
    public async Task Online_Is_Offered_When_A_Gateway_Is_Configured()
    {
        var handler = new GetPaymentGatewaysQueryHandler(new[] { new FakeGateway() });

        var result = await handler.Handle(new GetPaymentGatewaysQuery());

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.NotNull(result.Value.Methods);
        Assert.Contains(result.Value.Methods, m => m.Method == PaymentMethodEnum.Online);
        Assert.Contains(result.Value.Methods, m => m.Method == PaymentMethodEnum.Cash);
    }

    private sealed class FakeGateway : IPaymentGateway
    {
        public PaymentGatewayEnum Gateway => PaymentGatewayEnum.Khalti;

        public Task<PaymentHandoffRequest> InitiateAsync(
            string reference,
            long amountPaisa,
            string description,
            PaymentFlowEnum flow,
            string? customerName,
            string? customerEmail,
            string? customerPhone,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<GatewayPaymentStatus> LookupAsync(
            string gatewayPaymentId,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
