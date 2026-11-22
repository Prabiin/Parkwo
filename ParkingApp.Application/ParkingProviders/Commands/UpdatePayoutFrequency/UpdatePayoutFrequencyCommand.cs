using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Commands.UpdatePayoutFrequency;

/// <summary>
/// Switches between weekly and monthly withdrawals. Earnings already
/// withdrawn are unaffected; the next withdrawable window is simply measured
/// on the new calendar.
/// </summary>
public sealed record UpdatePayoutFrequencyCommand(Guid ProviderId, PayoutFrequencyEnum PayoutFrequency)
    : IRequestResult<UpdatePayoutFrequencyCommand, Unit>;

public sealed class UpdatePayoutFrequencyCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<UpdatePayoutFrequencyCommand, Unit>
{
    public async Task<Result<Unit>> Handle(UpdatePayoutFrequencyCommand request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<Unit>.Failure("Authentication required.", 401);

        var provider = await context.ParkingProviders
            .FirstOrDefaultAsync(p => p.Id == request.ProviderId, cancellationToken);

        if (provider is null)
            return Result<Unit>.Failure("Parking provider not found.", 404);

        if (!await ProviderOwnership.IsOwnerAsync(context, userId.Value, provider.Id, cancellationToken))
            return Result<Unit>.Failure("Only the owner can change the payout frequency.", 403);

        provider.PayoutFrequency = request.PayoutFrequency;
        provider.UpdatedAtUtc = DateTimeOffset.UtcNow;
        provider.UpdatedBy = userId;

        await context.SaveChangesAsync(cancellationToken);
        return Result<Unit>.Success(Unit.Value);
    }
}
