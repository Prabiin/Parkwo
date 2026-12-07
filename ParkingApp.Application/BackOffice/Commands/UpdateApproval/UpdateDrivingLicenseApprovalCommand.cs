using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.UpdateApproval;

public sealed record UpdateDrivingLicenseApprovalCommand(
    Guid LicenseId,
    ApprovalStatusEnum ApprovalStatus,
    string? RejectionReason)
    : IRequestResult<UpdateDrivingLicenseApprovalCommand, Unit>;

public sealed class UpdateDrivingLicenseApprovalCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    INotificationWriter notifications)
    : IRequestResultHandler<UpdateDrivingLicenseApprovalCommand, Unit>
{
    public async Task<Result<Unit>> Handle(
        UpdateDrivingLicenseApprovalCommand request,
        CancellationToken cancellationToken = default)
    {
        // A client acts only on their own provider's records.
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<Unit>();
        var providerId = scope.Value!.ProviderId;

        var license = await context.DrivingLicenses
            .Where(d => providerId == null || context.Bookings.Any(b => b.UserId == d.UserId && b.Facility!.ProviderId == providerId))
            .FirstOrDefaultAsync(d => d.Id == request.LicenseId, cancellationToken);

        if (license is null)
            return Result<Unit>.Failure("Driving license not found.", 404);

        if (request.ApprovalStatus == ApprovalStatusEnum.Verified
            && !await ApprovalActionGuard.CanApproveAsync(context, currentUser.UserId, "Licenses", cancellationToken))
            return Result<Unit>.Failure("Approve permission required.", 403);

        if (request.ApprovalStatus == ApprovalStatusEnum.Rejected
            && !await ApprovalActionGuard.CanDeclineAsync(context, currentUser.UserId, "Licenses", cancellationToken))
            return Result<Unit>.Failure("Decline permission required.", 403);

        if (!ApprovalTransitions.IsAllowed(license.ApprovalStatus, request.ApprovalStatus))
            return Result<Unit>.Failure(
                $"Cannot move license from {license.ApprovalStatus.ToDescription()} to {request.ApprovalStatus.ToDescription()}.", 400);

        license.ApplyReview(request.ApprovalStatus, request.RejectionReason);

        notifications.ToUser(license.UserId,
            NotificationMessages.LicenseReviewed(license, request.ApprovalStatus, request.RejectionReason));

        await context.SaveChangesAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}
