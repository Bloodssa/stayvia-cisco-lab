using System.Security.Claims;
using db1.Entities;
using db1.Entities.Enums;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace stayv.Security
{
    public static class AuthClaims
    {
        public static ClaimsPrincipal CreatePrincipal(User user)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new(ClaimTypes.Name, user.Username),
                new("full_name", user.FullName),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Role, user.Role)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return new ClaimsPrincipal(identity);
        }

        public static string HomeFor(User user) => user.Role switch
        {
            UserRoles.Admin => "/admin",
            UserRoles.FrontDesk => "/frontdesk",
            _ => "/my"
        };

        public static bool IsSafeLocalUrl(string? url)
            => !string.IsNullOrWhiteSpace(url)
               && url.StartsWith('/')
               && !url.StartsWith("//")
               && !url.StartsWith("/\\");
    }
}