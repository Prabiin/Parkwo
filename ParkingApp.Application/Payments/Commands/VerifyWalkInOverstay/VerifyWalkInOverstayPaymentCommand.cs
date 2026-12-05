using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Payments.Commands.VerifyWalkInOverstay;

/// <summary>
/// Settles a walk-in overstay payment. The gateway is asked first (Fonepay's
/// status check): paid settles on its word, failed closes the attempt so a new
/// QR can be issued. Otherwise, with <see cref="ConfirmManually"/> (the staff
/// button) the attempt settles on the staff member's word, recorded with who
/// confirmed it; without it (the app polling) nothing changes yet.
/// </summary>
public sealed record VerifyWalkInOverstayPaymentCommand(
    Guid BookingId,
    Guid FacilityId,
    bool ConfirmManually = true)
    : IRequestResult<VerifyWalkInOverstayPaymentCommand, VerifyWalkInOverstayPaymentResponse>;

public sealed record VerifyWalkInOverstayPaymentResponse(
    Guid BookingId,
    Guid OverstayPaymentId,
    PaymentStatusEnum PaymentStatus,
    string PaymentStatusDescription,
    bool VerifiedManually,
    bool AlreadySettled);

public sealed class VerifyWalkInOverstayPaymentCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IEnumerable<IPaymentGateway> gateways)
    : IRequestResultHandler<VerifyWalkInOverstayPaymentCommand, VerifyWalkInOverstayPaymentResponse>
{
    public async Task<Result<VerifyWalkInOverstayPaymentResponse>> Handle(
        VerifyWalkInOverstayPaymentCommand request,
        CancellationToken cancellationToken = default)
    {
        var staffId = currentUser.StaffId;
        if (staffId is null)
            return Result<VerifyWalkInOverstayPaymentResponse>.Failure("Authentication required.", 401);

        if (!await GateAccess.CanScanAsync(context, staffId.Value, request.FacilityId, cancellationToken))
            return Result<VerifyWalkInOverstayPaymentResponse>.Failure(
                "You are not authorised to verify payments at this facility.", 403);

        var booking = await context.Bookings
            .FirstOrDefaultAsync(b => b.Id == request.BookingId && !b.IsDeleted, cancellationToken);

        if (booking is null)
            return Result<VerifyWalkInOverstayPaymentResponse>.Failure("Booking not found.", 404);

        if (!booking.IsWalkInBooking || booking.FacilityId != request.FacilityId)
            return Result<VerifyWalkInOverstayPaymentResponse>.Failure(
                "This is not a walk-in booking at this facility.", 404);

        if (booking.OverstayAmountPaisa is null)
            return Result<VerifyWalkInOverstayPaymentResponse>.Failure(
                "This booking has no overstay charge.", 409);

        var payments = await context.OverstayPayments
            .Where(p => p.BookingId == booking.Id)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var settled = payments.FirstOrDefault(p => p.IsSettled);
        if (settled is not null)
            return Result<VerifyWalkInOverstayPaymentResponse>.Success(
                Build(settled, verifiedManually: settled.VerifiedManuallyAtUtc is not null, alreadySettled: true));

        var target = payments.FirstOrDefault();
        if (target is null)
            return Result<VerifyWalkInOverstayPaymentResponse>.Failure(
                "No overstay payment attempt exists for this booking yet. Start the payment first.", 409);

        var gatewayStatus = await GatewayStatusAsync(target, cancellationToken);

        if (gatewayStatus?.Status == PaymentStatusEnum.Completed)
        {
            target.MarkCompleted(gatewayStatus.TransactionId);
            await context.SaveChangesAsync(cancellationToken);

            return Result<VerifyWalkInOverstayPaymentResponse>.Success(
                Build(target, verifiedManually: false, alreadySettled: false));
        }

        if (gatewayStatus?.Status == PaymentStatusEnum.Failed)
        {
            target.MarkFailed("The gateway reported the payment as failed.");
            await context.SaveChangesAsync(cancellationToken);

            return request.ConfirmManually
                ? Result<VerifyWalkInOverstayPaymentResponse>.Failure(
                    "Fonepay reports this payment failed. Show a new QR or take cash.", 409)
                : Result<VerifyWalkInOverstayPaymentResponse>.Success(
                    Build(target, verifiedManually: false, alreadySettled: false));
        }

        if (!request.ConfirmManually)
            return Result<VerifyWalkInOverstayPaymentResponse>.Success(
                Build(target, verifiedManually: false, alreadySettled: false));

        target.MarkManuallyVerified(staffId.Value);
        await context.SaveChangesAsync(cancellationToken);

        return Result<VerifyWalkInOverstayPaymentResponse>.Success(
            Build(target, verifiedManually: true, alreadySettled: false));
    }

    private async Task<GatewayPaymentStatus?> GatewayStatusAsync(Domain.OverstayPayment payment, CancellationToken cancellationToken)
    {
        if (payment.Method != PaymentMethodEnum.Online
            || payment.Status != PaymentStatusEnum.Initiated
            || string.IsNullOrWhiteSpace(payment.GatewayPaymentId))
            return null;

        var gateway = gateways.FirstOrDefault(g => g.Gateway == payment.Gateway);
        if (gateway is null)
            return null;

        try
        {
            return await gateway.LookupAsync(payment.GatewayPaymentId, cancellationToken);
        }
        catch (PaymentGatewayException)
        {
            return null;
        }
    }

    private static VerifyWalkInOverstayPaymentResponse Build(
        Domain.OverstayPayment payment,
        bool verifiedManually,
        bool alreadySettled)
        => new(
            payment.BookingId,
            payment.Id,
            payment.Status,
            payment.Status.ToDescription(),
            verifiedManually,
            alreadySettled);
}
