using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.BackOffice.Queries.GetBookingById;
using ParkingApp.Application.BackOffice.Queries.GetBookings;
using ParkingApp.Application.BackOffice.Queries.GetPayments;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Api.Apis.BackOffice.Bookings;

/// <summary>
/// Read-only BackOffice insight into bookings and the money around them:
/// bookings, prepaid payments and overstay payments. Each list carries a
/// summary over the whole filtered set for the page's KPI tiles.
/// </summary>
public class BackOfficeBookingsApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice");

        group.MapGet("bookings", ListBookings)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Bookings", "List");
        group.MapGet("bookings/{bookingId:guid}", BookingDetail)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Bookings", "View");

        group.MapGet("payments", ListPayments)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Payments", "List");
        group.MapGet("payments/{paymentId:guid}", PaymentDetail)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Payments", "View");

        group.MapGet("overstay-payments", ListOverstayPayments)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("OverstayPayments", "List");
        group.MapGet("overstay-payments/{paymentId:guid}", OverstayPaymentDetail)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("OverstayPayments", "View");
    }

    private static async Task<IResult> ListBookings(ISender sender, IServiceProvider serviceProvider,
        BookingStatusEnum? status, Guid? facilityId, Guid? providerId, Guid? userId, bool? isWalkIn,
        VehicleTypeEnum? vehicleType, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? search,
        bool? includeDeleted, int? page, int? pageSize, CancellationToken cancellationToken)
        => await ExecuteQuery<GetBookingsQuery, GetBookingsResponse>(sender,
            new GetBookingsQuery(status, facilityId, providerId, userId, isWalkIn, vehicleType, fromUtc, toUtc,
                search, includeDeleted ?? false, page ?? 1, pageSize ?? 20),
            serviceProvider, cancellationToken);

    private static async Task<IResult> BookingDetail(ISender sender, IServiceProvider serviceProvider,
        Guid bookingId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetBookingByIdQuery, GetBookingByIdResponse>(sender,
            new GetBookingByIdQuery(bookingId), serviceProvider, cancellationToken);

    private static Task<IResult> ListPayments(ISender sender, IServiceProvider serviceProvider,
        PaymentStatusEnum? status, PaymentGatewayEnum? gateway, PaymentMethodEnum? method,
        Guid? facilityId, Guid? providerId, Guid? bookingId, bool? verifiedManually, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        string? search, int? page, int? pageSize, CancellationToken cancellationToken)
        => ExecuteQuery<GetPaymentsQuery, GetPaymentsResponse>(sender,
            new GetPaymentsQuery(PaymentKind.Booking, status, gateway, method, facilityId, providerId, bookingId,
                verifiedManually, fromUtc, toUtc, search, page ?? 1, pageSize ?? 20),
            serviceProvider, cancellationToken);

    private static Task<IResult> PaymentDetail(ISender sender, IServiceProvider serviceProvider,
        Guid paymentId, CancellationToken cancellationToken)
        => ExecuteQuery<GetPaymentByIdQuery, GetPaymentByIdResponse>(sender,
            new GetPaymentByIdQuery(PaymentKind.Booking, paymentId), serviceProvider, cancellationToken);

    private static Task<IResult> ListOverstayPayments(ISender sender, IServiceProvider serviceProvider,
        PaymentStatusEnum? status, PaymentGatewayEnum? gateway, PaymentMethodEnum? method,
        Guid? facilityId, Guid? providerId, Guid? bookingId, bool? verifiedManually, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        string? search, int? page, int? pageSize, CancellationToken cancellationToken)
        => ExecuteQuery<GetPaymentsQuery, GetPaymentsResponse>(sender,
            new GetPaymentsQuery(PaymentKind.Overstay, status, gateway, method, facilityId, providerId, bookingId,
                verifiedManually, fromUtc, toUtc, search, page ?? 1, pageSize ?? 20),
            serviceProvider, cancellationToken);

    private static Task<IResult> OverstayPaymentDetail(ISender sender, IServiceProvider serviceProvider,
        Guid paymentId, CancellationToken cancellationToken)
        => ExecuteQuery<GetPaymentByIdQuery, GetPaymentByIdResponse>(sender,
            new GetPaymentByIdQuery(PaymentKind.Overstay, paymentId), serviceProvider, cancellationToken);
}
