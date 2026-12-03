using ParkingApp.Application.Bookings.Commands.ScanGate;
using ParkingApp.Application.Bookings.Queries.GetParkedVehicles;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Tests;

/// <summary>
/// Lost-pass fallback: staff find the parked vehicle and confirm its exit.
/// The exit itself is the shared <c>GateExit</c> step the scan uses, so these
/// lock the parts that are new — finding the vehicle and the refusal wording.
/// </summary>
public class StaffConfirmedExitTests
{
    [Theory]
    [InlineData("BA 12 PA 3456", "ba12pa3456")]
    [InlineData("ba-12-pa-3456", "ba12pa3456")]
    [InlineData("  9800000000 ", "9800000000")]
    [InlineData(null, "")]
    public void Search_ignores_case_spaces_and_dashes(string? raw, string expected)
        => Assert.Equal(expected, GetParkedVehiclesQueryHandler.Normalize(raw));

    [Fact]
    public void A_plate_typed_without_spaces_finds_the_stored_plate()
        => Assert.Contains(
            GetParkedVehiclesQueryHandler.Normalize("ba12pa"),
            GetParkedVehiclesQueryHandler.Normalize("BA 12 PA 3456"));

    [Fact]
    public void Only_a_parked_vehicle_can_be_let_out()
    {
        Assert.Equal(ScanOutcomeEnum.Accepted, GateRules.CheckExit(BookingStatusEnum.Active));
        Assert.Equal(ScanOutcomeEnum.AlreadyClosed, GateRules.CheckExit(BookingStatusEnum.Completed));
        Assert.NotEqual(ScanOutcomeEnum.Accepted, GateRules.CheckExit(BookingStatusEnum.Confirmed));
        Assert.NotEqual(ScanOutcomeEnum.Accepted, GateRules.CheckExit(BookingStatusEnum.PendingPayment));
    }

    [Theory]
    [InlineData(ScanOutcomeEnum.AlreadyClosed, BookingStatusEnum.Completed, "already closed")]
    [InlineData(ScanOutcomeEnum.NotCheckedIn, BookingStatusEnum.PendingPayment, "not been paid")]
    [InlineData(ScanOutcomeEnum.NotCheckedIn, BookingStatusEnum.Confirmed, "No entry")]
    public void A_refused_exit_says_why(ScanOutcomeEnum outcome, BookingStatusEnum status, string expected)
        => Assert.Contains(expected, GateExit.Refusal(outcome, status));

    [Fact]
    public void The_search_term_is_bounded()
    {
        var validator = new GetParkedVehiclesQueryValidator();

        Assert.True(validator.Validate(new GetParkedVehiclesQuery(Guid.NewGuid(), "BA 12")).IsValid);
        Assert.False(validator.Validate(new GetParkedVehiclesQuery(Guid.Empty, null)).IsValid);
        Assert.False(validator.Validate(new GetParkedVehiclesQuery(Guid.NewGuid(), new string('x', 101))).IsValid);
    }
}
