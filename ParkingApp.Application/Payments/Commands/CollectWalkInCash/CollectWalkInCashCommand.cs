using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Bookings.Queries.GetBookingPass;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Payments.Commands.CollectWalkInCash;

public sealed record CollectWalkInCashCommand(Guid BookingId, Guid FacilityId)
    : IRequestResult<CollectWalkInCashCommand, GetBookingPassResponse>;

public sealed class CollectWalkInCashCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    ParkingPassService passes)
    : IRequestResultHandler<CollectWalkInCashCommand, GetBookingPassResponse>
{
    public async Task<Result<GetBookingPassResponse>> Handle(
        CollectWalkInCashCommand request,
        CancellationToken cancellationToken = default)
    {
        var staffId = currentUser.StaffId;
        if (staffId is null)
            return Result<GetBookingPassResponse>.Failure("Authentication required.", 401);

        if (!await GateAccess.CanScanAsync(context, staffId.Value, request.FacilityId, cancellationToken))
            return Result<GetBookingPassResponse>.Failure(
                "You are not authorised to take cash payments at this facility.", 403);

        if (!passes.IsConfigured)
            return Result<GetBookingPassResponse>.Failure(ParkingPassService.NotConfiguredMessage, 503);

        var now = DateTimeOffset.UtcNow;

        var booking = await context.Bookings
            .FirstOrDefaultAsync(b => b.Id == request.BookingId && !b.IsDeleted, cancellationToken);

        if (booking is null)
            return Result<GetBookingPassResponse>.Failure("Booking not found.", 404);

        if (!booking.IsWalkInBooking || booking.FacilityId != request.FacilityId)
            return Result<GetBookingPassResponse>.Failure("This is not a walk-in booking at this facility.", 404);

        if (booking.Status is BookingStatusEnum.Cancelled
            or BookingStatusEnum.Expired
            or BookingStatusEnum.Refunded)
            return Result<GetBookingPassResponse>.Failure(
                $"A {booking.Status.ToDescription().ToLowerInvariant()} booking cannot be paid by cash.", 409);

        var payments = await context.Payments
            .Where(p => p.BookingId == booking.Id)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var settled = payments.FirstOrDefault(p => p.Status == PaymentStatusEnum.Completed);

        if (settled is not null)
        {
            if (booking.Status == BookingStatusEnum.PendingPayment
                && BookingTransitions.IsAllowed(booking.Status, BookingStatusEnum.Confirmed))
                booking.Confirm();

            Admit(booking, now, staffId.Value);
            await context.SaveChangesAsync(cancellationToken);

            return await BuildPassAsync(booking.Id, cancellationToken);
        }

        if (booking.Status != BookingStatusEnum.PendingPayment)
            return Result<GetBookingPassResponse>.Failure(
                $"This booking is {booking.Status.ToDescription().ToLowerInvariant()} and cannot be paid by cash.", 409);

        if (booking.HoldExpiresAtUtc <= now)
        {
            booking.Expire();
            await context.SaveChangesAsync(cancellationToken);

            return Result<GetBookingPassResponse>.Failure(
                "This booking hold has expired. Open a new walk-in.", 409);
        }

        var cash = payments.FirstOrDefault(p =>
            p.Method == PaymentMethodEnum.Cash && p.Status == PaymentStatusEnum.Initiated);

        if (cash is null)
        {
            if (payments.Any(p =>
                    p.Method == PaymentMethodEnum.Online && p.Status == PaymentStatusEnum.Initiated))
                return Result<GetBookingPassResponse>.Failure(
                    "An online payment is already in progress. Use that QR or start a new walk-in.", 409);

            cash = Payment.Create(
                booking.Id,
                null,
                PaymentGatewayEnum.None,
                BookingPricing.ToPaisa(booking.TotalAmountNpr),
                PaymentMethodEnum.Cash);

            context.Payments.Add(cash);
        }

        cash.MarkManuallyVerified(staffId.Value);
        booking.Confirm();
        Admit(booking, now, staffId.Value);
        await context.SaveChangesAsync(cancellationToken);

        return await BuildPassAsync(booking.Id, cancellationToken);
    }

    private static void Admit(Domain.Booking booking, DateTimeOffset now, Guid staffId)
    {
        if (booking.Status != BookingStatusEnum.Confirmed)
            return;

        booking.ActivateWalkIn(now, staffId);
    }

    private async Task<Result<GetBookingPassResponse>> BuildPassAsync(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var booking = await context.Bookings
            .AsNoTracking()
            .Where(b => b.Id == bookingId && !b.IsDeleted)
            .Select(b => new
            {
                b.Id,
                b.FacilityId,
                FacilityName = b.Facility != null ? b.Facility.Name : "",
                VehicleNumber = b.Vehicle != null ? b.Vehicle.VehicleNumber : b.WalkInPlateNumber ?? "",
                b.VehicleType,
                b.Status,
                b.StartsAtUtc,
                b.EndsAtUtc,
                b.PassNonce,
                b.EnteredAtUtc,
                b.ExitedAtUtc,
                b.ActualStayMinutes
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (booking is null)
            return Result<GetBookingPassResponse>.Failure("Booking not found.", 404);

        if (booking.Status == BookingStatusEnum.PendingPayment)
            return Result<GetBookingPassResponse>.Failure(
                "Confirm the walk-in payment before issuing a gate pass.", 409);

        if (booking.Status == BookingStatusEnum.Confirmed)
            return Result<GetBookingPassResponse>.Failure(
                "Acknowledge the walk-in payment first — that is what records entry. Then issue the exit pass.", 409);

        if (booking.Status is BookingStatusEnum.Cancelled
            or BookingStatusEnum.Expired
            or BookingStatusEnum.Refunded)
            return Result<GetBookingPassResponse>.Failure(
                $"A {booking.Status.ToDescription().ToLowerInvariant()} booking has no gate pass.", 409);

        var validity = passes.ValidityFor(booking.StartsAtUtc, booking.EndsAtUtc);

        return Result<GetBookingPassResponse>.Success(
            new GetBookingPassResponse(
                booking.Id,
                booking.FacilityId,
                booking.FacilityName,
                booking.VehicleNumber,
                booking.VehicleType,
                booking.VehicleType.ToDescription(),
                booking.StartsAtUtc,
                booking.EndsAtUtc,
                validity.From,
                validity.Until,
                booking.Status,
                booking.Status.ToDescription(),
                passes.Issue(booking.Id, booking.FacilityId, booking.PassNonce, validity.From, validity.Until),
                booking.EnteredAtUtc,
                booking.ExitedAtUtc,
                booking.ActualStayMinutes));
    }
}
