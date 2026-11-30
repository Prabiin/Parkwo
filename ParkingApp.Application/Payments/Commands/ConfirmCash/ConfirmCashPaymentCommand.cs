using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Bookings.Queries.GetBookingById;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Payments.Commands.ConfirmCash;

public sealed record ConfirmCashPaymentCommand(Guid PaymentId, Guid FacilityId)
    : IRequestResult<ConfirmCashPaymentCommand, ConfirmCashPaymentResponse>;

public sealed record ConfirmCashPaymentResponse(
    Guid PaymentId,
    Guid BookingId,
    PaymentStatusEnum PaymentStatus,
    string PaymentStatusDescription,
    BookingStatusEnum BookingStatus,
    string BookingStatusDescription,
    bool AlreadySettled);

public sealed class ConfirmCashPaymentCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    INotificationWriter notifications)
    : IRequestResultHandler<ConfirmCashPaymentCommand, ConfirmCashPaymentResponse>
{
    public async Task<Result<ConfirmCashPaymentResponse>> Handle(
        ConfirmCashPaymentCommand request,
        CancellationToken cancellationToken = default)
    {
        var staffId = currentUser.StaffId;
        if (staffId is null)
            return Result<ConfirmCashPaymentResponse>.Failure("Authentication required.", 401);

        if (!await GateAccess.CanScanAsync(context, staffId.Value, request.FacilityId, cancellationToken))
            return Result<ConfirmCashPaymentResponse>.Failure(
                "You are not authorised to confirm payments at this facility.", 403);

        var payment = await context.Payments
            .Include(p => p.Booking)
            .FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken);

        if (payment is null)
            return Result<ConfirmCashPaymentResponse>.Failure("Payment not found.", 404);

        var booking = payment.Booking;
        if (booking is null || booking.FacilityId != request.FacilityId)
            return Result<ConfirmCashPaymentResponse>.Failure("This payment does not belong to this facility.", 404);

        if (payment.Method != PaymentMethodEnum.Cash)
            return Result<ConfirmCashPaymentResponse>.Failure("Only cash payments can be confirmed here.", 400);

        var alreadySettled = payment.IsSettled;

        if (!alreadySettled)
        {
            if (booking.Status != BookingStatusEnum.PendingPayment)
                return Result<ConfirmCashPaymentResponse>.Failure(
                    $"This booking is {booking.Status.ToDescription().ToLowerInvariant()} and cannot be confirmed.", 409);

            if (booking.HoldExpiresAtUtc <= DateTimeOffset.UtcNow)
            {
                booking.Expire();
                await context.SaveChangesAsync(cancellationToken);

                return Result<ConfirmCashPaymentResponse>.Failure("This booking hold has expired. Create a new booking.", 409);
            }

            if (!PaymentCompletion.TryConfirmManually(booking, payment, staffId.Value))
                return Result<ConfirmCashPaymentResponse>.Failure("This booking cannot be confirmed.", 409);
        }
        else if (payment.Status == PaymentStatusEnum.Completed
                 && booking.Status == BookingStatusEnum.PendingPayment
                 && BookingTransitions.IsAllowed(booking.Status, BookingStatusEnum.Confirmed))
        {
            booking.Confirm();
        }

        if (!alreadySettled)
            await AnnounceConfirmedAsync(booking, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        return Result<ConfirmCashPaymentResponse>.Success(
            new ConfirmCashPaymentResponse(
                payment.Id,
                booking.Id,
                payment.Status,
                payment.Status.ToDescription(),
                booking.Status,
                booking.Status.ToDescription(),
                alreadySettled));
    }

    private async Task AnnounceConfirmedAsync(Booking booking, CancellationToken cancellationToken)
    {
        var facilityName = await context.ParkingFacilities
            .Where(f => f.Id == booking.FacilityId)
            .Select(f => f.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? "your parking";

        if (booking.UserId is { } riderId)
            notifications.ToUser(riderId, NotificationMessages.BookingConfirmed(booking, facilityName));

        var plate = booking.VehicleId is { } vehicleId
            ? await context.Vehicles
                .Where(v => v.Id == vehicleId)
                .Select(v => v.VehicleNumber)
                .FirstOrDefaultAsync(cancellationToken)
            : booking.WalkInPlateNumber;

        await notifications.ToFacilityStaffAsync(
            booking.FacilityId,
            NotificationMessages.StaffNewBooking(booking, plate),
            cancellationToken);
    }
}
