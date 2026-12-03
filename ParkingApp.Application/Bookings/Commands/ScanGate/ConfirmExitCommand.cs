using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Bookings.Commands.ScanGate;

/// <summary>
/// Staff let a parked vehicle out without its pass — lost phone, flat battery,
/// a photo that will not scan. The booking is picked from the facility's
/// parked list (after the attendant matches the plate) instead of being read
/// from a QR, and from there it is exactly the scanned exit: same rules, same
/// server clock, same overstay snapshot, same rider notification. Works for app
/// bookings and walk-ins alike. Only an exit: entry still needs the pass (or,
/// for a walk-in, the payment confirmation).
/// </summary>
public sealed record ConfirmExitCommand(Guid BookingId, Guid FacilityId)
    : IRequestResult<ConfirmExitCommand, ScanGateResponse>;

public sealed class ConfirmExitCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IOptions<PassSettings> passSettings,
    INotificationWriter notifications)
    : IRequestResultHandler<ConfirmExitCommand, ScanGateResponse>
{
    public async Task<Result<ScanGateResponse>> Handle(
        ConfirmExitCommand request,
        CancellationToken cancellationToken = default)
    {
        var staffId = currentUser.StaffId;
        if (staffId is null)
            return Result<ScanGateResponse>.Failure("Authentication required.", 401);

        if (!await GateAccess.CanScanAsync(context, staffId.Value, request.FacilityId, cancellationToken))
            return Result<ScanGateResponse>.Failure("You are not authorised to record exits at this facility.", 403);

        var now = DateTimeOffset.UtcNow;

        // SERIALIZABLE like the scan: a tap here racing a scan of the same pass
        // must not close the stay twice or record two overstays.
        await using var transaction = await context.BeginSerializableTransactionAsync(cancellationToken);

        var booking = await context.Bookings
            .Include(b => b.Vehicle)
            .Include(b => b.Facility)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId && !b.IsDeleted, cancellationToken);

        if (booking is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<ScanGateResponse>.Failure("Booking not found.", 404);
        }

        if (booking.FacilityId != request.FacilityId)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<ScanGateResponse>.Failure("This booking is not for this facility.", 403);
        }

        var outcome = GateRules.CheckExit(booking.Status);
        if (outcome != ScanOutcomeEnum.Accepted)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<ScanGateResponse>.Failure(GateExit.Refusal(outcome, booking.Status), 409);
        }

        var exit = await GateExit.CompleteAsync(
            context, notifications, passSettings.Value, booking, staffId.Value, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<ScanGateResponse>.Success(exit with
        {
            Message = $"Exit confirmed by staff. {exit.Message}".Trim()
        });
    }
}
