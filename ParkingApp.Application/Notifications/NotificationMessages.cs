using ParkingApp.Application.Common.Helpers;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Notifications;

/// <summary>
/// Every notification's wording, in one place so the copy stays consistent
/// and can be reviewed (or translated) without hunting through handlers.
/// Times are shown in Kathmandu time.
/// </summary>
public static class NotificationMessages
{
    private static Dictionary<string, string> BookingData(Booking booking) => new()
    {
        ["bookingId"] = booking.Id.ToString(),
        ["facilityId"] = booking.FacilityId.ToString()
    };

    private static string Vehicle(Booking booking)
        => booking.VehicleType == VehicleTypeEnum.TwoWheeler ? "two-wheeler" : "four-wheeler";

    private static string Plate(Booking booking, string? plate)
        => string.IsNullOrWhiteSpace(plate) ? Vehicle(booking) : $"{Vehicle(booking)} {plate}";

    private static string Window(Booking booking)
        => $"{LocalTime.FormatTime(booking.StartsAtUtc)}–{LocalTime.FormatTime(booking.EndsAtUtc)}";

    private static string Npr(long paisa) => $"NPR {paisa / 100m:0.##}";

    // ---- Rider -----------------------------------------------------------

    public static NotificationMessage BookingConfirmed(Booking booking, string facilityName) => new(
        NotificationTypeEnum.BookingConfirmed,
        "Booking confirmed",
        $"Your space at {facilityName} is reserved for {LocalTime.Format(booking.StartsAtUtc)} ({Window(booking)}). Show your pass at the gate.",
        BookingData(booking));

    public static NotificationMessage BookingExpired(Booking booking, string facilityName) => new(
        NotificationTypeEnum.BookingExpired,
        "Booking expired",
        $"Payment for your booking at {facilityName} wasn't completed in time, so the space was released.",
        BookingData(booking));

    public static NotificationMessage CheckedIn(Booking booking, string facilityName) => new(
        NotificationTypeEnum.CheckedIn,
        "Checked in",
        $"You're parked at {facilityName}. Your paid time ends at {LocalTime.FormatTime(booking.EndsAtUtc)}.",
        BookingData(booking));

    public static NotificationMessage CheckedOut(Booking booking, string facilityName) => new(
        NotificationTypeEnum.CheckedOut,
        "Checked out",
        $"Thanks for parking at {facilityName}. You stayed {booking.ActualStayMinutes ?? 0} minutes.",
        BookingData(booking));

    public static NotificationMessage OverstayChargeDue(Booking booking, string facilityName) => new(
        NotificationTypeEnum.OverstayChargeDue,
        "Overstay charge due",
        $"You stayed {booking.OverstayMinutes} minutes past your booking at {facilityName}. " +
        $"{Npr(booking.OverstayAmountPaisa ?? 0)} is due — tap to pay.",
        BookingData(booking));

    public static NotificationMessage BookingStartingSoon(Booking booking, string facilityName) => new(
        NotificationTypeEnum.BookingStartingSoon,
        "Your parking starts soon",
        $"Your booking at {facilityName} starts at {LocalTime.FormatTime(booking.StartsAtUtc)}. Have your pass ready at the gate.",
        BookingData(booking));

    public static NotificationMessage BookingEndingSoon(Booking booking, string facilityName, int minutesRemaining) => new(
        NotificationTypeEnum.BookingEndingSoon,
        "Your parking time is almost up",
        $"Your paid time at {facilityName} ends in {minutesRemaining} minute(s) at {LocalTime.FormatTime(booking.EndsAtUtc)}. Staying longer adds an overstay charge.",
        new Dictionary<string, string>(BookingData(booking)) { ["minutesRemaining"] = minutesRemaining.ToString() });

    public static NotificationMessage BookingTimeEnded(Booking booking, string facilityName, int graceMinutes) => new(
        NotificationTypeEnum.BookingTimeEnded,
        "Your parking time has ended",
        $"Your paid time at {facilityName} ended at {LocalTime.FormatTime(booking.EndsAtUtc)}. " +
        (graceMinutes > 0
            ? $"Overstay charges start after a {graceMinutes}-minute grace period."
            : "Overstay charges may now apply."),
        BookingData(booking));

    public static NotificationMessage BookingCancelled(Booking booking, string facilityName) => new(
        NotificationTypeEnum.BookingCancelled,
        "Booking cancelled",
        $"Your booking at {facilityName} for {Window(booking)} was cancelled.",
        BookingData(booking));

