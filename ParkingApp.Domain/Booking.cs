using ParkingApp.Domain.Common.Base;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Domain;

/// <summary>
/// A prepaid reservation of one space of a given vehicle type at a facility,
/// for a bounded time window. The lot declares a capacity per type
/// (ParkingFacility.TwoWheelerOccupancy / FourWheelerOccupancy) but no discrete
/// spots, so a booking reserves "a space of that type, any spot" — availability
/// is the capacity minus the count of window-overlapping live bookings.
/// </summary>
public class Booking : AuditableEntity
{
    /// <summary>
    /// The rider account that owns this booking. Null for a walk-in: a rider at
    /// the gate with no Parkwo account. Nullability is the whole point — a
    /// walk-in is a real reservation that simply has no identity behind it,
    /// rather than a fabricated account pretending to be one.
    /// </summary>
    public Guid? UserId { get; private set; }

    public Guid FacilityId { get; private set; }

    /// <summary>
    /// The rider's vehicle, one owned by <see cref="UserId"/>. Null for a
    /// walk-in, whose vehicle is only ever the <see cref="WalkInPlateNumber"/>
    /// snapshot.
    /// </summary>
    public Guid? VehicleId { get; private set; }

    public VehicleTypeEnum VehicleType { get; private set; }

    /// <summary>
    /// True when gate staff opened this booking for a rider with no account.
    /// Such a booking has no <see cref="UserId"/> or <see cref="VehicleId"/>;
    /// the rider's details live in the snapshot fields below instead, so the row
    /// is self-describing at the gate and links to no one.
    /// </summary>
    public bool IsWalkInBooking { get; private set; }

    /// <summary>Walk-in rider's name, as volunteered at the gate. A snapshot, never verified.</summary>
    public string? WalkInRiderName { get; private set; }

    /// <summary>
    /// Walk-in rider's phone, as volunteered at the gate. Unverified by design:
    /// it is the lookup key for the exit fallback and a candidate for a later
    /// OTP-gated claim, never an authentication factor or a link to an account.
    /// </summary>
    public string? WalkInPhoneNumber { get; private set; }

    /// <summary>Walk-in vehicle plate, as volunteered at the gate. A snapshot, never verified.</summary>
    public string? WalkInPlateNumber { get; private set; }

    public DateTimeOffset StartsAtUtc { get; private set; }
    public DateTimeOffset EndsAtUtc { get; private set; }

    /// <summary>Hourly rate snapshotted at booking time so later price edits never rewrite history.</summary>
    public decimal PricePerHourNpr { get; private set; }

    public int BillableHours { get; private set; }

    public decimal TotalAmountNpr { get; private set; }

    /// <summary>
    /// Parkwo's cut of the rate, and the rest owed to the facility owner.
    /// Internal settlement figures only. The rate the rider is quoted already
    /// includes the payment gateway's cost, so neither number belongs in a
    /// rider-facing response — exposing them invites the reader to add a fee to
    /// a total that is already all-in. Kept on the row so settlement never has
    /// to re-derive them.
    /// </summary>
    public decimal PlatformFeeNpr { get; private set; }

    public decimal ProviderAmountNpr { get; private set; }

    public BookingStatusEnum Status { get; private set; }

    /// <summary>
    /// When an unpaid hold stops consuming capacity. Khalti's payment link
    /// expires in 60 minutes, so this stays below that window.
    /// </summary>
    public DateTimeOffset HoldExpiresAtUtc { get; private set; }

