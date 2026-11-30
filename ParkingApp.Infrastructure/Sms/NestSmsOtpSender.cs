using Microsoft.Extensions.Logging;
using ParkingApp.Application.Auth.Interfaces;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Infrastructure.Sms;

public sealed class NestSmsOtpSender(
    INestSmsClient client,
    NestSmsSettings settings,
    ILogger<NestSmsOtpSender> logger) : IOtpSender
{
    public async Task SendAsync(string phoneNumber, string code, CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, object?>
        {
            ["to"] = PhoneNumbers.Normalize(phoneNumber),
            ["template_id"] = settings.TemplateId.ToString(),
            ["message_type"] = "otp",
            ["type"] = "text",
            ["variables"] = new Dictionary<string, string>
            {
                ["otp"] = code,
                ["app_name"] = settings.AppName
            }
        };

        if (!string.IsNullOrWhiteSpace(settings.SenderId))
            payload["sender_id"] = settings.SenderId;

        var response = await client.PostAsync("v2/sms/send", payload, useConsoleKey: false, cancellationToken);
        if (response.IsSuccess)
            return;

        logger.LogWarning(
            "NestSMS OTP send failed for {PhoneNumber}: {StatusCode} {Error} {Code}",
            phoneNumber, response.StatusCode, response.Error, response.Code);

        throw new InvalidOperationException(
            $"NestSMS OTP send failed ({(response.Code is null ? response.StatusCode.ToString() : response.Code)}): " +
            $"{response.Error ?? "Unknown error."}");
    }
}
