using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Payments.Commands.ProcessCallback;
using ParkingApp.Application.Payments.Commands.ProcessOverstayCallback;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Payments.Commands.CheckStatus;

/// <summary>
/// The rider app asking "is my payment done?" by our payment id — for gateways
/// with no return URL of their own (Fonepay Checkout: the rider comes back
/// from their bank app, not through a redirect). Only the payer can ask, and
/// the answer comes from the same server-to-server reconciliation a gateway
/// redirect runs, so it settles, fails or expires the booking exactly the same.
/// </summary>
public sealed record CheckPaymentStatusCommand(Guid PaymentId)
    : IRequestResult<CheckPaymentStatusCommand, ProcessPaymentCallbackResponse>;

public sealed class CheckPaymentStatusCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    ISender sender)
    : IRequestResultHandler<CheckPaymentStatusCommand, ProcessPaymentCallbackResponse>
{
    public async Task<Result<ProcessPaymentCallbackResponse>> Handle(
        CheckPaymentStatusCommand request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<ProcessPaymentCallbackResponse>.Failure("Authentication required.", 401);

        var payment = await context.Payments
            .AsNoTracking()
            .Where(p => p.Id == request.PaymentId)
            .Select(p => new { p.Gateway, p.Method, p.GatewayPaymentId, OwnerId = p.Booking!.UserId })
            .FirstOrDefaultAsync(cancellationToken);

        if (payment is null || payment.OwnerId != userId.Value)
            return Result<ProcessPaymentCallbackResponse>.Failure("Payment not found.", 404);

        if (payment.Method != PaymentMethodEnum.Online || string.IsNullOrWhiteSpace(payment.GatewayPaymentId))
            return Result<ProcessPaymentCallbackResponse>.Failure(
                "This payment was not started with an online gateway.", 409);

        return await sender.Send<ProcessPaymentCallbackCommand, ProcessPaymentCallbackResponse>(
            new ProcessPaymentCallbackCommand(payment.Gateway, payment.GatewayPaymentId, null, null),
            cancellationToken);
    }
}

/// <summary>The same check for an overstay payment.</summary>
public sealed record CheckOverstayPaymentStatusCommand(Guid OverstayPaymentId)
    : IRequestResult<CheckOverstayPaymentStatusCommand, ProcessOverstayPaymentCallbackResponse>;

public sealed class CheckOverstayPaymentStatusCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    ISender sender)
    : IRequestResultHandler<CheckOverstayPaymentStatusCommand, ProcessOverstayPaymentCallbackResponse>
{
    public async Task<Result<ProcessOverstayPaymentCallbackResponse>> Handle(
        CheckOverstayPaymentStatusCommand request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<ProcessOverstayPaymentCallbackResponse>.Failure("Authentication required.", 401);

        var payment = await context.OverstayPayments
            .AsNoTracking()
            .Where(p => p.Id == request.OverstayPaymentId)
            .Select(p => new { p.Gateway, p.Method, p.GatewayPaymentId, OwnerId = p.Booking!.UserId })
            .FirstOrDefaultAsync(cancellationToken);

        if (payment is null || payment.OwnerId != userId.Value)
            return Result<ProcessOverstayPaymentCallbackResponse>.Failure("Payment not found.", 404);

        if (payment.Method != PaymentMethodEnum.Online || string.IsNullOrWhiteSpace(payment.GatewayPaymentId))
            return Result<ProcessOverstayPaymentCallbackResponse>.Failure(
                "This payment was not started with an online gateway.", 409);

        return await sender.Send<ProcessOverstayPaymentCallbackCommand, ProcessOverstayPaymentCallbackResponse>(
            new ProcessOverstayPaymentCallbackCommand(payment.Gateway, payment.GatewayPaymentId, null, null),
            cancellationToken);
    }
}
