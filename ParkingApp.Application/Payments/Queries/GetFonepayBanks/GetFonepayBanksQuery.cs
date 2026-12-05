using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.Payments.Queries.GetFonepayBanks;

/// <summary>
/// The banks the rider can pay through with Fonepay Checkout, for the bank
/// picker. Fetched from Fonepay on every call (it is the bank's own list, and
/// the server holds the signing key), with the rider's phone number passed
/// along as Fonepay asks.
/// </summary>
public sealed record GetFonepayBanksQuery
    : IRequestResult<GetFonepayBanksQuery, GetFonepayBanksResponse>;

public sealed record GetFonepayBanksResponse(IReadOnlyList<FonepayCheckoutBank> Banks);

public sealed class GetFonepayBanksQueryHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IEnumerable<IFonepayCheckoutBanks> providers)
    : IRequestResultHandler<GetFonepayBanksQuery, GetFonepayBanksResponse>
{
    public async Task<Result<GetFonepayBanksResponse>> Handle(
        GetFonepayBanksQuery request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<GetFonepayBanksResponse>.Failure("Authentication required.", 401);

        var provider = providers.FirstOrDefault();
        if (provider is null)
            return Result<GetFonepayBanksResponse>.Failure("Fonepay Checkout is not available.", 404);

        var phone = await context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId.Value)
            .Select(u => u.PhoneNumber)
            .FirstOrDefaultAsync(cancellationToken);

        try
        {
            var banks = await provider.GetBanksAsync(phone, cancellationToken);
            return Result<GetFonepayBanksResponse>.Success(new GetFonepayBanksResponse(banks));
        }
        catch (PaymentGatewayException ex)
        {
            return Result<GetFonepayBanksResponse>.Failure(ex.Message, 502);
        }
    }
}
