using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Payments.Queries.GetPaymentGateways;

/// <summary>
/// Which payment methods the checkout screen should offer. Only registered
/// gateways come back — if no credentials are configured, the list is empty
/// and the app shows payments as unavailable. <paramref name="ForStaff"/>
/// adds the staff-only gateways (Fonepay QR) for the walk-in desk.
/// </summary>
public sealed record GetPaymentGatewaysQuery(bool ForStaff = false)
    : IRequestResult<GetPaymentGatewaysQuery, GetPaymentGatewaysResponse>;

public sealed class GetPaymentGatewaysQueryHandler(
    IEnumerable<IPaymentGateway> registered)
    : IRequestResultHandler<GetPaymentGatewaysQuery, GetPaymentGatewaysResponse>
{
    public Task<Result<GetPaymentGatewaysResponse>> Handle(
        GetPaymentGatewaysQuery request,
        CancellationToken cancellationToken = default)
    {
        var options = registered
            .Select(g => g.Gateway)
            .Where(g => request.ForStaff
                ? !PaymentGateways.IsRiderOnly(g)
                : !PaymentGateways.IsStaffOnly(g))
            .Distinct()
            .OrderBy(g => g)
            .Select(g => new PaymentGatewayOption(
                g,
                g.ToDescription(),
                PaymentGateways.IsStaffOnly(g)
                    ? $"Show a {g.ToDescription()} QR for the rider to scan, then confirm once paid."
                    : PaymentGateways.IsRiderOnly(g)
                        ? "Pay from your mobile banking app."
                        : $"Pay with {g.ToDescription()}."))
            .ToList();

        var methods = new List<PaymentMethodOption>();
        if (options.Count > 0)
            methods.Add(new PaymentMethodOption(
                PaymentMethodEnum.Online,
                PaymentMethodEnum.Online.ToDescription(),
                "Pay online before arrival."));

        methods.Add(new PaymentMethodOption(
            PaymentMethodEnum.Cash,
            PaymentMethodEnum.Cash.ToDescription(),
            "Pay parkwo staff in cash and wait for confirmation."));

        return Task.FromResult(
            Result<GetPaymentGatewaysResponse>.Success(
                new GetPaymentGatewaysResponse(options, methods)));
    }
}
