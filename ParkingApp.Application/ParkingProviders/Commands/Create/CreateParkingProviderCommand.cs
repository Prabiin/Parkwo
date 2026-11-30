using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Commands.Create;

/// <param name="PayoutAccount">
/// Required: all rider payments land in Parkwo's account, and this is where
/// Parkwo sends the owner's share.
/// </param>
/// <param name="PayoutFrequency">How often the owner can withdraw: Weekly (1) or Monthly (2).</param>
public sealed record CreateParkingProviderCommand(
    ProviderTypeEnum ProviderType,
    Guid? OrganizationId,
    PayoutAccountInput PayoutAccount,
    PayoutFrequencyEnum PayoutFrequency)
    : IRequestResult<CreateParkingProviderCommand, Guid>;

public sealed class CreateParkingProviderCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    INotificationWriter notifications)
    : IRequestResultHandler<CreateParkingProviderCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateParkingProviderCommand request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<Guid>.Failure("Authentication required.", 401);

        var providerType = request.ProviderType;

        var provider = new ParkingProvider
        {
            ProviderType = providerType,
            PayoutFrequency = request.PayoutFrequency,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        provider.SetPayoutAccount(
            request.PayoutAccount.BankName,
            request.PayoutAccount.BranchName,
            request.PayoutAccount.AccountName,
            PayoutAccountInputValidator.Normalize(request.PayoutAccount.AccountNumber));

        if (providerType == ProviderTypeEnum.Individual)
        {
            if (request.OrganizationId is not null)
                return Result<Guid>.Failure(
                    "OrganizationId is not allowed for an individual parking provider.");

            var alreadyIndividual = await context.ParkingProviders
                .AnyAsync(p => p.OwnerUserId == userId, cancellationToken);

            if (alreadyIndividual)
                return Result<Guid>.Failure(
                    "You already have an individual parking provider profile.", 409);

            provider.OwnerUserId = userId;
        }
        else
        {
            if (request.OrganizationId is null)
                return Result<Guid>.Failure(
                    "OrganizationId is required for a company parking provider.");

            var isOwner = await context.UserOrganizations
                .AnyAsync(m => m.UserId == userId
                               && m.OrganizationId == request.OrganizationId
                               && m.Role == OrganizationRoleEnum.Owner, cancellationToken);

            if (!isOwner)
                return Result<Guid>.Failure(
                    "You must own the organization to register it as a parking provider.", 403);

            var alreadyRegistered = await context.ParkingProviders
                .AnyAsync(p => p.OwnerOrganizationId == request.OrganizationId, cancellationToken);

            if (alreadyRegistered)
                return Result<Guid>.Failure(
                    "This organization already has a parking provider profile.", 409);

            provider.OwnerOrganizationId = request.OrganizationId;
        }

        context.ParkingProviders.Add(provider);

        // The caller is the individual owner, or the organization's owner;
        // organization members are deliberately not notified.
        notifications.ToUser(userId.Value, NotificationMessages.ProviderSubmitted(provider));
        await context.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(provider.Id);
    }
}