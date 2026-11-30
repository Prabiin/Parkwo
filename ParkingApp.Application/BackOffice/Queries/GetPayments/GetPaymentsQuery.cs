using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetPayments;

/// <summary>Which payment table a query reads: prepaid booking payments or overstay charges.</summary>
public enum PaymentKind
{
    Booking = 1,
    Overstay = 2
}

public sealed record PaymentListItemResponse(
    Guid PaymentId,
    PaymentStatusEnum Status,
    string StatusDescription,
    PaymentGatewayEnum Gateway,
    PaymentMethodEnum Method,
    long AmountPaisa,
    string Currency,
    string? GatewayPaymentId,
    string? GatewayTransactionId,
    DateTimeOffset? PaidAtUtc,
    string? FailureReason,
    bool VerifiedManually,
    Guid BookingId,
    bool IsWalkInBooking,
    Guid FacilityId,
    string FacilityName,
    Guid ProviderId,
    Guid? UserId,
    string? RiderName,
    string? RiderPhone,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Totals over every attempt that matches the filters (not just the page).
/// "Collected" is money that actually arrived: completed attempts. Refunded
/// money is reported separately rather than netted, so both stay visible.
/// </summary>
public sealed record PaymentSummaryResponse(
    int TotalAttempts,
    int CompletedCount,
    int FailedCount,
    int RefundedCount,
    int ManuallyVerifiedCount,
    long CollectedPaisa,
    long CollectedOnlinePaisa,
    long CollectedCashPaisa,
    long RefundedPaisa);

public sealed record GetPaymentsResponse(
    IReadOnlyList<PaymentListItemResponse> Payments,
    PaymentSummaryResponse Summary,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record GetPaymentByIdResponse(
    PaymentListItemResponse Payment,
    string? VerifiedManuallyByStaffName,
    DateTimeOffset? VerifiedManuallyAtUtc,
    DateTimeOffset? UpdatedAtUtc);

/// <summary>
/// BackOffice payment attempts, newest first, from either the prepaid
/// payments table or the overstay payments table (<see cref="Kind"/>). The
/// date range is on when the attempt was created. <see cref="Search"/> matches
/// the gateway ids, the rider's name or phone, or the walk-in snapshot.
/// </summary>
public sealed record GetPaymentsQuery(
    PaymentKind Kind,
    PaymentStatusEnum? Status,
    PaymentGatewayEnum? Gateway,
    PaymentMethodEnum? Method,
    Guid? FacilityId,
    Guid? ProviderId,
    Guid? BookingId,
    bool? VerifiedManually,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    string? Search,
    int Page = 1,
    int PageSize = 20)
    : IRequestResult<GetPaymentsQuery, GetPaymentsResponse>;

public sealed class GetPaymentsQueryValidator : AbstractValidator<GetPaymentsQuery>
{
    public GetPaymentsQueryValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
        RuleFor(x => x.Gateway).IsInEnum().When(x => x.Gateway.HasValue);
        RuleFor(x => x.Method).IsInEnum().When(x => x.Method.HasValue);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.ToUtc)
            .GreaterThanOrEqualTo(x => x.FromUtc)
            .When(x => x.FromUtc.HasValue && x.ToUtc.HasValue);
    }
}

public sealed class GetPaymentsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetPaymentsQuery, GetPaymentsResponse>
{
    public async Task<Result<GetPaymentsResponse>> Handle(GetPaymentsQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<GetPaymentsResponse>.Failure("Unauthorized.", 401);

        var query = PaymentRows.For(context, request.Kind);
        if (scope.AccountType == BackOfficeAccountTypeEnum.ClientUser)
        {
            if (scope.CustomerProviderId is null)
                return Result<GetPaymentsResponse>.Failure("Client account is not linked to a provider.", 403);
            query = query.Where(p => p.ProviderId == scope.CustomerProviderId);
        }

        if (request.Status is { } status)
            query = query.Where(p => p.Status == status);
        if (request.Gateway is { } gateway)
            query = query.Where(p => p.Gateway == gateway);
        if (request.Method is { } method)
            query = query.Where(p => p.Method == method);
        if (request.FacilityId is { } facilityId)
            query = query.Where(p => p.FacilityId == facilityId);
        if (request.ProviderId is { } providerId)
            query = query.Where(p => p.ProviderId == providerId);
        if (request.BookingId is { } bookingId)
            query = query.Where(p => p.BookingId == bookingId);
        if (request.VerifiedManually is { } manual)
            query = query.Where(p => (p.VerifiedManuallyByStaffId != null) == manual);
        if (request.FromUtc is { } from)
            query = query.Where(p => p.CreatedAtUtc >= from);
        if (request.ToUtc is { } to)
            query = query.Where(p => p.CreatedAtUtc <= to);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(p =>
                (p.GatewayPaymentId != null && p.GatewayPaymentId.ToLower().Contains(term))
                || (p.GatewayTransactionId != null && p.GatewayTransactionId.ToLower().Contains(term))
                || (p.RiderName != null && p.RiderName.ToLower().Contains(term))
                || (p.RiderPhone != null && p.RiderPhone.Contains(term)));
        }

