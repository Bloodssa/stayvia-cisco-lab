using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
using stayv.Models;
using stayv.Repositories;

namespace stayv.Services
{
    public class AuthService
    {
        private readonly UserRepository _users;

        public AuthService(UserRepository users) => _users = users;

        public async Task<(User? User, string? Error)> RegisterAsync(RegisterInput input)
        {
            var email = input.Email!.Trim().ToLowerInvariant();
            var username = input.Username!.Trim();

            if (await _users.EmailExistsAsync(email))
                return (null, "That email is already registered.");
            if (await _users.UsernameExistsAsync(username))
                return (null, "That username is already taken.");

            var user = new User
            {
                FullName = input.FullName!.Trim(),
                Username = username,
                Email = email,
                Password = BCrypt.Net.BCrypt.HashPassword(input.Password!),
                Role = "Guest",
                ContactNumber = input.ContactNumber!.Trim(),
                Address = input.Address!.Trim(),
            };

            try
            {
                user.UserId = await _users.CreateAsync(user);
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)
            {
                // Two people registered the same email/username at the same moment.
                return (null, "That email or username was just taken. Try another.");
            }

            return (user, null);
        }

        public async Task<User?> LoginAsync(string login, string password)
        {
            var user = await _users.FindByLoginAsync(login.Trim());
            if (user is null || !BCrypt.Net.BCrypt.Verify(password, user.Password))
                return null;
            return user;
        }

        public async Task<User> FindOrCreateGoogleUserAsync(string googleId, string email, string fullName)
        {
            email = email.Trim().ToLowerInvariant();

            var user = await _users.FindByGoogleIdAsync(googleId);
            if (user is not null) return user;

            // Same email already registered with a password: link the Google account to it.
            user = await _users.FindByEmailAsync(email);
            if (user is not null)
            {
                await _users.LinkGoogleAsync(user.UserId, googleId);
                user.GoogleId = googleId;
                return user;
            }

            var baseName = new string(email.Split('@')[0]
                .Where(c => char.IsLetterOrDigit(c) || c is '_' or '.').ToArray());
            if (baseName.Length < 3) baseName = "guest";
            if (baseName.Length > 40) baseName = baseName[..40];

            var username = baseName;
            while (await _users.UsernameExistsAsync(username))
                username = baseName + Random.Shared.Next(1000, 9999);

            user = new User
            {
                FullName = string.IsNullOrWhiteSpace(fullName) ? username : fullName.Trim(),
                Username = username,
                Email = email,
                GoogleId = googleId,
                // The column is NOT NULL, so Google accounts get an unusable random password.
                Password = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")),
                Role = "Guest",
                ContactNumber = "",
                Address = "",
            };
            user.UserId = await _users.CreateAsync(user);
            return user;
        }

        public static ClaimsPrincipal CreatePrincipal(User user)
        {
            var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
        };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return new ClaimsPrincipal(identity);
        }
    
    }
}