    public static NotificationMessage OverstayPaid(Booking booking, string facilityName, long amountPaisa) => new(
        NotificationTypeEnum.OverstayPaid,
        "Overstay paid",
        $"Your {Npr(amountPaisa)} overstay payment for {facilityName} is settled. Thank you.",
        BookingData(booking));

    public static NotificationMessage LicenseReviewed(DrivingLicense license, ApprovalStatusEnum status, string? reason) => new(
        NotificationTypeEnum.LicenseReviewed,
        status == ApprovalStatusEnum.Verified ? "License verified" : $"License {status.ToDescription().ToLowerInvariant()}",
        status switch
        {
            ApprovalStatusEnum.Verified => "Your driving license is verified. You're all set to book.",
            ApprovalStatusEnum.Rejected => $"Your driving license was rejected{Reason(reason)} Please upload it again.",
            _ => $"Your driving license is now {status.ToDescription().ToLowerInvariant()}."
        },
        new Dictionary<string, string> { ["licenseId"] = license.Id.ToString() });

    public static NotificationMessage BirthdayGreeting(string? name) => new(
        NotificationTypeEnum.BirthdayGreeting,
        "Happy birthday! 🎉",
        string.IsNullOrWhiteSpace(name) ? "Wishing you a wonderful day from all of us at Parkwo." : $"Wishing you a wonderful day, {name}, from all of us at Parkwo.");

    // ---- Gate staff ------------------------------------------------------

    public static NotificationMessage StaffNewBooking(Booking booking, string? plate) => new(
        NotificationTypeEnum.StaffNewBooking,
        "New booking",
        $"A {Plate(booking, plate)} is booked for {LocalTime.Format(booking.StartsAtUtc)} ({Window(booking)}).",
        BookingData(booking));

    public static NotificationMessage StaffBookingCancelled(Booking booking, string? plate) => new(
        NotificationTypeEnum.StaffBookingCancelled,
        "Booking cancelled",
        $"The {Plate(booking, plate)} booked for {Window(booking)} was cancelled. The space is free again.",
        BookingData(booking));

    public static NotificationMessage StaffRiderArriving(Booking booking, string? plate, string? riderName) => new(
        NotificationTypeEnum.StaffRiderArriving,
        "Rider arriving",
        $"{(string.IsNullOrWhiteSpace(riderName) ? "A rider" : riderName)} ({Plate(booking, plate)}) is due at {LocalTime.FormatTime(booking.StartsAtUtc)}.",
        BookingData(booking));

    // ---- Submissions and status changes ----------------------------------

    public static NotificationMessage OrganizationSubmitted(Organization organization) => new(
        NotificationTypeEnum.OrganizationSubmitted,
        "Organization submitted",
        $"Your organization {organization.Name} was submitted for review. We'll let you know the decision.",
        new Dictionary<string, string> { ["organizationId"] = organization.Id.ToString() });

    public static NotificationMessage ProviderSubmitted(ParkingProvider provider) => new(
        NotificationTypeEnum.ProviderSubmitted,
        "Provider registered",
        "Your parking provider was registered. Add your facilities and we'll review them before they go live.",
        new Dictionary<string, string> { ["providerId"] = provider.Id.ToString() });

    public static NotificationMessage FacilitySubmitted(ParkingFacility facility) => new(
        NotificationTypeEnum.FacilitySubmitted,
        "Facility submitted for review",
        $"Your parking {facility.Name} was submitted. Riders will see it once our team verifies it.",
        new Dictionary<string, string> { ["facilityId"] = facility.Id.ToString() });

    public static NotificationMessage LicenseSubmitted(DrivingLicense license) => new(
        NotificationTypeEnum.LicenseSubmitted,
        "License submitted",
        $"Your driving license {license.LicenseNumber} was submitted for review.",
        new Dictionary<string, string> { ["licenseId"] = license.Id.ToString() });

    public static NotificationMessage WithdrawalRequested(WithdrawalRequest withdrawal) => new(
        NotificationTypeEnum.WithdrawalRequested,
        "Withdrawal requested",
        $"Your withdrawal of NPR {withdrawal.NetPayoutNpr:0.##} was received and is awaiting review.",
        WithdrawalData(withdrawal));

    public static NotificationMessage WithdrawalCancelled(WithdrawalRequest withdrawal) => new(
        NotificationTypeEnum.WithdrawalCancelled,
        "Withdrawal cancelled",
        $"Your withdrawal of NPR {withdrawal.NetPayoutNpr:0.##} was cancelled.",
        WithdrawalData(withdrawal));

