using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Models;
using ParkingApp.Application.ParkingProviders;
using ParkingApp.Application.ParkingProviders.Commands.CancelWithdrawal;
using ParkingApp.Application.ParkingProviders.Commands.Create;
using ParkingApp.Application.ParkingProviders.Commands.RequestWithdrawal;
using ParkingApp.Application.ParkingProviders.Commands.UpdatePayoutAccount;
using ParkingApp.Application.ParkingProviders.Commands.UpdatePayoutFrequency;
using ParkingApp.Application.ParkingProviders.Queries.GetParkingProviders;
using ParkingApp.Application.ParkingProviders.Queries.GetProviderEarnings;
using ParkingApp.Application.ParkingProviders.Queries.GetProviderWithdrawals;
using ParkingApp.Domain.Common.Enums;
using ParkingApp.Infrastructure.Auth;

namespace ParkingApp.Api.Apis;

public class ParkingProviderApi : EndpointGroupBase
{
    public override void Map(IEndpointRouteBuilder app)
    {
        app.MapGroup("parking-providers")
            .MapPost(CreateParkingProvider, "", "")
            .MapGet(ListParkingProviders, "", "")
            .MapGet(GetParkingProvidersInit, "init", "")
            // Add or change the bank account earnings are paid into (owner only).
            .MapPut(UpdatePayoutAccount, "{providerId:guid}/payout-account", "")
            // Switch between weekly and monthly withdrawals (owner only).
            .MapPut(UpdatePayoutFrequency, "{providerId:guid}/payout-frequency", "")
            // Revenue page: withdrawable balance, pending earnings, Withdraw button state.
            .MapGet(GetEarnings, "{providerId:guid}/earnings", "")
            // The Withdraw button: saves a request for BackOffice review; moves no money.
            .MapPost(RequestWithdrawal, "{providerId:guid}/withdrawals", "")
            .MapGet(ListWithdrawals, "{providerId:guid}/withdrawals", "")
            .MapPost(CancelWithdrawal, "{providerId:guid}/withdrawals/{withdrawalId:guid}/cancel", "")
            .RequireAuthorization(ProfileCompleteRequirement.PolicyName);
    }

    private static IResult GetParkingProvidersInit()
        => Results.Ok(new
        {
            ProviderTypes = ListModel<ProviderTypeEnum>.FromEnum(),
            PayoutFrequencies = ListModel<PayoutFrequencyEnum>.FromEnum()
        });

    private static async Task<IResult> CreateParkingProvider(ISender sender, IServiceProvider serviceProvider,
        CreateParkingProviderCommand request, CancellationToken cancellationToken)
        => await ExecuteCommand<CreateParkingProviderCommand, Guid>(sender,
            request, serviceProvider, cancellationToken);

    private static async Task<IResult> ListParkingProviders(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetParkingProvidersQuery, GetParkingProvidersResponse>(sender,
            new GetParkingProvidersQuery(), serviceProvider, cancellationToken);

    private static async Task<IResult> UpdatePayoutAccount(ISender sender, IServiceProvider serviceProvider,
        Guid providerId, PayoutAccountInput request, CancellationToken cancellationToken)
        => await ExecuteCommand<UpdatePayoutAccountCommand, Unit>(sender,
            new UpdatePayoutAccountCommand(providerId, request), serviceProvider, cancellationToken);

    private static async Task<IResult> UpdatePayoutFrequency(ISender sender, IServiceProvider serviceProvider,
        Guid providerId, UpdatePayoutFrequencyRequest request, CancellationToken cancellationToken)
        => await ExecuteCommand<UpdatePayoutFrequencyCommand, Unit>(sender,
            new UpdatePayoutFrequencyCommand(providerId, request.PayoutFrequency), serviceProvider, cancellationToken);

    private static async Task<IResult> GetEarnings(ISender sender, IServiceProvider serviceProvider,
        Guid providerId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetProviderEarningsQuery, GetProviderEarningsResponse>(sender,
            new GetProviderEarningsQuery(providerId), serviceProvider, cancellationToken);

    private static async Task<IResult> RequestWithdrawal(ISender sender, IServiceProvider serviceProvider,
        Guid providerId, CancellationToken cancellationToken)
        => await ExecuteCommand<RequestWithdrawalCommand, Guid>(sender,
            new RequestWithdrawalCommand(providerId), serviceProvider, cancellationToken);

    private static async Task<IResult> ListWithdrawals(ISender sender, IServiceProvider serviceProvider,
        Guid providerId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetProviderWithdrawalsQuery, GetProviderWithdrawalsResponse>(sender,
            new GetProviderWithdrawalsQuery(providerId), serviceProvider, cancellationToken);

    private static async Task<IResult> CancelWithdrawal(ISender sender, IServiceProvider serviceProvider,
        Guid providerId, Guid withdrawalId, CancellationToken cancellationToken)
        => await ExecuteCommand<CancelWithdrawalCommand, Unit>(sender,
            new CancelWithdrawalCommand(providerId, withdrawalId), serviceProvider, cancellationToken);

    /// <summary>Body of PUT payout-frequency: <c>{ "payoutFrequency": 1 }</c> (1 Weekly, 2 Monthly).</summary>
    public sealed record UpdatePayoutFrequencyRequest(PayoutFrequencyEnum PayoutFrequency);
}
