using db1.Entities;
using Stayvia.Core.Security;

namespace Stayvia.UnitTests;

internal sealed class FakeCurrentUser : ICurrentUser
{
    public User? User { get; set; }

    public static FakeCurrentUser As(string role, long userId = 1, string username = "testuser")
        => new()
        {
            User = new User
            {
                UserId = userId,
                FirstName = "Test",
                LastName = "User",
                Username = username,
                Email = $"{username}@example.test",
                Role = role
            }
        };

    public static FakeCurrentUser Anonymous() => new() { User = null };
}

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

