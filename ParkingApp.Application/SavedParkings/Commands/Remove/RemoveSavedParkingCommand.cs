using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.SavedParkings.Commands.Remove;

/// <summary>
/// Removes one of the rider's bookmarks by its id. A bookmark that does not
/// exist, or belongs to someone else, answers 404.
/// </summary>
public sealed record RemoveSavedParkingCommand(Guid SavedId)
    : IRequestResult<RemoveSavedParkingCommand, Unit>;

public sealed class RemoveSavedParkingCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<RemoveSavedParkingCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RemoveSavedParkingCommand request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<Unit>.Failure("Authentication required.", 401);

        var saved = await context.SavedParkings
            .FirstOrDefaultAsync(
                s => s.Id == request.SavedId && s.UserId == userId,
                cancellationToken);

        if (saved is null)
            return Result<Unit>.Failure("Saved parking not found.", 404);

        context.SavedParkings.Remove(saved);

        await context.SaveChangesAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}
