using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Common.Helpers;

/// <summary>
/// Resolves the gateway implementation for a requested gateway. Keeps handlers
/// gateway-agnostic: they ask for "Khalti" and get an IPaymentGateway without
/// knowing which concrete adapter is registered.
/// </summary>
public static class PaymentGateways
{
    /// <summary>
    /// Gateways only a staff device can use. Fonepay returns a QR for the
    /// rider to scan off the staff phone and is confirmed by staff, so a rider
    /// checkout can neither show it nor settle it.
    /// </summary>
    public static bool IsStaffOnly(PaymentGatewayEnum gateway)
        => gateway == PaymentGatewayEnum.Fonepay;

    /// <summary>
    /// Gateways whose handoff can simply be issued again for a live attempt.
    /// A Fonepay QR is only a picture of the amount plus our reference: drawing
    /// a fresh one for the same payment row keeps one payment, one reference
    /// and one staff confirmation, so a staff phone that lost the QR screen can
    /// show it again instead of being told the payment is "in progress".
    /// </summary>
    public static bool CanReissueHandoff(PaymentGatewayEnum gateway)
        => gateway == PaymentGatewayEnum.Fonepay;

    /// <summary>Returns the implementation for a gateway, or throws if it is not configured.</summary>
    public static IPaymentGateway Find(
        IEnumerable<IPaymentGateway> gateways,
        PaymentGatewayEnum gateway)
    {
        var match = gateways.FirstOrDefault(g => g.Gateway == gateway);

        if (match is null)
            throw new PaymentGatewayException($"No payment gateway is configured for {gateway.ToDescription()}.");

        return match;
    }
}