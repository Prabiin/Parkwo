using Microsoft.AspNetCore.Mvc;
using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Sms;
using ParkingApp.Application.Sms.Commands;
using ParkingApp.Application.Sms.Queries;

namespace ParkingApp.Api.Apis.BackOffice.SmsOtp;

public class BackOfficeSmsOtpApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice");

        group.MapGet("sms/config", Config)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("SmsOtp", "View");
        group.MapGet("sms/balance", Balance)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("SmsOtp", "View");
        group.MapGet("sms/status/{id:guid}", Status)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("SmsOtp", "View");
        group.MapGet("sms/dlr/{campaignId:guid}", DeliveryReport)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("SmsOtp", "View");
        group.MapPost("sms/send", Send)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("SmsOtp", "Add");
    }

    private static async Task<IResult> Config(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetSmsConfigQuery, SmsConfigResponse>(sender,
            new GetSmsConfigQuery(), serviceProvider, cancellationToken);

    private static async Task<IResult> Balance(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetSmsBalanceQuery, SmsApiResponse>(sender,
            new GetSmsBalanceQuery(), serviceProvider, cancellationToken);

    private static async Task<IResult> Status(Guid id, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetSmsStatusQuery, SmsApiResponse>(sender,
            new GetSmsStatusQuery(id), serviceProvider, cancellationToken);

    private static async Task<IResult> DeliveryReport(Guid campaignId, ISender sender, IServiceProvider serviceProvider,
        int limit = 100, int offset = 0, CancellationToken cancellationToken = default)
        => await ExecuteQuery<GetSmsDeliveryReportQuery, SmsApiResponse>(sender,
            new GetSmsDeliveryReportQuery(campaignId, limit, offset), serviceProvider, cancellationToken);

    private static async Task<IResult> Send([FromBody] SmsSendRequest request,
        ISender sender, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => await ExecuteCommand<SendSmsCommand, SmsApiResponse>(sender,
            new SendSmsCommand(
                request.To,
                request.Message,
                request.TemplateId,
                request.Variables,
                request.SenderId,
                request.Type,
                request.MessageType),
            serviceProvider, cancellationToken);
}

public sealed class SmsSendRequest
{
    public string? To { get; set; }

    public string? Message { get; set; }

    public Guid? TemplateId { get; set; }

    public Dictionary<string, string>? Variables { get; set; }

    public string? SenderId { get; set; }

    public string Type { get; set; } = "text";

    public string MessageType { get; set; } = "transactional";
}