    public static NotificationMessage Promotion(string title, string body, string? dataJson, Guid campaignId) => new(
        NotificationTypeEnum.Promotion,
        title,
        body,
        new Dictionary<string, string>(string.IsNullOrWhiteSpace(dataJson)
            ? new Dictionary<string, string>()
            : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(dataJson) ?? new Dictionary<string, string>())
        {
            ["campaignId"] = campaignId.ToString()
        });

    // ---- Parking owner ---------------------------------------------------

    private static string Reason(string? reason) => string.IsNullOrWhiteSpace(reason) ? "." : $": {reason.Trim()}.";

    private static NotificationMessage Reviewed(NotificationTypeEnum type, string what, string name, ApprovalStatusEnum status, string? reason, Dictionary<string, string> data) => new(
        type,
        $"{what} {status.ToDescription().ToLowerInvariant()}",
        status switch
        {
            ApprovalStatusEnum.Verified => $"{name} is verified.",
            ApprovalStatusEnum.Rejected => $"{name} was rejected{Reason(reason)}",
            _ => $"{name} is now {status.ToDescription().ToLowerInvariant()}."
        },
        data);

    public static NotificationMessage OrganizationReviewed(Organization organization, ApprovalStatusEnum status, string? reason)
        => Reviewed(NotificationTypeEnum.OrganizationReviewed, "Organization", organization.Name, status, reason,
            new() { ["organizationId"] = organization.Id.ToString() });

    public static NotificationMessage FacilityReviewed(ParkingFacility facility, ApprovalStatusEnum status, string? reason)
        => Reviewed(NotificationTypeEnum.FacilityReviewed, "Facility", facility.Name, status, reason,
            new() { ["facilityId"] = facility.Id.ToString() });

    public static NotificationMessage CapacityReviewed(ParkingFacility facility, bool approved, string? reason) => new(
        NotificationTypeEnum.CapacityReviewed,
        approved ? "Capacity change approved" : "Capacity change rejected",
        approved
            ? $"{facility.Name} now has {facility.TwoWheelerOccupancy} two-wheeler and {facility.FourWheelerOccupancy} four-wheeler spaces."
            : $"The capacity change for {facility.Name} was rejected{Reason(reason)}",
        new Dictionary<string, string> { ["facilityId"] = facility.Id.ToString() });

    public static NotificationMessage PayoutAccountVerified(Guid providerId) => new(
        NotificationTypeEnum.PayoutAccountVerified,
        "Payout account verified",
        "Your bank account is verified. You can now request withdrawals.",
        new Dictionary<string, string> { ["providerId"] = providerId.ToString() });

    private static Dictionary<string, string> WithdrawalData(WithdrawalRequest w) => new()
    {
        ["withdrawalId"] = w.Id.ToString(),
        ["providerId"] = w.ProviderId.ToString()
    };

    public static NotificationMessage WithdrawalApproved(WithdrawalRequest w) => new(
        NotificationTypeEnum.WithdrawalApproved,
        "Withdrawal approved",
        $"Your withdrawal of NPR {w.NetPayoutNpr:0.##} is approved and will be sent to your bank shortly.",
        WithdrawalData(w));

    public static NotificationMessage WithdrawalRejected(WithdrawalRequest w, string reason) => new(
        NotificationTypeEnum.WithdrawalRejected,
        "Withdrawal rejected",
        $"Your withdrawal of NPR {w.NetPayoutNpr:0.##} was rejected{Reason(reason)}",
        WithdrawalData(w));

    public static NotificationMessage WithdrawalSentToBank(WithdrawalRequest w) => new(
        NotificationTypeEnum.WithdrawalSentToBank,
        "Payout on its way",
        $"NPR {w.NetPayoutNpr:0.##} has been sent to {w.BankName}.",
        WithdrawalData(w));

    public static NotificationMessage WithdrawalPaid(WithdrawalRequest w) => new(
        NotificationTypeEnum.WithdrawalPaid,
        "Payout received",
        $"NPR {w.NetPayoutNpr:0.##} has been paid into your {w.BankName} account.",
        WithdrawalData(w));

    public static NotificationMessage WithdrawalFailed(WithdrawalRequest w, string reason) => new(
        NotificationTypeEnum.WithdrawalFailed,
        "Payout failed",
        $"The transfer of NPR {w.NetPayoutNpr:0.##} to {w.BankName} failed{Reason(reason)} Check your payout account and request again.",
        WithdrawalData(w));

    public static NotificationMessage NewReview(ParkingFacility facility, int rating) => new(
        NotificationTypeEnum.NewReview,
        "New review",
        $"{facility.Name} received a {rating}-star review.",
        new Dictionary<string, string> { ["facilityId"] = facility.Id.ToString() });
}
