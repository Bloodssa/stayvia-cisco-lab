using db1.Entities;
using Stayvia.Core.Security;

namespace Stayvia.IntegrationTests.Fixtures;

internal sealed class IntegrationCurrentUser : ICurrentUser
{
    public User? User { get; set; }

    public static IntegrationCurrentUser As(string role, long userId = 1, string username = "staff")
        => new()
        {
            User = new User
            {
                UserId = userId,
                FirstName = "Integration",
                LastName = "User",
                Username = username,
                Email = $"{username}@example.test",
                Role = role
            }
        };
}

internal sealed class FixedIntegrationTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

