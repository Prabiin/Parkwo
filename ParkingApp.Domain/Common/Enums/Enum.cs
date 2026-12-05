using System.ComponentModel;

namespace ParkingApp.Domain.Common.Enums;

public enum OtpTypeEnum
{
    [Description("Registration")]
    Registration = 1,
    [Description("Login")]
    Login = 2,
    [Description("Change phone number")]
    ChangePhoneNumber = 3,
    [Description("Delete account")]
    DeleteAccount = 4
}

public enum OtpStatusEnum
{
    [Description("Pending")]
    Pending = 1,
    [Description("Verified")]
    Verified = 2,
    [Description("Expired")]
    Expired = 3,
    [Description("Cancelled")]
    Cancelled = 4
}

public enum OtpChannelEnum
{
    [Description("SMS")]
    Sms = 1,
    [Description("Email")]
    Email = 2
}

public enum VehicleTypeEnum
{
    [Description("Two wheeler")]
    TwoWheeler = 1,
    [Description("Four wheeler")]
    FourWheeler = 2
}

public enum VehicleCategoryEnum
{
    [Description("Scooter")]
    Scooter = 1,
    [Description("Motorcycle")]
    Motorcycle = 2,
    [Description("Car / Jeep / Van")]
    CarJeepVan = 3
}

public enum LicenseCategoryEnum
{
    [Description("K (Scooter / Moped)")]
    K = 1,
    [Description("A (Motorcycle)")]
    A = 2,
    [Description("A1 (Heavy motorcycle)")]
    A1 = 3,
    [Description("B (Car / Jeep / Van)")]
    B = 4
}

public enum GenderEnum
{
    [Description("Male")]
    Male = 1,
    [Description("Female")]
    Female = 2,
    [Description("Other")]
    Other = 3
}

public enum ProviderTypeEnum
{
    [Description("Individual")]
    Individual = 1,
    [Description("Company")]
    Company = 2
}

public enum ApprovalStatusEnum
{
    [Description("Pending")]
    Pending = 1,
    [Description("Verified")]
    Verified = 2,
    [Description("Under review")]
    UnderReview = 3,
    [Description("Rejected")]
    Rejected = 4
}

public enum BackOfficeAccountTypeEnum
{
    [Description("Parkwo staff")]
    ParkwoStaff = 1,
    [Description("Client user")]
    ClientUser = 2
}

public enum OrganizationRoleEnum
{
    [Description("Owner")]
    Owner = 1,
    [Description("Admin")]
    Admin = 2,
    [Description("Monitor")]
    Monitor = 3
}

public enum BookingStatusEnum
{
    [Description("Pending payment")]
    PendingPayment = 1,
    [Description("Confirmed")]
    Confirmed = 2,
    [Description("Active")]
    Active = 3,
    [Description("Completed")]
    Completed = 4,
    [Description("Cancelled")]
    Cancelled = 5,
    [Description("Expired")]
    Expired = 6,
    [Description("Refunded")]
    Refunded = 7
}

/// <summary>How often a parking provider may withdraw their earnings. Chosen at registration.</summary>
public enum PayoutFrequencyEnum
{
    [Description("Weekly")]
    Weekly = 1,
    [Description("Monthly")]
    Monthly = 2
}

/// <summary>
/// The life of an owner's withdrawal request.
/// <code>
/// Requested ─► Approved ─► Processing ─► SentToBank ─► Paid
///    │  │          (BO)        (job)        (job)        (BO / bank)
///    │  └► Rejected (BO)                       └────────► Failed (BO / job)
///    └► Cancelled (owner, only while Requested)
/// </code>
/// Rejected, Cancelled and Failed release the earnings back to the owner's
/// balance; Paid is final. Requested, Approved, Processing and SentToBank are
/// "open" — a provider can have only one open request at a time.
/// </summary>
public enum WithdrawalStatusEnum
{
    [Description("Requested")]
    Requested = 1,
    [Description("Approved")]
    Approved = 2,
    [Description("Rejected")]
    Rejected = 3,
    [Description("Processing")]
    Processing = 4,
    [Description("Sent to bank")]
    SentToBank = 5,
    [Description("Paid")]
    Paid = 6,
    [Description("Failed")]
    Failed = 7,
    [Description("Cancelled")]
    Cancelled = 8
}

/// <summary>Which slice of the rider's bookings GET /bookings returns. Omit for all.</summary>
public enum BookingListScopeEnum
{
    [Description("Upcoming")]
    Upcoming = 1,
    [Description("History")]
    History = 2
}

public enum PaymentGatewayEnum
{
    [Description("None")]
    None = 0,
    [Description("Khalti")]
    Khalti = 1,
    /// <summary>Staff-only dynamic QR at the gate; confirmed by the staff verify button.</summary>
    [Description("Fonepay")]
    Fonepay = 2,
    /// <summary>
    /// Rider-app only: Fonepay Checkout (intent). The rider picks their bank and
    /// the app opens that bank's app with the payment filled in.
    /// </summary>
    [Description("Fonepay Checkout")]
    FonepayCheckout = 3
}

public enum PaymentMethodEnum
{
    [Description("Online")]
    Online = 1,
    [Description("Cash")]
    Cash = 2
}

/// <summary>
/// Why a payment exists. The two live in different tables, so a rider looking
/// at a booking's history only gets this field as the label that tells them
/// which charge a row was for.
/// </summary>
public enum PaymentPurposeEnum
{
    [Description("Booking payment")]
    Prepaid = 1,
    [Description("Overstay payment")]
    Overstay = 2
}

