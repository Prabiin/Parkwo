using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Payments.Commands.ConfirmCash;

public sealed record ConfirmCashOverstayPaymentCommand(Guid PaymentId, Guid FacilityId)
    : IRequestResult<ConfirmCashOverstayPaymentCommand, ConfirmCashOverstayPaymentResponse>;

public sealed record ConfirmCashOverstayPaymentResponse(
    Guid PaymentId,
    Guid BookingId,
    PaymentStatusEnum PaymentStatus,
    string PaymentStatusDescription,
    bool AlreadySettled,
    DateTimeOffset? PaidAtUtc);

public sealed class ConfirmCashOverstayPaymentCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    INotificationWriter notifications)
    : IRequestResultHandler<ConfirmCashOverstayPaymentCommand, ConfirmCashOverstayPaymentResponse>
{
    public async Task<Result<ConfirmCashOverstayPaymentResponse>> Handle(
        ConfirmCashOverstayPaymentCommand request,
        CancellationToken cancellationToken = default)
    {
        var staffId = currentUser.StaffId;
        if (staffId is null)
            return Result<ConfirmCashOverstayPaymentResponse>.Failure("Authentication required.", 401);

        if (!await GateAccess.CanScanAsync(context, staffId.Value, request.FacilityId, cancellationToken))
            return Result<ConfirmCashOverstayPaymentResponse>.Failure(
                "You are not authorised to confirm payments at this facility.", 403);

        var payment = await context.OverstayPayments
            .Include(p => p.Booking)
            .FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken);

        if (payment is null)
            return Result<ConfirmCashOverstayPaymentResponse>.Failure("Payment not found.", 404);

        var booking = payment.Booking;
        if (booking is null || booking.FacilityId != request.FacilityId)
            return Result<ConfirmCashOverstayPaymentResponse>.Failure("This payment does not belong to this facility.", 404);

        if (payment.Method != PaymentMethodEnum.Cash)
            return Result<ConfirmCashOverstayPaymentResponse>.Failure("Only cash payments can be confirmed here.", 400);

        var alreadySettled = payment.IsSettled;

        if (!alreadySettled)
        {
            if (payment.Status != PaymentStatusEnum.Initiated)
                return Result<ConfirmCashOverstayPaymentResponse>.Failure(
                    $"This payment is {payment.Status.ToDescription().ToLowerInvariant()} and cannot be confirmed.", 409);

            payment.MarkManuallyVerified(staffId.Value);

            if (payment.UserId is { } riderId)
            {
                var facilityName = await context.ParkingFacilities
                    .Where(f => f.Id == booking.FacilityId)
                    .Select(f => f.Name)
                    .FirstOrDefaultAsync(cancellationToken) ?? "your parking";

                notifications.ToUser(
                    riderId,
                    NotificationMessages.OverstayPaid(booking, facilityName, payment.AmountPaisa));
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        return Result<ConfirmCashOverstayPaymentResponse>.Success(
            new ConfirmCashOverstayPaymentResponse(
                payment.Id,
                booking.Id,
                payment.Status,
                payment.Status.ToDescription(),
                alreadySettled,
                payment.PaidAtUtc));
    }
}
