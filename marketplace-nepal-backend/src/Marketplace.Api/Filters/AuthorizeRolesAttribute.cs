using System;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Marketplace.Api.Filters
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class AuthorizeRolesAttribute : Attribute, IAuthorizationFilter
    {
        /// <summary>
        /// Comma separated company types. E.g. "Manufacturer,Wholesaler"
        /// </summary>
        public string CompanyTypes { get; set; } = "";

        /// <summary>
        /// Comma separated roles. E.g. "admin,editor"
        /// </summary>
        public string Roles { get; set; } = "";

        /// <summary>
        /// By default, ADMIN company type with admin role has access to everything
        /// unless explicitly set to false.
        /// </summary>
        public bool AllowAdmin { get; set; } = true;

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;

            if (!user.Identity?.IsAuthenticated ?? true)
            {
                context.Result = new UnauthorizedResult();
                return;
            }

            // If user is ADMIN admin, allow them by default if AllowAdmin is true
            if (AllowAdmin && user.HasClaim(c => c.Type == ClaimTypes.Role && c.Value.Equals("admin_ADMIN", StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            var allowedCompanyTypes = CompanyTypes.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
            var allowedRoles = Roles.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();

            // If nothing is specified, just authorize if authenticated (equivalent to [Authorize])
            if (!allowedCompanyTypes.Any() && !allowedRoles.Any())
            {
                return;
            }

            bool isAuthorized = false;

            var userCompositeRoles = user.Claims
                .Where(c => c.Type == ClaimTypes.Role && c.Value.Contains("_"))
                .Select(c => c.Value)
                .ToList();

            if (!allowedCompanyTypes.Any())
            {
                // Only role is specified
                foreach (var role in allowedRoles)
                {
                    if (user.HasClaim(c => c.Type == ClaimTypes.Role && c.Value.Equals(role, StringComparison.OrdinalIgnoreCase)))
                    {
                        isAuthorized = true;
                        break;
                    }
                }
            }
            else if (!allowedRoles.Any())
            {
                // Only company type specified
                foreach (var ct in allowedCompanyTypes)
                {
                    if (userCompositeRoles.Any(r => r.EndsWith($"_{ct}", StringComparison.OrdinalIgnoreCase)))
                    {
                        isAuthorized = true;
                        break;
                    }
                }
            }
            else
            {
                // Both specified, user must match a combination
                foreach (var ct in allowedCompanyTypes)
                {
                    foreach (var role in allowedRoles)
                    {
                        var expectedClaim = $"{role}_{ct}";
                        if (user.HasClaim(c => c.Type == ClaimTypes.Role && c.Value.Equals(expectedClaim, StringComparison.OrdinalIgnoreCase)))
                        {
                            isAuthorized = true;
                            break;
                        }
                        // Legacy/fallback role where role == companyType or any company-scoped editor role (e.g. ceditor_Wholesaler, user_Wholesaler)
                        if (role.Equals("editor", StringComparison.OrdinalIgnoreCase) &&
                            userCompositeRoles.Any(r => r.EndsWith($"_{ct}", StringComparison.OrdinalIgnoreCase)))
                        {
                            isAuthorized = true;
                            break;
                        }
                    }
                    if (isAuthorized) break;
                }
            }

            if (!isAuthorized)
            {
                context.Result = new ForbidResult();
            }
        }
    }
}
