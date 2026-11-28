using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using RefreshTokenEntity = ParkingApp.Domain.RefreshToken;

namespace ParkingApp.Application.Features.Logout.Command;

/// <param name="DeviceToken">
/// Optional FCM token of this install. When sent, the device is unregistered in
/// the same call, so a signed-out phone stops receiving the account's pushes.
/// </param>
public sealed record LogoutCommand(string RefreshToken, string? DeviceToken = null) : IRequestResult<LogoutCommand, LogoutResponse>;

public sealed class LogoutCommandHandler(IApplicationDbContext context)
    : IRequestResultHandler<LogoutCommand, LogoutResponse>
{
    public async Task<Result<LogoutResponse>> Handle(LogoutCommand request, CancellationToken cancellationToken = default)
    {
        var token = await context.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.Token == request.RefreshToken, cancellationToken);

        if (token is not null && token.IsActive)
        {
            token.Revoke("Logged out");
            await context.SaveChangesAsync(cancellationToken);
        }

        if (token is not null && !string.IsNullOrWhiteSpace(request.DeviceToken))
        {
            var deviceToken = request.DeviceToken.Trim();
            await context.PushDevices
                .Where(d => d.Token == deviceToken && d.UserId == token.UserId)
                .ExecuteDeleteAsync(cancellationToken);
        }

        return Result<LogoutResponse>.Success(new LogoutResponse("Signed out successfully."));
    }
}