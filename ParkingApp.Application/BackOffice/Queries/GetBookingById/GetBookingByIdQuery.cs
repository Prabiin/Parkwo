using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetBookingById;

public sealed record BookingPaymentAttemptResponse(
    Guid PaymentId,
    PaymentStatusEnum Status,
    string StatusDescription,
    PaymentGatewayEnum Gateway,
    long AmountPaisa,
    string? GatewayPaymentId,
    string? GatewayTransactionId,
    DateTimeOffset? PaidAtUtc,
    string? FailureReason,
    string? VerifiedManuallyByStaffName,
    DateTimeOffset CreatedAtUtc);

public sealed record GetBookingByIdResponse(
    Guid BookingId,
    BookingStatusEnum Status,
    string StatusDescription,
    bool IsWalkInBooking,
    bool IsDeleted,
    DateTimeOffset? DeletedAtUtc,
    Guid FacilityId,
    string FacilityName,
    string FacilityAddress,
    Guid ProviderId,
    Guid? UserId,
    string? RiderName,
    string? RiderPhone,
    Guid? VehicleId,
    string? PlateNumber,
    string? VehicleName,
    VehicleTypeEnum VehicleType,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    decimal PricePerHourNpr,
    int BillableHours,
    decimal TotalAmountNpr,
    decimal PlatformFeeNpr,
    decimal ProviderAmountNpr,
    DateTimeOffset HoldExpiresAtUtc,
    DateTimeOffset? ConfirmedAtUtc,
    DateTimeOffset? CancelledAtUtc,
    string? CancellationReason,
    DateTimeOffset? EnteredAtUtc,
    DateTimeOffset? ExitedAtUtc,
    DateTimeOffset? SpaceReleasedAtUtc,
    int? ActualStayMinutes,
    int OverstayMinutes,
    int? OverstayBillableHours,
    long? OverstayAmountPaisa,
    string? OpenedByStaffName,
    string? EnteredByStaffName,
    string? ExitedByStaffName,
    IReadOnlyList<BookingPaymentAttemptResponse> Payments,
    IReadOnlyList<BookingPaymentAttemptResponse> OverstayPayments,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// One booking in full: who, where, the money split, the gate timeline with
/// the staff who operated it, and every prepaid and overstay payment attempt.
/// This is the page support opens when a rider disputes a charge.
/// </summary>
public sealed record GetBookingByIdQuery(Guid BookingId)
    : IRequestResult<GetBookingByIdQuery, GetBookingByIdResponse>;

public sealed class GetBookingByIdQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetBookingByIdQuery, GetBookingByIdResponse>
{
    public async Task<Result<GetBookingByIdResponse>> Handle(GetBookingByIdQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<GetBookingByIdResponse>();
        var providerId = scope.Value!.ProviderId;

        var b = await context.Bookings.AsNoTracking()
            .Where(x => x.Id == request.BookingId)
            .Where(x => providerId == null || x.Facility!.ProviderId == providerId)
            .Select(x => new
            {
                x.Id,
                x.Status,
                x.IsWalkInBooking,
                x.IsDeleted,
                x.DeletedAtUtc,
                x.FacilityId,
                FacilityName = x.Facility!.Name,
                FacilityAddress = x.Facility.Address,
                x.Facility.ProviderId,
                x.UserId,
                RiderName = x.IsWalkInBooking ? x.WalkInRiderName : x.User!.FullName,
                RiderPhone = x.IsWalkInBooking ? x.WalkInPhoneNumber : x.User!.PhoneNumber,
                x.VehicleId,
                PlateNumber = x.IsWalkInBooking ? x.WalkInPlateNumber : x.Vehicle!.VehicleNumber,
                VehicleName = x.Vehicle != null ? x.Vehicle.Name : null,
                x.VehicleType,
                x.StartsAtUtc,
                x.EndsAtUtc,
                x.PricePerHourNpr,
                x.BillableHours,
                x.TotalAmountNpr,
                x.PlatformFeeNpr,
                x.ProviderAmountNpr,
                x.HoldExpiresAtUtc,
                x.ConfirmedAtUtc,
                x.CancelledAtUtc,
                x.CancellationReason,
                x.EnteredAtUtc,
                x.ExitedAtUtc,
                x.SpaceReleasedAtUtc,
                x.ActualStayMinutes,
                x.OverstayMinutes,
                x.OverstayBillableHours,
                x.OverstayAmountPaisa,
                OpenedByStaffName = x.OpenedByStaff != null ? x.OpenedByStaff.FullName : null,
                EnteredByStaffName = x.EnteredByStaff != null ? x.EnteredByStaff.FullName : null,
                ExitedByStaffName = x.ExitedByStaff != null ? x.ExitedByStaff.FullName : null,
                x.CreatedAtUtc
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (b is null)
            return Result<GetBookingByIdResponse>.Failure("Booking not found.", 404);

        var payments = await context.Payments.AsNoTracking()
            .Where(p => p.BookingId == b.Id)
            .OrderBy(p => p.CreatedAtUtc)
            .Select(p => new
            {
                p.Id, p.Status, p.Gateway, p.AmountPaisa, p.GatewayPaymentId, p.GatewayTransactionId,
                p.PaidAtUtc, p.FailureReason, p.VerifiedManuallyByStaffId, p.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var overstays = await context.OverstayPayments.AsNoTracking()
            .Where(p => p.BookingId == b.Id)
            .OrderBy(p => p.CreatedAtUtc)
            .Select(p => new
            {
                p.Id, p.Status, p.Gateway, p.AmountPaisa, p.GatewayPaymentId, p.GatewayTransactionId,
                p.PaidAtUtc, p.FailureReason, p.VerifiedManuallyByStaffId, p.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var staffIds = payments.Select(p => p.VerifiedManuallyByStaffId)
            .Concat(overstays.Select(p => p.VerifiedManuallyByStaffId))
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var staffNames = staffIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await context.Staffs.AsNoTracking()
                .Where(s => staffIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.FullName, cancellationToken);

        string? StaffName(Guid? id) => id is { } v && staffNames.TryGetValue(v, out var n) ? n : null;

        var paymentItems = payments.Select(p => new BookingPaymentAttemptResponse(
                p.Id, p.Status, p.Status.ToDescription(), p.Gateway, p.AmountPaisa, p.GatewayPaymentId,
                p.GatewayTransactionId, p.PaidAtUtc, p.FailureReason, StaffName(p.VerifiedManuallyByStaffId),
                p.CreatedAtUtc))
            .ToList();

        var overstayItems = overstays.Select(p => new BookingPaymentAttemptResponse(
                p.Id, p.Status, p.Status.ToDescription(), p.Gateway, p.AmountPaisa, p.GatewayPaymentId,
                p.GatewayTransactionId, p.PaidAtUtc, p.FailureReason, StaffName(p.VerifiedManuallyByStaffId),
                p.CreatedAtUtc))
            .ToList();

        return Result<GetBookingByIdResponse>.Success(new GetBookingByIdResponse(
            b.Id, b.Status, b.Status.ToDescription(), b.IsWalkInBooking, b.IsDeleted, b.DeletedAtUtc,
            b.FacilityId, b.FacilityName, b.FacilityAddress, b.ProviderId, b.UserId, b.RiderName, b.RiderPhone,
            b.VehicleId, b.PlateNumber, b.VehicleName, b.VehicleType, b.StartsAtUtc, b.EndsAtUtc,
            b.PricePerHourNpr, b.BillableHours, b.TotalAmountNpr, b.PlatformFeeNpr, b.ProviderAmountNpr,
            b.HoldExpiresAtUtc, b.ConfirmedAtUtc, b.CancelledAtUtc, b.CancellationReason, b.EnteredAtUtc,
            b.ExitedAtUtc, b.SpaceReleasedAtUtc, b.ActualStayMinutes, b.OverstayMinutes,
            b.OverstayBillableHours, b.OverstayAmountPaisa, b.OpenedByStaffName, b.EnteredByStaffName,
            b.ExitedByStaffName, paymentItems, overstayItems, b.CreatedAtUtc));
    }
}
