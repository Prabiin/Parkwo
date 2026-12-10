using ParkingApp.Domain.Common.Base;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Domain;

/// <summary>
/// How one facility charges one vehicle type by length of stay: price slabs
/// ("up to 30 minutes: NPR 50", "up to 60 minutes: NPR 80"...) and an optional
/// repeating charge after the last slab ("then NPR 50 for every started hour").
/// One rule per facility and vehicle type.
/// </summary>
public class ParkingChargeRule : AuditableEntity
{
    public Guid FacilityId { get; set; }
    public ParkingFacility? Facility { get; set; }

    public VehicleTypeEnum VehicleType { get; set; }

    /// <summary>Inactive rules are kept but not offered for pricing.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>After the last slab: length of each extra block, in minutes. Null = no extra charge (last slab is the cap).</summary>
    public int? ExtraEveryMinutes { get; set; }

    /// <summary>After the last slab: price of each started extra block.</summary>
    public decimal? ExtraPriceNpr { get; set; }

    public ICollection<ParkingChargeSlab> Slabs { get; set; } = new List<ParkingChargeSlab>();
}

/// <summary>A stay up to <see cref="UpToMinutes"/> (inclusive) costs <see cref="PriceNpr"/> in total.</summary>
public class ParkingChargeSlab
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid RuleId { get; set; }
    public int UpToMinutes { get; set; }
    public decimal PriceNpr { get; set; }
}
