using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetWithdrawals;

/// <summary>
/// The BackOffice withdrawal queue. Filter by status (e.g. Requested for the
/// review queue, SentToBank for transfers awaiting confirmation); oldest
/// first, so the longest-waiting owner is handled first.
/// </summary>
public sealed record GetWithdrawalsQuery(WithdrawalStatusEnum? Status, int Page = 1, int PageSize = 20)
    : IRequestResult<GetWithdrawalsQuery, GetWithdrawalsResponse>;

public sealed class GetWithdrawalsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetWithdrawalsQuery, GetWithdrawalsResponse>
{
    public async Task<Result<GetWithdrawalsResponse>> Handle(
        GetWithdrawalsQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<GetWithdrawalsResponse>.Failure("Unauthorized.", 401);

        var query = context.WithdrawalRequests.AsNoTracking();
        if (scope.AccountType == BackOfficeAccountTypeEnum.ClientUser)
        {
            if (scope.CustomerProviderId is null)
                return Result<GetWithdrawalsResponse>.Failure("Client account is not linked to a provider.", 403);
            query = query.Where(w => w.ProviderId == scope.CustomerProviderId);
        }

        if (request.Status is { } status)
            query = query.Where(w => w.Status == status);

        var totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderBy(w => w.RequestedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(w => new
            {
                w.Id,
                w.Status,
                w.ProviderId,
                OwnerName = w.Provider!.OwnerUserId != null
                    ? w.Provider.OwnerUser!.FullName
                    : w.Provider.OwnerOrganization!.Name,
                OwnerPhone = w.Provider.OwnerUserId != null ? w.Provider.OwnerUser!.PhoneNumber : null,
                w.EarningsNpr,
                w.TransferFeeNpr,
                w.NetPayoutNpr,
                w.BankName,
                w.RequestedAtUtc,
                AccountVerified = w.Provider.PayoutAccountVerifiedAtUtc != null
                                  && w.Provider.PayoutAccountNumber == w.AccountNumber
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new WithdrawalListItemResponse(
                r.Id,
                r.Status,
                r.Status.ToDescription(),
                r.ProviderId,
                r.OwnerName,
                r.OwnerPhone,
                r.EarningsNpr,
                r.TransferFeeNpr,
                r.NetPayoutNpr,
                r.BankName,
                r.AccountVerified,
                r.RequestedAtUtc))
            .ToList();

        return Result<GetWithdrawalsResponse>.Success(new GetWithdrawalsResponse(
            items, request.Page, request.PageSize, totalCount));
    }
}