        var summary = await query
            .GroupBy(_ => 1)
            .Select(g => new PaymentSummaryResponse(
                g.Count(),
                g.Count(p => p.Status == PaymentStatusEnum.Completed),
                g.Count(p => p.Status == PaymentStatusEnum.Failed),
                g.Count(p => p.Status == PaymentStatusEnum.Refunded),
                g.Count(p => p.VerifiedManuallyByStaffId != null),
                g.Where(p => p.Status == PaymentStatusEnum.Completed).Sum(p => p.AmountPaisa),
                g.Where(p => p.Status == PaymentStatusEnum.Completed && p.Method == PaymentMethodEnum.Online).Sum(p => p.AmountPaisa),
                g.Where(p => p.Status == PaymentStatusEnum.Completed && p.Method == PaymentMethodEnum.Cash).Sum(p => p.AmountPaisa),
                g.Where(p => p.Status == PaymentStatusEnum.Refunded).Sum(p => p.AmountPaisa)))
            .FirstOrDefaultAsync(cancellationToken)
            ?? new PaymentSummaryResponse(0, 0, 0, 0, 0, 0, 0, 0, 0);

        var rows = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result<GetPaymentsResponse>.Success(new GetPaymentsResponse(
            rows.Select(PaymentRows.ToResponse).ToList(), summary, request.Page, request.PageSize, summary.TotalAttempts));
    }
}

/// <summary>One payment attempt, with who confirmed it when it was settled by hand.</summary>
public sealed record GetPaymentByIdQuery(PaymentKind Kind, Guid PaymentId)
    : IRequestResult<GetPaymentByIdQuery, GetPaymentByIdResponse>;

public sealed class GetPaymentByIdQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetPaymentByIdQuery, GetPaymentByIdResponse>
{
    public async Task<Result<GetPaymentByIdResponse>> Handle(GetPaymentByIdQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<GetPaymentByIdResponse>.Failure("Unauthorized.", 401);

        var query = PaymentRows.For(context, request.Kind);
        if (scope.AccountType == BackOfficeAccountTypeEnum.ClientUser)
        {
            if (scope.CustomerProviderId is null)
                return Result<GetPaymentByIdResponse>.Failure("Client account is not linked to a provider.", 403);
            query = query.Where(p => p.ProviderId == scope.CustomerProviderId);
        }

        var row = await query.FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken);

        if (row is null)
            return Result<GetPaymentByIdResponse>.Failure("Payment not found.", 404);

