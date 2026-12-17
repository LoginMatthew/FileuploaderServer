using FileUploaderServer.Configuration;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Xunit;

namespace FileUploaderServer.Tests;

public sealed class TokenServiceTests
{
    private readonly TestClock clock = new(new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero));
    private readonly UserModel user = new() { Id = 42, UserName = "member", Roles = "User" };

    [Fact]
    public void RefreshRotatesTheTokenWithoutExtendingTheSession()
    {
        var service = CreateService();
        var login = service.StartSession(user);
        clock.Now = clock.Now.AddMinutes(2);

        var refresh = service.RefreshSession(user);

        Assert.Equal(login.ExpiresAt, refresh.ExpiresAt);
        Assert.False(service.IsActive(user, login.RefreshToken));
        Assert.True(service.IsActive(user, refresh.RefreshToken));
    }

    [Fact]
    public void ExpiredRefreshTokenCannotRestoreSession()
    {
        var service = CreateService();
        var login = service.StartSession(user);
        clock.Now = login.ExpiresAt;

        Assert.False(service.IsActive(user, login.RefreshToken));
    }

    private TokenService CreateService() =>
        new(new JwtSettings { SigningKey = "fileuploader-unit-test-signing-key-only" }, clock);

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