public enum ScanTypeEnum
{
    [Description("Entry")]
    Entry = 1,
    [Description("Exit")]
    Exit = 2
}

public enum ScanOutcomeEnum
{
    [Description("Accepted")]
    Accepted = 1,
    [Description("Already parked")]
    AlreadyParked = 2,
    [Description("Not checked in")]
    NotCheckedIn = 3,
    [Description("Already closed")]
    AlreadyClosed = 4,
    [Description("Pass is not valid yet")]
    TooEarly = 5,
    [Description("Pass has expired")]
    TooLate = 6,
    [Description("Unknown pass")]
    UnknownPass = 7,
    [Description("Pass does not belong to this facility")]
    WrongFacility = 8,
    [Description("Pass is not valid for this booking state")]
    InvalidState = 9,
    [Description("Payment is not settled")]
    NotPaid = 10,
    [Description("Overstay")]
    Overstay = 11
}

public enum PaymentStatusEnum
{
    [Description("Initiated")]
    Initiated = 1,
    [Description("Completed")]
    Completed = 2,
    [Description("Failed")]
    Failed = 3,
    [Description("Cancelled")]
    Cancelled = 4,
    [Description("Expired")]
    Expired = 5,
    [Description("Refunded")]
    Refunded = 6
}
/// <summary>The OS a push token was issued for. FCM needs no distinction, but it helps support and analytics.</summary>
public enum DevicePlatformEnum
{
    [Description("Android")]
    Android = 1,
    [Description("iOS")]
    Ios = 2,
    [Description("Web")]
    Web = 3
}

/// <summary>
/// What a notification is about. The app switches on this (sent as the
/// <c>type</c> data field) to choose the screen a tap opens, so values are
/// append-only: never renumber one the app may already know.
/// </summary>
public enum NotificationTypeEnum
{
    // Rider
    [Description("Booking confirmed")]
    BookingConfirmed = 1,
    [Description("Booking expired")]
    BookingExpired = 2,
    [Description("Checked in")]
    CheckedIn = 3,
    [Description("Checked out")]
    CheckedOut = 4,
    [Description("Overstay charge due")]
    OverstayChargeDue = 5,
    [Description("Booking starting soon")]
    BookingStartingSoon = 6,
    [Description("Booking ending soon")]
    BookingEndingSoon = 7,
    [Description("License reviewed")]
    LicenseReviewed = 8,
    [Description("Birthday greeting")]
    BirthdayGreeting = 9,

    // User actions and status changes. Append-only, like the values above.
    [Description("Organization submitted")]
    OrganizationSubmitted = 10,
    [Description("Provider submitted")]
    ProviderSubmitted = 11,
    [Description("Facility submitted")]
    FacilitySubmitted = 12,
    [Description("License submitted")]
    LicenseSubmitted = 13,
    [Description("Booking cancelled")]
    BookingCancelled = 14,
    [Description("Withdrawal requested")]
    WithdrawalRequested = 15,
    [Description("Withdrawal cancelled")]
    WithdrawalCancelled = 16,
    [Description("Overstay paid")]
    OverstayPaid = 17,
    [Description("Booking time ended")]
    BookingTimeEnded = 18,
    [Description("Promotion")]
    Promotion = 50,

    // Gate staff
    [Description("New booking")]
    StaffNewBooking = 20,
    [Description("Booking cancelled")]
    StaffBookingCancelled = 21,
    [Description("Rider arriving")]
    StaffRiderArriving = 22,

    // Parking owner
    [Description("Organization reviewed")]
    OrganizationReviewed = 40,
    [Description("Facility reviewed")]
    FacilityReviewed = 41,
    [Description("Capacity change reviewed")]
    CapacityReviewed = 42,
    [Description("Payout account verified")]
    PayoutAccountVerified = 43,
    [Description("Withdrawal approved")]
    WithdrawalApproved = 44,
    [Description("Withdrawal rejected")]
    WithdrawalRejected = 45,
    [Description("Withdrawal sent to bank")]
    WithdrawalSentToBank = 46,
    [Description("Withdrawal paid")]
    WithdrawalPaid = 47,
    [Description("Withdrawal failed")]
    WithdrawalFailed = 48,
    [Description("New review")]
    NewReview = 49
}

/// <summary>Where a notification's push delivery stands. The inbox row exists whatever this says.</summary>
public enum PushStatusEnum
{
    [Description("Pending")]
    Pending = 1,
    [Description("Sending")]
    Sending = 2,
    [Description("Sent")]
    Sent = 3,
    [Description("No registered device")]
    NoDevices = 4,
    [Description("Failed")]
    Failed = 5
}

/// <summary>Who a BackOffice notification campaign is addressed to.</summary>
public enum CampaignAudienceEnum
{
    [Description("All riders and owners")]
    AllUsers = 1,
    [Description("Parking owners")]
    Providers = 2,
    [Description("All gate staff")]
    GateStaff = 3,
    [Description("Staff at selected facilities")]
    FacilityStaff = 4,
    [Description("Selected users")]
    SelectedUsers = 5,
    [Description("Selected staff")]
    SelectedStaff = 6
}

/// <summary>
/// A campaign is saved as Draft, optionally scheduled, then Sent by the job.
/// Cancelled is terminal; Failed means fan-out could not be completed.
/// </summary>
public enum CampaignStatusEnum
{
    [Description("Draft")]
    Draft = 1,
    [Description("Scheduled")]
    Scheduled = 2,
    [Description("Sending")]
    Sending = 3,
    [Description("Sent")]
    Sent = 4,
    [Description("Cancelled")]
    Cancelled = 5,
    [Description("Failed")]
    Failed = 6
}

