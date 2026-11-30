using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.BackOffice.Commands.ReviewWithdrawal;
using ParkingApp.Application.BackOffice.Commands.SettleWithdrawal;
using ParkingApp.Application.BackOffice.Commands.VerifyPayoutAccount;
using ParkingApp.Application.BackOffice.Queries.GetWithdrawalById;
using ParkingApp.Application.BackOffice.Queries.GetWithdrawals;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Api.Apis.BackOffice.Withdrawals;

/// <summary>
/// BackOffice side of owner withdrawals: the review queue, approve / reject,
/// and confirming transfers the job sent to the bank. Also verifying a
/// provider's payout account, which approval depends on.
/// </summary>
public class BackOfficeWithdrawalsApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice");

        // ?status=1 for the review queue, ?status=5 for transfers awaiting confirmation.
        group.MapGet("withdrawals", List)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Withdrawals", "List");

        group.MapGet("withdrawals/{withdrawalId:guid}", Detail)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Withdrawals", "View");

        group.MapPut("withdrawals/{withdrawalId:guid}/approve", Approve)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Withdrawals", "Approve");

        group.MapPut("withdrawals/{withdrawalId:guid}/reject", Reject)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Withdrawals", "Decline");

        group.MapPut("withdrawals/{withdrawalId:guid}/mark-paid", MarkPaid)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Withdrawals", "Edit");

        group.MapPut("withdrawals/{withdrawalId:guid}/mark-failed", MarkFailed)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Withdrawals", "Edit");

        group.MapPut("parking-providers/{providerId:guid}/payout-account/verify", VerifyPayoutAccount)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Providers", "Edit");
    }

    private static async Task<IResult> List(ISender sender, IServiceProvider serviceProvider,
        WithdrawalStatusEnum? status, int? page, int? pageSize, CancellationToken cancellationToken)
        => await ExecuteQuery<GetWithdrawalsQuery, GetWithdrawalsResponse>(sender,
            new GetWithdrawalsQuery(status, page ?? 1, pageSize ?? 20), serviceProvider, cancellationToken);

    private static async Task<IResult> Detail(ISender sender, IServiceProvider serviceProvider,
        Guid withdrawalId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetWithdrawalByIdQuery, GetWithdrawalByIdResponse>(sender,
            new GetWithdrawalByIdQuery(withdrawalId), serviceProvider, cancellationToken);

    private static async Task<IResult> Approve(ISender sender, IServiceProvider serviceProvider,
        Guid withdrawalId, ReviewNoteRequest? request, CancellationToken cancellationToken)
        => await ExecuteCommand<ApproveWithdrawalCommand, Unit>(sender,
            new ApproveWithdrawalCommand(withdrawalId, request?.Note), serviceProvider, cancellationToken);

    private static async Task<IResult> Reject(ISender sender, IServiceProvider serviceProvider,
        Guid withdrawalId, ReasonRequest request, CancellationToken cancellationToken)
        => await ExecuteCommand<RejectWithdrawalCommand, Unit>(sender,
            new RejectWithdrawalCommand(withdrawalId, request.Reason), serviceProvider, cancellationToken);

    private static async Task<IResult> MarkPaid(ISender sender, IServiceProvider serviceProvider,
        Guid withdrawalId, BankReferenceRequest? request, CancellationToken cancellationToken)
        => await ExecuteCommand<MarkWithdrawalPaidCommand, Unit>(sender,
            new MarkWithdrawalPaidCommand(withdrawalId, request?.BankReference), serviceProvider, cancellationToken);

    private static async Task<IResult> MarkFailed(ISender sender, IServiceProvider serviceProvider,
        Guid withdrawalId, ReasonRequest request, CancellationToken cancellationToken)
        => await ExecuteCommand<MarkWithdrawalFailedCommand, Unit>(sender,
            new MarkWithdrawalFailedCommand(withdrawalId, request.Reason), serviceProvider, cancellationToken);

    private static async Task<IResult> VerifyPayoutAccount(ISender sender, IServiceProvider serviceProvider,
        Guid providerId, CancellationToken cancellationToken)
        => await ExecuteCommand<VerifyPayoutAccountCommand, Unit>(sender,
            new VerifyPayoutAccountCommand(providerId), serviceProvider, cancellationToken);

    public sealed record ReviewNoteRequest(string? Note);
    public sealed record ReasonRequest(string Reason);
    public sealed record BankReferenceRequest(string? BankReference);
}
