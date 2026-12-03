using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Bookings.Commands.ScanGate;
using ParkingApp.Application.Bookings.Queries.GetParkedVehicles;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Payments.Commands.ConfirmCash;
using ParkingApp.Infrastructure.Auth;

namespace ParkingApp.Api.Apis;

/// <summary>
/// Single-gate scan endpoints used by staff phones. Every route is
/// facility-scoped: the facility id in the body is not decoration, it is what
/// the handler authorises the caller against, so a pass cannot be presented at
/// the wrong lot. Staff-only: the scanner is always a Parkwo staff member, and
/// the policy also holds back the route until the generated password is changed.
/// </summary>
public class GateApi : EndpointGroupBase
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("gate")
            .RequireAuthorization(StaffPasswordChangedRequirement.PolicyName);

        group.MapPost(ScanGate, "entry-exit", "");
        // Lost-pass fallback: find the parked vehicle, then confirm its exit.
        group.MapGet(ParkedVehicles, "parked", "");
        group.MapPost(ConfirmExit, "bookings/{bookingId:guid}/exit", "");
        group.MapPost(ConfirmCashPayment, "payments/{paymentId:guid}/confirm-cash", "");
        group.MapPost(ConfirmCashOverstayPayment, "overstay-payments/{paymentId:guid}/confirm-cash", "");
    }

    private static async Task<IResult> ScanGate(ISender sender, IServiceProvider serviceProvider,
        ScanGateCommand request, CancellationToken cancellationToken)
        => await ExecuteCommand<ScanGateCommand, ScanGateResponse>(sender,
            request, serviceProvider, cancellationToken);

    private static async Task<IResult> ParkedVehicles(ISender sender, IServiceProvider serviceProvider,
        Guid facilityId, string? search, CancellationToken cancellationToken)
        => await ExecuteQuery<GetParkedVehiclesQuery, GetParkedVehiclesResponse>(sender,
            new GetParkedVehiclesQuery(facilityId, search), serviceProvider, cancellationToken);

    private static async Task<IResult> ConfirmExit(ISender sender, IServiceProvider serviceProvider,
        Guid bookingId, ConfirmExitRequest request, CancellationToken cancellationToken)
        => await ExecuteCommand<ConfirmExitCommand, ScanGateResponse>(sender,
            new ConfirmExitCommand(bookingId, request.FacilityId), serviceProvider, cancellationToken);

    private static async Task<IResult> ConfirmCashPayment(ISender sender, IServiceProvider serviceProvider,
        Guid paymentId, ConfirmCashPaymentCommand request, CancellationToken cancellationToken)
        => await ExecuteCommand<ConfirmCashPaymentCommand, ConfirmCashPaymentResponse>(sender,
            request with { PaymentId = paymentId }, serviceProvider, cancellationToken);

    private static async Task<IResult> ConfirmCashOverstayPayment(ISender sender, IServiceProvider serviceProvider,
        Guid paymentId, ConfirmCashOverstayPaymentCommand request, CancellationToken cancellationToken)
        => await ExecuteCommand<ConfirmCashOverstayPaymentCommand, ConfirmCashOverstayPaymentResponse>(sender,
            request with { PaymentId = paymentId }, serviceProvider, cancellationToken);
}

public sealed record ConfirmExitRequest(Guid FacilityId);
