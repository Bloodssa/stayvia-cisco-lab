using System.Security.Claims;
using db1.Entities;
using Microsoft.AspNetCore.Components.Authorization;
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

                return new User
                {
                    UserId = id,
                    FullName = principal.FindFirstValue(ClaimTypes.Name) ?? "",
                    Username = principal.FindFirstValue("username") ?? "",
                    Email = principal.FindFirstValue(ClaimTypes.Email) ?? "",
                    Role = principal.FindFirstValue(ClaimTypes.Role) ?? ""
                };
            }
        }

        private ClaimsPrincipal? GetPrincipal()
        {
            // Interactive circuit: the state is already resolved, so this is a completed task
            var state = _authProvider.GetAuthenticationStateAsync();
            if (state.IsCompletedSuccessfully)
                return state.Result.User;

            // First request / static rendering
            return _accessor.HttpContext?.User;
        }
    }
}