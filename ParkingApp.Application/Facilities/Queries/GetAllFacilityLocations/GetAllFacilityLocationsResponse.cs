using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Facilities.Queries.GetAllFacilityLocations;

public record FacilityLocationResponse(
    Guid Id,
    string Name,
    string Address,
    double? Latitude,
    double? Longitude,
    ApprovalStatusEnum ApprovalStatus,
    string ApprovalStatusDescription,
    double? AverageRating,
    int RatingCount,
    string? FirstImageUrl,
    bool IsFree,
    int TwoWheelerOccupancy,
    int FourWheelerOccupancy);

public record GetAllFacilityLocationsResponse(
    IReadOnlyList<FacilityLocationResponse> Facilities);
