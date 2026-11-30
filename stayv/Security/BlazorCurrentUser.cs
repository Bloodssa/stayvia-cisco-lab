using System.Security.Claims;
using db1.Entities;
using Microsoft.AspNetCore.Components.Authorization;
using Stayvia.Core.Helpers;
using Stayvia.Core.Security;

namespace stayv.Security
{
    public class BlazorCurrentUser : ICurrentUser
    {
        private readonly AuthenticationStateProvider _authProvider;
        private readonly IHttpContextAccessor _accessor;

        public BlazorCurrentUser(AuthenticationStateProvider authProvider, IHttpContextAccessor accessor)
        {
            _authProvider = authProvider;
            _accessor = accessor;
        }

        public User? User
        {
            get
            {
                var principal = GetPrincipal();
                if (principal?.Identity?.IsAuthenticated != true) return null;
                if (!long.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out long id)) return null;

                var (firstName, lastName) = AddressHelper.SplitFullName(principal.FindFirstValue("full_name"));

                return new User
                {
                    UserId = id,
                    FirstName = firstName,
                    LastName = lastName,
                    Username = principal.FindFirstValue(ClaimTypes.Name) ?? "",
                    Email = principal.FindFirstValue(ClaimTypes.Email) ?? "",
                    Role = principal.FindFirstValue(ClaimTypes.Role) ?? ""
                };
            }
        }

        private ClaimsPrincipal? GetPrincipal()
        {
            // HTTP request (SSR pages, POST handlers, minimal API endpoints)
            if (_accessor.HttpContext is { User: var httpUser })
                return httpUser;

            // Interactive SignalR circuit: state is resolved by the circuit
            try
            {
                var state = _authProvider.GetAuthenticationStateAsync();
                if (state.IsCompletedSuccessfully)
                    return state.Result.User;
            }
            catch (InvalidOperationException)
            {
                // Outside Razor component scope
            }

            return null;
        }
    }
}