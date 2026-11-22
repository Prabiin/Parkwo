namespace ParkingApp.Application.SavedParkings.Queries.GetSavedParkings;

/// <param name="IsFree">True for a Parkwo free parking (green card, Navigate only).</param>
/// <param name="IsAvailable">
/// False when the place can no longer be used: a paid lot that lost its
/// verification, or a free parking that was unpublished. Kept in the list so
/// the rider can remove it, but the app should not offer Book or Navigate.
/// </param>
/// <param name="TwoWheelerPricePerHourNpr">Null for free parkings and for lots with no space of that type.</param>
public sealed record SavedParkingItemResponse(
    Guid SavedId,
    bool IsFree,
    Guid? FacilityId,
    Guid? FreeParkingId,
    string Name,
    string Address,
    double? Latitude,
    double? Longitude,
    string? CoverImageUrl,
    double? AverageRating,
    int ReviewCount,
    int TwoWheelerOccupancy,
    int FourWheelerOccupancy,
    decimal? TwoWheelerPricePerHourNpr,
    decimal? FourWheelerPricePerHourNpr,
    bool IsAvailable,
    DateTimeOffset SavedAtUtc);

public sealed record GetSavedParkingsResponse(IReadOnlyList<SavedParkingItemResponse> Saved);