        string? staffName = null;
        if (row.VerifiedManuallyByStaffId is { } staffId)
        {
            staffName = await context.Staffs.AsNoTracking()
                .Where(s => s.Id == staffId)
                .Select(s => s.FullName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return Result<GetPaymentByIdResponse>.Success(new GetPaymentByIdResponse(
            PaymentRows.ToResponse(row), staffName, row.VerifiedManuallyAtUtc, row.UpdatedAtUtc));
    }
}

/// <summary>
/// The prepaid and overstay tables have the same columns, so both are
/// projected into one row shape and filtered by one pipeline. The projection
/// uses an object initializer (not a constructor) so EF can still translate
/// filters applied after it.
/// </summary>
internal static class PaymentRows
{
    public static IQueryable<PaymentRow> For(IApplicationDbContext context, PaymentKind kind)
        => kind == PaymentKind.Overstay
            ? context.OverstayPayments.AsNoTracking().Select(p => new PaymentRow
            {
                Id = p.Id,
                Status = p.Status,
                Gateway = p.Gateway,
                Method = p.Method,
                AmountPaisa = p.AmountPaisa,
                Currency = p.Currency,
                GatewayPaymentId = p.GatewayPaymentId,
                GatewayTransactionId = p.GatewayTransactionId,
                PaidAtUtc = p.PaidAtUtc,
                FailureReason = p.FailureReason,
                VerifiedManuallyByStaffId = p.VerifiedManuallyByStaffId,
                VerifiedManuallyAtUtc = p.VerifiedManuallyAtUtc,
                BookingId = p.BookingId,
                IsWalkInBooking = p.Booking!.IsWalkInBooking,
                FacilityId = p.Booking.FacilityId,
                FacilityName = p.Booking.Facility!.Name,
                ProviderId = p.Booking.Facility.ProviderId,
                UserId = p.UserId,
                RiderName = p.Booking.IsWalkInBooking ? p.Booking.WalkInRiderName : p.Booking.User!.FullName,
                RiderPhone = p.Booking.IsWalkInBooking ? p.Booking.WalkInPhoneNumber : p.Booking.User!.PhoneNumber,
                CreatedAtUtc = p.CreatedAtUtc,
                UpdatedAtUtc = p.UpdatedAtUtc
            })
            : context.Payments.AsNoTracking().Select(p => new PaymentRow
            {
                Id = p.Id,
                Status = p.Status,
                Gateway = p.Gateway,
                Method = p.Method,
                AmountPaisa = p.AmountPaisa,
                Currency = p.Currency,
                GatewayPaymentId = p.GatewayPaymentId,
                GatewayTransactionId = p.GatewayTransactionId,
                PaidAtUtc = p.PaidAtUtc,
                FailureReason = p.FailureReason,
                VerifiedManuallyByStaffId = p.VerifiedManuallyByStaffId,
                VerifiedManuallyAtUtc = p.VerifiedManuallyAtUtc,
                BookingId = p.BookingId,
                IsWalkInBooking = p.Booking!.IsWalkInBooking,
                FacilityId = p.Booking.FacilityId,
                FacilityName = p.Booking.Facility!.Name,
                ProviderId = p.Booking.Facility.ProviderId,
                UserId = p.UserId,
                RiderName = p.Booking.IsWalkInBooking ? p.Booking.WalkInRiderName : p.Booking.User!.FullName,
                RiderPhone = p.Booking.IsWalkInBooking ? p.Booking.WalkInPhoneNumber : p.Booking.User!.PhoneNumber,
                CreatedAtUtc = p.CreatedAtUtc,
                UpdatedAtUtc = p.UpdatedAtUtc
            });

    public static PaymentListItemResponse ToResponse(PaymentRow p) => new(
        p.Id, p.Status, p.Status.ToDescription(), p.Gateway, p.Method, p.AmountPaisa, p.Currency,
        p.GatewayPaymentId, p.GatewayTransactionId, p.PaidAtUtc, p.FailureReason,
        p.VerifiedManuallyByStaffId != null, p.BookingId, p.IsWalkInBooking, p.FacilityId,
        p.FacilityName, p.ProviderId, p.UserId, p.RiderName, p.RiderPhone, p.CreatedAtUtc);
}

internal sealed class PaymentRow
{
    public Guid Id { get; init; }
    public PaymentStatusEnum Status { get; init; }
    public PaymentGatewayEnum Gateway { get; init; }
    public PaymentMethodEnum Method { get; init; }
    public long AmountPaisa { get; init; }
    public string Currency { get; init; } = default!;
    public string? GatewayPaymentId { get; init; }
    public string? GatewayTransactionId { get; init; }
    public DateTimeOffset? PaidAtUtc { get; init; }
    public string? FailureReason { get; init; }
    public Guid? VerifiedManuallyByStaffId { get; init; }
    public DateTimeOffset? VerifiedManuallyAtUtc { get; init; }
    public Guid BookingId { get; init; }
    public bool IsWalkInBooking { get; init; }
    public Guid FacilityId { get; init; }
    public string FacilityName { get; init; } = default!;
    public Guid ProviderId { get; init; }
    public Guid? UserId { get; init; }
    public string? RiderName { get; init; }
    public string? RiderPhone { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset? UpdatedAtUtc { get; init; }
}
