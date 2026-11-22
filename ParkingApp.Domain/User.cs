using ParkingApp.Domain.Common.Base;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Domain;

public class User : AuditableEntity
{
    public string? FullName { get; set; }
    public string PhoneNumber { get; set; } = default!;
    public string? Email { get; set; }
    public GenderEnum? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public bool IsPhoneVerified { get; set; }
    public string? ProfileImageUrl { get; set; }

    /// <summary>
    /// The year the birthday email last went out. Lets the job re-run safely
    /// (after a restart or a failed send) without greeting anyone twice.
    /// </summary>
    public int? LastBirthdayGreetingYear { get; set; }

    // Navigation properties
    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
    public ICollection<Vehicle> Vehicles { get; set; } = [];
    public DrivingLicense? DrivingLicense { get; set; }
    public ParkingProvider? ParkingProvider { get; set; }
    public ICollection<UserOrganization> OrganizationMemberships { get; set; } = [];
}