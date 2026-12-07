using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Features.Shared;

namespace ParkingApp.Infrastructure.Auth;

/// <summary>
/// Single-device sign-in for riders, enforced on every request: a rider access
/// token carries the session it was issued for, and once the rider signs in on
/// another device that session is no longer current, so the old device's token
/// is refused with 401 and <see cref="ErrorCode"/> — even before it expires.
/// Staff and BackOffice tokens (which carry a role claim) are not affected.
/// </summary>
public static class RiderSession
{
    /// <summary>Claim holding the rider's session id.</summary>
    public const string ClaimType = "session_id";

    /// <summary>Error code the app keys on to show "signed in on another device".</summary>
    public const string ErrorCode = "session_replaced";

    private const string FailureKey = "RiderSessionReplaced";

    /// <summary>JwtBearer hook: refuse a rider token whose session was replaced.</summary>
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;

        // Staff and BackOffice tokens carry a role; riders' do not.
        if (principal is null || principal.HasClaim(c => c.Type == ClaimTypes.Role))
            return;

        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return;

        var db = context.HttpContext.RequestServices.GetRequiredService<IApplicationDbContext>();
        var user = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.CurrentSessionId })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

        if (user is null)
            return;

        if (!AuthDbHelper.IsCurrentSession(principal.FindFirstValue(ClaimType), user.CurrentSessionId))
        {
            context.HttpContext.Items[FailureKey] = true;
            context.Fail(AuthDbHelper.SignedInElsewhereMessage);
        }
    }

    /// <summary>JwtBearer hook: tell the signed-out device why, in the API's error shape.</summary>
    public static async Task ChallengeAsync(JwtBearerChallengeContext context)
    {
        if (context.HttpContext.Items[FailureKey] is not true)
            return;

        context.HandleResponse();
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            errors = new[] { AuthDbHelper.SignedInElsewhereMessage },
            code = ErrorCode
        }));
    }
}
