using System.Security.Claims;
using db1.Entities;
using db1.Entities.Enums;
using Microsoft.AspNetCore.Authentication.Cookies;
using Stayvia.Core.Helpers;

namespace stayv.Security
{
    public static class AuthClaims
    {
        public const string ProfileComplete = "profile_complete";

        public static ClaimsPrincipal CreatePrincipal(User user)
        {
            bool complete = !string.IsNullOrWhiteSpace(user.ContactNumber)
                         && !AddressHelper.IsEmpty(user.Address);

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new(ClaimTypes.Name, user.Username),
                new("full_name", user.FullName),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Role, user.Role),
                new(ProfileComplete, complete ? "true" : "false")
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

        /// <summary>Overload used in minimal API endpoints where only the principal is available.</summary>
        public static string HomeFor(ClaimsPrincipal principal)
        {
            if (principal.IsInRole(UserRoles.Admin)) return "/admin";
            if (principal.IsInRole(UserRoles.FrontDesk)) return "/frontdesk";
            return "/my";
        }

        public static string ProfileUrlFor(User user)
            => user.Role is UserRoles.Admin or UserRoles.FrontDesk ? "/staff/profile" : "/my/profile";

        public static string ProfileUrlFor(ClaimsPrincipal principal)
            => principal.IsInRole(UserRoles.Admin) || principal.IsInRole(UserRoles.FrontDesk)
                ? "/staff/profile"
                : "/my/profile";

        public static bool IsProfileComplete(ClaimsPrincipal? principal)
            => principal?.FindFirstValue(ProfileComplete) == "true";

        public static bool IsSafeLocalUrl(string? url)
            => !string.IsNullOrWhiteSpace(url)
               && url.StartsWith('/')
               && !url.StartsWith("//")
               && !url.StartsWith("/\\");
    }
}