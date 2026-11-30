using FluentValidation;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Application.Sms.Commands;

public sealed record SendSmsCommand(
    string? To,
    string? Message,
    Guid? TemplateId,
    Dictionary<string, string>? Variables,
    string? SenderId,
    string Type,
    string MessageType)
    : IRequestResult<SendSmsCommand, SmsApiResponse>;

public sealed class SendSmsCommandValidator : AbstractValidator<SendSmsCommand>
{
    private static readonly string[] AllowedTypes = ["text", "unicode", "flash"];
    private static readonly string[] AllowedMessageTypes = ["transactional", "promotional", "otp"];

    public SendSmsCommandValidator()
    {
        RuleFor(x => x.To).Must(HaveValidRecipients)
            .WithMessage("To must contain at least one valid Nepali mobile number.");
        RuleFor(x => x.Message).Must((command, _) => HaveMessageOrTemplate(command))
            .WithMessage("Provide a message or a template_id.");
        RuleFor(x => x.Message).Must((command, _) => NotMixMessageAndTemplate(command))
            .WithMessage("Do not send raw message content when template_id is provided.");
        RuleFor(x => x.TemplateId).Must((command, _) => HaveTemplateForOtp(command))
            .WithMessage("OTP messages require a verified template_id.");
        RuleFor(x => x.Type).Must(t => AllowedTypes.Contains((t ?? string.Empty).ToLowerInvariant()))
            .WithMessage("Type must be text, unicode or flash.");
        RuleFor(x => x.MessageType).Must(t => AllowedMessageTypes.Contains((t ?? string.Empty).ToLowerInvariant()))
            .WithMessage("MessageType must be transactional, promotional or otp.");
        RuleFor(x => x.Variables).Must(HaveNonEmptyVariables)
            .WithMessage("Template variables must have non-empty values.");
    }

    internal static List<string> Recipients(string? to)
        => (to ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(PhoneNumbers.Normalize)
            .Where(PhoneNumbers.IsValidMobile)
            .Distinct()
            .ToList();

    private static bool HaveValidRecipients(string? to) => Recipients(to).Count > 0;

    private static bool HaveMessageOrTemplate(SendSmsCommand command)
        => !string.IsNullOrWhiteSpace(command.Message) || command.TemplateId is { } id && id != Guid.Empty;

    private static bool NotMixMessageAndTemplate(SendSmsCommand command)
        => command.TemplateId is null || string.IsNullOrWhiteSpace(command.Message);

    private static bool HaveTemplateForOtp(SendSmsCommand command)
        => !string.Equals(command.MessageType, "otp", StringComparison.OrdinalIgnoreCase)
           || command.TemplateId is { } id && id != Guid.Empty;

    private static bool HaveNonEmptyVariables(Dictionary<string, string>? variables)
        => variables is null || variables.All(v => !string.IsNullOrWhiteSpace(v.Value));
}

public sealed class SendSmsCommandHandler(
    INestSmsClient client,
    NestSmsSettings settings,
    IBackOfficeAuditWriter auditWriter)
    : IRequestResultHandler<SendSmsCommand, SmsApiResponse>
{
    public async Task<Result<SmsApiResponse>> Handle(
        SendSmsCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!settings.IsConsoleConfigured)
        {
            return Result<SmsApiResponse>.Failure(
                "NestSMS console key is not configured. Set Sms:NestSms:ConsoleApiKey (env var Sms__NestSms__ConsoleApiKey) to enable BackOffice tests.",
                503);
        }

        var recipients = SendSmsCommandValidator.Recipients(request.To);
        var type = (request.Type ?? "text").ToLowerInvariant();
        var messageType = (request.MessageType ?? "transactional").ToLowerInvariant();

        var payload = new Dictionary<string, object?>
        {
            ["to"] = recipients.Count == 1 ? recipients[0] : recipients,
            ["type"] = type,
            ["message_type"] = messageType
        };

        if (request.TemplateId is { } templateId && templateId != Guid.Empty)
            payload["template_id"] = templateId.ToString();
        else
            payload["message"] = request.Message!.Trim();

        if (request.Variables is { Count: > 0 })
            payload["variables"] = request.Variables;

        if (!string.IsNullOrWhiteSpace(request.SenderId))
            payload["sender_id"] = request.SenderId.Trim();

        var response = await client.PostAsync("v2/sms/send", payload, useConsoleKey: true, cancellationToken);

        await auditWriter.RecordAsync(
            "Send",
            "SmsOtp",
            null,
            $"Test SMS via NestSMS: {recipients.Count} recipient(s), {messageType}, template {(request.TemplateId?.ToString() ?? "none")}, HTTP {response.StatusCode}, success={response.IsSuccess}.",
            cancellationToken);

        return Result<SmsApiResponse>.Success(SmsApiResponseMapper.From(response));
    }
}
