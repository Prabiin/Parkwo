using ParkingApp.Application.Bookings.Queries.Shared;

namespace ParkingApp.Application.Bookings.Queries.GetActiveBooking;

/// <param name="Current">
/// The vehicle that is parked right now; else the soonest paid booking that
/// has not ended; else an unpaid hold that has not lapsed. Null when none.
/// </param>
/// <param name="UnsettledOverstay">
/// The oldest completed booking whose overstay charge is unpaid. While this
/// is set, creating a new booking is refused (409).
/// </param>
public sealed record GetActiveBookingResponse(
    RiderBookingItemResponse? Current,
    RiderBookingItemResponse? UnsettledOverstay);
