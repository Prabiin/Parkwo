using FluentValidation;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Application.Sms.Queries;

public sealed record SmsConfigResponse(
    bool ProductionDeliveryEnabled,
    bool LiveKeyConfigured,
    bool ConsoleKeyConfigured,
    bool OtpTemplateConfigured,
    string BaseUrl,
    string AppName);

public sealed record GetSmsConfigQuery : IRequestResult<GetSmsConfigQuery, SmsConfigResponse>;

public sealed class GetSmsConfigQueryHandler(NestSmsSettings settings)
    : IRequestResultHandler<GetSmsConfigQuery, SmsConfigResponse>
{
    public Task<Result<SmsConfigResponse>> Handle(
        GetSmsConfigQuery request,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Result<SmsConfigResponse>.Success(new SmsConfigResponse(
            settings.ProductionDeliveryEnabled,
            settings.IsLiveConfigured,
            settings.IsConsoleConfigured,
            settings.TemplateId != Guid.Empty,
            settings.BaseUrl,
            settings.AppName)));
}

public sealed record GetSmsBalanceQuery : IRequestResult<GetSmsBalanceQuery, SmsApiResponse>;

public sealed class GetSmsBalanceQueryHandler(INestSmsClient client, NestSmsSettings settings)
    : IRequestResultHandler<GetSmsBalanceQuery, SmsApiResponse>
{
    public async Task<Result<SmsApiResponse>> Handle(
        GetSmsBalanceQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!settings.IsConsoleConfigured)
            return Result<SmsApiResponse>.Failure("NestSMS console key is not configured.", 503);

        var response = await client.GetAsync("v2/sms/balance", useConsoleKey: true, cancellationToken: cancellationToken);
        return Result<SmsApiResponse>.Success(SmsApiResponseMapper.From(response));
    }
}

public sealed record GetSmsStatusQuery(Guid Id) : IRequestResult<GetSmsStatusQuery, SmsApiResponse>;

public sealed class GetSmsStatusQueryValidator : AbstractValidator<GetSmsStatusQuery>
{
    public GetSmsStatusQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetSmsStatusQueryHandler(INestSmsClient client, NestSmsSettings settings)
    : IRequestResultHandler<GetSmsStatusQuery, SmsApiResponse>
{
    public async Task<Result<SmsApiResponse>> Handle(
        GetSmsStatusQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!settings.IsConsoleConfigured)
            return Result<SmsApiResponse>.Failure("NestSMS console key is not configured.", 503);

        var response = await client.GetAsync(
            $"v2/sms/status/{request.Id:D}", useConsoleKey: true, cancellationToken: cancellationToken);
        return Result<SmsApiResponse>.Success(SmsApiResponseMapper.From(response));
    }
}

public sealed record GetSmsDeliveryReportQuery(Guid CampaignId, int Limit = 100, int Offset = 0)
    : IRequestResult<GetSmsDeliveryReportQuery, SmsApiResponse>;

public sealed class GetSmsDeliveryReportQueryValidator : AbstractValidator<GetSmsDeliveryReportQuery>
{
    public GetSmsDeliveryReportQueryValidator()
    {
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.Limit).InclusiveBetween(1, 1000);
        RuleFor(x => x.Offset).GreaterThanOrEqualTo(0);
    }
}

public sealed class GetSmsDeliveryReportQueryHandler(INestSmsClient client, NestSmsSettings settings)
    : IRequestResultHandler<GetSmsDeliveryReportQuery, SmsApiResponse>
{
    public async Task<Result<SmsApiResponse>> Handle(
        GetSmsDeliveryReportQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!settings.IsConsoleConfigured)
            return Result<SmsApiResponse>.Failure("NestSMS console key is not configured.", 503);

        var query = new Dictionary<string, string?>
        {
            ["limit"] = request.Limit.ToString(),
            ["offset"] = request.Offset.ToString()
        };

        var response = await client.GetAsync(
            $"v1/sms/dlr/{request.CampaignId:D}",
            useConsoleKey: true,
            query: query,
            cancellationToken: cancellationToken);

        return Result<SmsApiResponse>.Success(SmsApiResponseMapper.From(response));
    }
}
