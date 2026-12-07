using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Features.Shared;
using ParkingApp.Domain;
using ParkingApp.Infrastructure.Auth;

namespace ParkingApp.Tests;

/// <summary>
/// Single-device sign-in for riders: each login starts a new session, access
/// tokens carry it, and only the current session's tokens are accepted.
/// </summary>
public class SingleDeviceLoginTests
{
    [Fact]
    public void Each_login_starts_a_different_session()
    {
        var user = new User { PhoneNumber = "9800000000" };

        var first = user.StartNewSession();
        var second = user.StartNewSession();

        Assert.NotEqual(first, second);
        Assert.Equal(second, user.CurrentSessionId);
    }

    [Fact]
    public void Only_the_current_sessions_token_is_accepted()
    {
        var current = Guid.NewGuid();

        Assert.True(AuthDbHelper.IsCurrentSession(current.ToString(), current));
        Assert.False(AuthDbHelper.IsCurrentSession(Guid.NewGuid().ToString(), current)); // the old device
        Assert.False(AuthDbHelper.IsCurrentSession(null, current)); // a token from before the rider's latest login
        Assert.False(AuthDbHelper.IsCurrentSession("garbage", current));
    }

    [Fact]
    public void A_rider_who_has_not_signed_in_since_this_shipped_keeps_working()
        => Assert.True(AuthDbHelper.IsCurrentSession(null, null));

    [Fact]
    public void The_access_token_carries_the_session_id()
    {
        var user = new User { PhoneNumber = "9800000000" };
        var session = user.StartNewSession();
        var tokens = new TokenService(Options.Create(new JwtSettings
        {
            Secret = "test-secret-test-secret-test-secret-test-secret",
            Issuer = "test",
            Audience = "test",
            AccessTokenExpirationMinutes = 30
        }));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokens.GenerateAccessToken(user));

        Assert.Equal(session.ToString(), jwt.Claims.Single(c => c.Type == RiderSession.ClaimType).Value);
    }
}
