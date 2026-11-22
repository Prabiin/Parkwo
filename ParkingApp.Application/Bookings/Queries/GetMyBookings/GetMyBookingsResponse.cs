using ParkingApp.Application.Bookings.Queries.Shared;

namespace ParkingApp.Application.Bookings.Queries.GetMyBookings;

public sealed record GetMyBookingsResponse(
    IReadOnlyList<RiderBookingItemResponse> Bookings,
    int Page,
    int PageSize,
    int TotalCount,
    bool HasMore);
