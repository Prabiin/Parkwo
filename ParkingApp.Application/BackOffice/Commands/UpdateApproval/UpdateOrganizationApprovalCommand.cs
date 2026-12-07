using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.UpdateApproval;

public sealed record UpdateOrganizationApprovalCommand(
    Guid OrganizationId,
    ApprovalStatusEnum ApprovalStatus,
    string? RejectionReason)
    : IRequestResult<UpdateOrganizationApprovalCommand, Unit>;

public sealed class UpdateOrganizationApprovalCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    INotificationWriter notifications)
    : IRequestResultHandler<UpdateOrganizationApprovalCommand, Unit>
{
    public async Task<Result<Unit>> Handle(
        UpdateOrganizationApprovalCommand request,
        CancellationToken cancellationToken = default)
    {
        // A client acts only on their own provider's records.
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<Unit>();
        var providerId = scope.Value!.ProviderId;

        var organization = await context.Organizations
            .Where(o => providerId == null || (o.ParkingProvider != null && o.ParkingProvider.Id == providerId))
            .FirstOrDefaultAsync(o => o.Id == request.OrganizationId, cancellationToken);

        if (organization is null)
            return Result<Unit>.Failure("Organization not found.", 404);

        if (request.ApprovalStatus == ApprovalStatusEnum.Verified
            && !await ApprovalActionGuard.CanApproveAsync(context, currentUser.UserId, "Organizations", cancellationToken))
            return Result<Unit>.Failure("Approve permission required.", 403);

        if (request.ApprovalStatus == ApprovalStatusEnum.Rejected
            && !await ApprovalActionGuard.CanDeclineAsync(context, currentUser.UserId, "Organizations", cancellationToken))
            return Result<Unit>.Failure("Decline permission required.", 403);

        if (!ApprovalTransitions.IsAllowed(organization.ApprovalStatus, request.ApprovalStatus))
            return Result<Unit>.Failure(
                $"Cannot move organization from {organization.ApprovalStatus.ToDescription()} to {request.ApprovalStatus.ToDescription()}.", 400);

        organization.ApprovalStatus = request.ApprovalStatus;
        organization.RejectionReason = request.ApprovalStatus == ApprovalStatusEnum.Verified
            ? null
            : string.IsNullOrWhiteSpace(request.RejectionReason) ? null : request.RejectionReason.Trim();
        organization.UpdatedAtUtc = DateTimeOffset.UtcNow;
        organization.UpdatedBy = currentUser.UserId;

        notifications.ToUser(organization.OwnerUserId,
            NotificationMessages.OrganizationReviewed(organization, request.ApprovalStatus, organization.RejectionReason));

        await context.SaveChangesAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}
