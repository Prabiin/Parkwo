using FluentValidation;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Facilities.Queries.GetAllFacilityLocations;

public sealed class GetAllFacilityLocationsQueryValidator : AbstractValidator<GetAllFacilityLocationsQuery>
{
    public GetAllFacilityLocationsQueryValidator()
    {
        RuleFor(x => x.VehicleType)
            .IsInEnum()
            .When(x => x.VehicleType.HasValue);

        RuleFor(x => x.Query)
            .Must(BeValidSearchTerm)
            .WithMessage($"Enter a search term of {FacilityTextSearch.MinQueryLength} to "
                         + $"{FacilityTextSearch.MaxQueryLength} characters.");
    }

    private static bool BeValidSearchTerm(string? query)
    {
        if (!FacilityTextSearch.HasQuery(query))
            return true;

        var length = query!.Trim().Length;
        return length >= FacilityTextSearch.MinQueryLength
               && length <= FacilityTextSearch.MaxQueryLength;
    }
}