    public DateTimeOffset? ConfirmedAtUtc { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public string? CancellationReason { get; private set; }

    /// <summary>
    /// Soft-delete flag. A deleted walk-in disappears from the gate board and
    /// every walk-in lookup, but the row — and any payment history hanging off
    /// it — stays in the database. Only stays that no longer occupy a space may
    /// be deleted, so this never rewrites a live occupancy or an exit.
    /// </summary>
    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAtUtc { get; private set; }

    /// <summary>
    /// Random per-booking secret mixed into the gate pass signature. Rotating it
    /// invalidates every QR ever issued for this booking, so a screenshot that
    /// leaked can be cut off without touching the booking's identity.
    /// </summary>
    public Guid PassNonce { get; private set; }

    /// <summary>When the rider physically parked (entry scan).</summary>
    public DateTimeOffset? EnteredAtUtc { get; private set; }

    /// <summary>When the rider left (exit scan). Set together with <see cref="ExitedByStaffId"/>.</summary>
    public DateTimeOffset? ExitedAtUtc { get; private set; }

    /// <summary>
    /// Legacy rider-account gate operator. No longer written: the gate is
    /// operated by Parkwo staff (<see cref="EnteredByStaffId"/>), not by provider
    /// organizations. Kept so older rows stay self-describing.
    /// </summary>
    public Guid? EnteredByUserId { get; private set; }

    /// <summary>Legacy rider-account gate operator. No longer written.</summary>
    public Guid? ExitedByUserId { get; private set; }

    /// <summary>
    /// The staff member who opened a walk-in at the desk. Null for an app
    /// booking, which the rider created themselves. This is the "who let this
    /// vehicle in with no account" attribution the walk-in flow needs.
    /// </summary>
    public Guid? OpenedByStaffId { get; private set; }

    /// <summary>The staff member who admitted the vehicle. Keeps entry disputes attributable.</summary>
    public Guid? EnteredByStaffId { get; private set; }

    /// <summary>The staff member who released the vehicle on the way out.</summary>
    public Guid? ExitedByStaffId { get; private set; }

    // Navigation properties (gate operators, kept nullable — staff can be removed)
    public User? EnteredByUser { get; private set; }
    public User? ExitedByUser { get; private set; }
    public Staff? OpenedByStaff { get; private set; }
    public Staff? EnteredByStaff { get; private set; }
    public Staff? ExitedByStaff { get; private set; }

    /// <summary>
    /// Measured stay in whole minutes (entry to exit). Null until the exit scan.
    /// This is the real occupancy, independent of the window the rider prepaid.
    /// </summary>
    public int? ActualStayMinutes { get; private set; }

    /// <summary>
    /// Minutes past <see cref="EndsAtUtc"/> at the moment of exit. Zero for an
    /// early or on-time departure; positive means the space was held longer than
    /// it was paid for. Measured here, priced into
    /// <see cref="OverstayAmountPaisa"/> at the same moment.
    /// </summary>
    public int OverstayMinutes { get; private set; }

    /// <summary>
    /// Whole hours charged for the overstay, and what it costs, snapshotted at
    /// the exit scan. Null when the exit was on time, inside the grace window,
    /// or the facility prices the stay at zero — i.e. null means nothing is
    /// owed, which is exactly the condition the rider's pay button keys on.
    ///
    /// Written once and never revised, so the figure staff saw at the barrier,
    /// the figure the rider saw and the figure actually charged cannot drift —
    /// including when the grace window or the facility rate changes later.
    /// </summary>
    public int? OverstayBillableHours { get; private set; }
    public long? OverstayAmountPaisa { get; private set; }

    /// <summary>
    /// When the space actually became free. Normally the exit scan, but the
    /// sweeper can also stamp it for a vehicle that never got scanned out.
    /// Availability reads this instead of <see cref="EndsAtUtc"/> so leaving
    /// early hands the space back immediately rather than at the window's end.
    /// </summary>
    public DateTimeOffset? SpaceReleasedAtUtc { get; private set; }

    // Navigation properties
    public User? User { get; private set; }
    public ParkingFacility? Facility { get; private set; }
    public Vehicle? Vehicle { get; private set; }

    private Booking() { }

    public static Booking Create(
        Guid userId,
        Guid facilityId,
        Guid vehicleId,
        VehicleTypeEnum vehicleType,
        DateTimeOffset startsAtUtc,
        DateTimeOffset endsAtUtc,
        decimal pricePerHourNpr,
        int billableHours,
        decimal platformFeeNpr,
        int holdMinutes)
    {
        var totalAmount = pricePerHourNpr * billableHours;

        return new Booking
        {
            UserId = userId,
            FacilityId = facilityId,
            VehicleId = vehicleId,
            VehicleType = vehicleType,
            StartsAtUtc = startsAtUtc,
            EndsAtUtc = endsAtUtc,
            PricePerHourNpr = pricePerHourNpr,
            BillableHours = billableHours,
            TotalAmountNpr = totalAmount,
            PlatformFeeNpr = platformFeeNpr,
            ProviderAmountNpr = totalAmount - platformFeeNpr,
            Status = BookingStatusEnum.PendingPayment,
            HoldExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(holdMinutes),
            PassNonce = Guid.CreateVersion7(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    /// <summary>
    /// Opens an unpaid hold for a walk-in: a rider at the gate with no Parkwo
    /// account. Identity is captured as snapshots rather than a User/Vehicle
    /// row, so nothing the rider volunteers can be linked to — or poison — a
    /// real account. Name, phone and plate are all required at the gate: the
    /// phone is the exit-fallback lookup key and the plate is what staff match
    /// the physical vehicle against. The space is held and released exactly like
    /// an app booking; only the owner columns differ.
    /// </summary>
    public static Booking CreateWalkIn(
        Guid facilityId,
        VehicleTypeEnum vehicleType,
        DateTimeOffset startsAtUtc,
        DateTimeOffset endsAtUtc,
        decimal pricePerHourNpr,
        int billableHours,
        decimal platformFeeNpr,
        int holdMinutes,
        string riderName,
        string phoneNumber,
        string plateNumber,
        Guid openedByStaffId)
    {
        var totalAmount = pricePerHourNpr * billableHours;

        return new Booking
        {
            UserId = null,
            FacilityId = facilityId,
            VehicleId = null,
            VehicleType = vehicleType,
            IsWalkInBooking = true,
            OpenedByStaffId = openedByStaffId,
            WalkInRiderName = riderName.Trim(),
            WalkInPhoneNumber = phoneNumber.Trim(),
            WalkInPlateNumber = plateNumber.Trim(),
            StartsAtUtc = startsAtUtc,
            EndsAtUtc = endsAtUtc,
            PricePerHourNpr = pricePerHourNpr,
            BillableHours = billableHours,
            TotalAmountNpr = totalAmount,
            PlatformFeeNpr = platformFeeNpr,
            ProviderAmountNpr = totalAmount - platformFeeNpr,
            Status = BookingStatusEnum.PendingPayment,
            HoldExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(holdMinutes),
            PassNonce = Guid.CreateVersion7(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    /// <summary>Hold lapsed without payment — releases the space.</summary>
    public void Expire()
    {
        Status = BookingStatusEnum.Expired;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void Confirm()
    {
        Status = BookingStatusEnum.Confirmed;
        ConfirmedAtUtc = DateTimeOffset.UtcNow;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Gate entry scan. Records when the vehicle actually parked and which staff
    /// member let it in, which is the start of the measured stay. Deliberately
    /// takes the timestamp and the operator id from the caller so the recorded
    /// time is the server's, never the scanner device's (untrusted clocks).
    /// </summary>
    public void Activate(DateTimeOffset enteredAtUtc, Guid scannedByStaffId)
    {
        Status = BookingStatusEnum.Active;
        EnteredAtUtc = enteredAtUtc;
        EnteredByStaffId = scannedByStaffId;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Admits a walk-in at the moment its payment is acknowledged. A walk-in is
    /// already standing at the barrier with the staff member who took the money,
    /// so there is no second scan to wait for: acknowledging the payment is the
    /// entry. The paid window is re-anchored here so "two hours" means two hours
    /// of parking, not two hours counted from when the desk started typing. The
    /// pass issued afterwards is therefore an exit token, not an entry one.
    /// </summary>
    public void ActivateWalkIn(DateTimeOffset enteredAtUtc, Guid admittedByStaffId)
    {
        Activate(enteredAtUtc, admittedByStaffId);
        EndsAtUtc = enteredAtUtc.AddHours(BillableHours);
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Gate exit scan. Ends the measured stay and hands the space back. Called
    /// only after an entry scan, so <see cref="EnteredAtUtc"/> is always set and
    /// the stay length is always measurable.
    /// </summary>
    public void Complete(DateTimeOffset exitedAtUtc, Guid scannedByStaffId)
    {
        Status = BookingStatusEnum.Completed;
        ExitedAtUtc = exitedAtUtc;
        ExitedByStaffId = scannedByStaffId;
        SpaceReleasedAtUtc = exitedAtUtc;
        UpdatedAtUtc = DateTimeOffset.UtcNow;

        // Measured, not declared: the stay is whatever the gate actually saw,
        // and the overstay is the part of it the rider did not pay for.
        if (EnteredAtUtc is { } enteredAt)
        {
            ActualStayMinutes = (int)Math.Max(
                0, Math.Floor((exitedAtUtc - enteredAt).TotalMinutes));

            OverstayMinutes = (int)Math.Max(
                0, Math.Floor((exitedAtUtc - EndsAtUtc).TotalMinutes));
        }
    }

    /// <summary>
    /// Snapshots what the overstay costs. Called once, immediately after
    /// <see cref="Complete"/> and inside the same transaction, so two exit taps
    /// cannot record two different charges. Billable hours and amount are
    /// always positive — callers pass the result of the pricing helper, which
    /// returns null rather than a zero charge when nothing is owed.
    /// </summary>
    public void RecordOverstayCharge(int billableHours, long amountPaisa)
    {
        OverstayBillableHours = billableHours;
        OverstayAmountPaisa = amountPaisa;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Releases a space that was never scanned out — the rider drove off, or the
    /// window elapsed while the vehicle was still parked. Keeps the exit
    /// timestamp null so it is never mistaken for a real gate exit, and
    /// attributes the stay to the window the rider paid for.
    /// </summary>
    public void ReleaseSpaceWithoutExit(DateTimeOffset releasedAtUtc)
    {
        SpaceReleasedAtUtc = releasedAtUtc;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Rotates the pass secret, invalidating every QR already handed out for
    /// this booking. Used when a pass leaks (screenshot, shared photo) and the
    /// rider needs a fresh one without cancelling and rebooking.
    /// </summary>
    public void RotatePassNonce()
    {
        PassNonce = Guid.CreateVersion7();
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void Cancel(string? reason = null)
    {
        Status = BookingStatusEnum.Cancelled;
        CancelledAtUtc = DateTimeOffset.UtcNow;
        CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Soft-deletes the row. Callers are responsible for establishing that the
    /// stay no longer occupies a space — a parked vehicle must be scanned out
    /// first, because the exit scan is what measures the stay and prices any
    /// overstay.
    /// </summary>
    public void MarkDeleted(DateTimeOffset deletedAtUtc)
    {
        IsDeleted = true;
        DeletedAtUtc = deletedAtUtc;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// When the "starting soon" reminder (rider) and "arriving" alert (gate
    /// staff) went out. Stamped by the reminder job so each is sent once,
    /// however often the job runs.
    /// </summary>
    public DateTimeOffset? StartReminderSentAtUtc { get; private set; }

    /// <summary>
    /// The furthest end-window reminder sent: 0 none, 1 = 15 minutes, 2 = 10,
    /// 3 = 5, 4 = the paid time ended. Stamped in the same save as the
    /// notification, so a stage cannot be sent twice and a booking created
    /// inside the window skips the stages that were already missed.
    /// </summary>
    public int EndReminderStage { get; private set; }

    public DateTimeOffset? EndReminderSentAtUtc { get; private set; }

    public void MarkStartReminderSent(DateTimeOffset nowUtc) => StartReminderSentAtUtc = nowUtc;

    public void MarkEndReminderSent(int stage, DateTimeOffset nowUtc)
    {
        if (stage <= EndReminderStage)
            return;

        EndReminderStage = stage;
        EndReminderSentAtUtc = nowUtc;
    }

    public void MarkRefunded()
    {
        Status = BookingStatusEnum.Refunded;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}