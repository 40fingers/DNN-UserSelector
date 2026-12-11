using System;
using System.Linq;
using DotNetNuke.Entities.Users;

namespace FortyFingers.Impersonator.Components
{
    public static class ImpersonationRules
    {
        public static bool IsHostOrPortalAdmin(UserInfo user, string administratorRoleName)
        {
            if (user == null || user.UserID <= 0)
                return false;

            if (user.IsSuperUser)
                return true;

            return !string.IsNullOrEmpty(administratorRoleName) && user.IsInRole(administratorRoleName);
        }

        public static bool OriginalMayImpersonate(InitialViewCookie cookie, string administratorRoleName)
        {
            if (cookie == null || cookie.UserId <= 0)
                return false;

            if (cookie.IsSuperUser)
                return true;

            return HasRole(cookie, administratorRoleName);
        }

        public static string Rejection(InitialViewCookie cookie, UserInfo target, string administratorRoleName)
        {
            if (target == null)
                return "User not found.";

            if (target.IsDeleted)
                return "Can't switch to a user marked as deleted.";

            if (target.IsSuperUser && target.UserID != cookie.UserId)
                return "You are not allowed to switch to that user.";

            var targetIsAdmin = !string.IsNullOrEmpty(administratorRoleName) && target.IsInRole(administratorRoleName);
            if (targetIsAdmin && !cookie.IsSuperUser && !HasRole(cookie, administratorRoleName))
                return "You are not allowed to switch to that user.";

            return null;
        }

        private static bool HasRole(InitialViewCookie cookie, string roleName)
        {
            if (string.IsNullOrEmpty(roleName) || cookie.UserRoles == null)
                return false;

            return cookie.UserRoles.Any(role => string.Equals(role, roleName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
