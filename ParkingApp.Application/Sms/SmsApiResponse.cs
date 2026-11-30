using System.Text.Json;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.Sms;

public sealed record SmsApiResponse(
    int StatusCode,
    string KeyRole,
    JsonElement Body,
    string? Error,
    string? Code,
    bool IsSuccess);

public static class SmsApiResponseMapper
{
    public static SmsApiResponse From(NestSmsResponse response)
        => new(
            response.StatusCode,
            response.KeyRole,
            response.Body,
            response.Error,
            response.Code,
            response.IsSuccess);
}
