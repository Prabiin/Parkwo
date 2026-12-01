using FluentValidation;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Application.Sms.Commands;

/// <summary>
/// BackOffice test SMS: who to send to and what to say. Everything else in
/// the NestSMS v1 send request is optional there and decided here, not by the
/// caller: the category is always transactional, the sender ID comes from
/// configuration (NestSMS uses the account default when it is absent), and
/// encoding is not sent at all — NestSMS detects it from the text.
/// </summary>
public sealed record SendSmsCommand(string? To, string? Message)
    : IRequestResult<SendSmsCommand, SmsApiResponse>;

public sealed class SendSmsCommandValidator : AbstractValidator<SendSmsCommand>
{
    // NestSMS v1 limits: 720 characters of plain text, 402 once the text
    // needs Unicode (e.g. Nepali). Checked here so the admin gets a clear
    // message instead of a provider error.
    public const int MaxPlainTextLength = 720;
    public const int MaxUnicodeLength = 402;

    public SendSmsCommandValidator()
    {
        RuleFor(x => x.To).Must(HaveValidRecipients)
            .WithMessage("To must contain at least one valid Nepali mobile number.");
        RuleFor(x => x.Message)
            .Must(m => !string.IsNullOrWhiteSpace(m)).WithMessage("Message is required.");
        RuleFor(x => x.Message)
            .Must(m => m!.Trim().Length <= MaxLengthFor(m))
            .When(x => !string.IsNullOrWhiteSpace(x.Message))
            .WithMessage(x =>
                $"Message is too long: {x.Message!.Trim().Length} of {MaxLengthFor(x.Message)} characters" +
                (NeedsUnicode(x.Message) ? " (Nepali or other non-English text)." : "."));
    }

    internal static List<string> Recipients(string? to)
        => (to ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(PhoneNumbers.Normalize)
            .Where(PhoneNumbers.IsValidMobile)
            .Distinct()
            .ToList();

    /// <summary>
    /// True when the text needs Unicode. Plain ASCII is safe as GSM text; any
    /// other character (Devanagari, emoji, ...) is treated as Unicode. An
    /// accented Latin letter GSM could carry is counted as Unicode too, which
    /// only makes the limit stricter, never lets a too-long message through.
    /// </summary>
    public static bool NeedsUnicode(string? message)
        => (message ?? string.Empty).Any(c => c > '\u007F');

    public static int MaxLengthFor(string? message)
        => NeedsUnicode(message) ? MaxUnicodeLength : MaxPlainTextLength;

    private static bool HaveValidRecipients(string? to) => Recipients(to).Count > 0;
}

public sealed class SendSmsCommandHandler(
    INestSmsClient client,
    NestSmsSettings settings,
    IBackOfficeAuditWriter auditWriter,
    IApplicationDbContext context)
    : IRequestResultHandler<SendSmsCommand, SmsApiResponse>
{
    // A BackOffice test message is never an OTP (NestSMS rejects OTP-like raw
    // text; real OTPs go through the verified template in the login flow) and
    // never marketing.
    private const string MessageType = "transactional";

    public async Task<Result<SmsApiResponse>> Handle(
        SendSmsCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!settings.IsKeyConfigured)
        {
            return Result<SmsApiResponse>.Failure(
                "NestSMS API key is not configured. Set Sms:NestSms:ApiKey (env var NESTSMS_API_KEY) to enable BackOffice tests.",
                503);
        }

        var recipients = SendSmsCommandValidator.Recipients(request.To);
        var message = request.Message!.Trim();

        var payload = new Dictionary<string, object?>
        {
            ["to"] = recipients.Count == 1 ? recipients[0] : recipients,
            ["message"] = message,
            ["message_type"] = MessageType
        };

        if (!string.IsNullOrWhiteSpace(settings.SenderId))
            payload["sender_id"] = settings.SenderId.Trim();

        var response = await client.PostAsync("v1/sms/send", payload, cancellationToken);

        await auditWriter.RecordAsync(
            "Send",
            "SmsOtp",
            null,
            $"Test SMS via NestSMS: {recipients.Count} recipient(s), {message.Length} chars, HTTP {response.StatusCode}, success={response.IsSuccess}.",
            cancellationToken);

        // The audit writer only queues the entry; this handler has no other
        // change to save, so persist it here or the send goes unrecorded.
        await context.SaveChangesAsync(cancellationToken);

        return Result<SmsApiResponse>.Success(SmsApiResponseMapper.From(response));
    }
}
