using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web;
using System.Web.Http;
using DotNetNuke.Common;
using DotNetNuke.Common.Utilities;
using DotNetNuke.Entities.Users;
using DotNetNuke.Instrumentation;
using DotNetNuke.Security;
using DotNetNuke.Web.Api;
using FortyFingers.Impersonator.Components;

namespace FortyFingers.Impersonator.Services
{
    [DnnAuthorize(StaticRoles = "Administrators")]
    public class ImpersonatorController : DnnApiController
    {
        private readonly ILog _log = LoggerSource.Instance.GetLogger(typeof(ImpersonatorController));

        [HttpGet]
        [ValidateAntiForgeryToken]
        public HttpResponseMessage GetState()
        {
            var cookie = RequireOriginal(out var error);
            if (cookie == null)
                return error;

            var current = CurrentSummary();
            return Request.CreateResponse(HttpStatusCode.OK, new ImpersonationState
            {
                CurrentUser = current,
                OriginalUser = OriginalSummary(cookie),
                IsImpersonating = current.UserId != cookie.UserId
            });
        }

        [HttpGet]
        [ValidateAntiForgeryToken]
        public HttpResponseMessage Search(string q)
        {
            var cookie = RequireOriginal(out var error);
            if (cookie == null)
                return error;

            q = (q ?? string.Empty).Trim();
            if (q.Length == 0)
                return Request.CreateResponse(HttpStatusCode.OK, new List<UserSummary>());

            var matches = new Dictionary<int, UserInfo>();
            var portalId = PortalSettings.PortalId;

            if (int.TryParse(q, out var userId) && userId > 0)
                AddUser(matches, FindUser(portalId, userId));

            AddUser(matches, UserController.GetUserByName(portalId, q));

            try
            {
                foreach (var user in UserController.Instance.GetUsersBasicSearch(portalId, 0, 20, "Username", true, "Username", q))
                    AddUser(matches, user);
                foreach (var user in UserController.Instance.GetUsersBasicSearch(portalId, 0, 20, "DisplayName", true, "DisplayName", q))
                    AddUser(matches, user);
            }
            catch (Exception ex)
            {
                _log.Error(ex.Message, ex);
            }

            var adminRole = PortalSettings.AdministratorRoleName;
            var results = matches.Values
                .Where(user => !user.IsDeleted && !user.IsSuperUser)
                .Where(user => ImpersonationRules.Rejection(cookie, user, adminRole) == null)
                .OrderBy(user => user.Username)
                .Take(20)
                .Select(ToSummary)
                .ToList();

            return Request.CreateResponse(HttpStatusCode.OK, results);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public HttpResponseMessage Switch(SwitchRequest request)
        {
            var cookie = RequireOriginal(out var error);
            if (cookie == null)
                return error;

            request = request ?? new SwitchRequest();
            if (request.Anonymous)
            {
                SignOutCurrent();
                return Success();
            }

            var user = ResolveTarget(request);
            if (user == null)
                return Message(HttpStatusCode.NotFound, "User not found.");

            var rejection = ImpersonationRules.Rejection(cookie, user, PortalSettings.AdministratorRoleName);
            if (rejection != null)
                return Message(HttpStatusCode.Forbidden, rejection);

            LoginAs(user);
            return Success();
        }

        [HttpPost]
        [AllowAnonymous]
        public HttpResponseMessage SwitchBack()
        {
            var portalId = PortalSettings.PortalId;
            var cookie = InitialViewCookie.TryRead(portalId);
            if (cookie == null || cookie.UserId <= 0)
                return Message(HttpStatusCode.BadRequest, "There is nobody to switch back to.");

            var user = FindUser(portalId, cookie.UserId);
            if (user == null || user.IsDeleted)
                return Message(HttpStatusCode.Conflict, "The original user can no longer be restored.");

            LoginAs(user);

            if (WantsJson())
                return Success();

            var response = Request.CreateResponse(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri(SafeReturnUrl());
            return response;
        }

        private InitialViewCookie RequireOriginal(out HttpResponseMessage error)
        {
            error = null;
            var portalId = PortalSettings.PortalId;
            var adminRole = PortalSettings.AdministratorRoleName;
            InitialViewCookie cookie;

            try
            {
                cookie = InitialViewCookie.TryRead(portalId);
            }
            catch (Exception ex)
            {
                _log.Error(ex.Message, ex);
                cookie = null;
            }

            if (cookie != null && !ImpersonationRules.OriginalMayImpersonate(cookie, adminRole))
            {
                cookie.Delete();
                cookie = null;
            }

            if (cookie != null)
                return cookie;

            var current = UserController.Instance.GetCurrentUserInfo();
            if (!ImpersonationRules.IsHostOrPortalAdmin(current, adminRole))
            {
                error = Message(HttpStatusCode.Forbidden, "You are not allowed to impersonate users.");
                return null;
            }

            return InitialViewCookie.GetOrCreate(portalId);
        }

        private UserInfo ResolveTarget(SwitchRequest request)
        {
            var portalId = PortalSettings.PortalId;
            if (request.UserId.HasValue && request.UserId.Value > 0)
                return FindUser(portalId, request.UserId.Value);

            var name = (request.UserName ?? string.Empty).Trim();
            if (name.Length == 0)
                return null;

            var byName = UserController.GetUserByName(portalId, name);
            if (byName != null)
                return byName;

            if (int.TryParse(name, out var userId) && userId > 0)
                return FindUser(portalId, userId);

            return null;
        }

        private static UserInfo FindUser(int portalId, int userId)
        {
            var user = UserController.GetUserById(portalId, userId);
            if (user == null)
                user = UserController.GetUserById(Null.NullInteger, userId);
            return user;
        }

        private void LoginAs(UserInfo user)
        {
            // SignIn builds the auth cookie from user.PortalID. A superuser loaded
            // with portal id -1 gets a cookie for the wrong portal.
            if (user.IsSuperUser)
                user.PortalID = PortalSettings.PortalId;

            SignOutCurrent();
            DataCache.ClearUserCache(PortalSettings.PortalId, user.Username);
            UserController.UserLogin(PortalSettings.PortalId, user, PortalSettings.PortalName, ClientIp(), false);
        }

        private void SignOutCurrent()
        {
            var name = UserController.Instance.GetCurrentUserInfo()?.Username;
            if (!string.IsNullOrEmpty(name))
                DataCache.ClearUserCache(PortalSettings.PortalId, name);

            new PortalSecurity().SignOut();
        }

        private UserSummary CurrentSummary()
        {
            var current = UserController.Instance.GetCurrentUserInfo();
            if (current == null || current.UserID <= 0)
            {
                return new UserSummary
                {
                    UserId = Null.NullInteger,
                    Username = string.Empty,
                    DisplayName = "Anonymous"
                };
            }

            return ToSummary(current);
        }

        private static UserSummary OriginalSummary(InitialViewCookie cookie)
        {
            return new UserSummary
            {
                UserId = cookie.UserId,
                Username = cookie.Username,
                DisplayName = string.IsNullOrEmpty(cookie.DisplayName) ? cookie.Username : cookie.DisplayName
            };
        }

        private static UserSummary ToSummary(UserInfo user)
        {
            return new UserSummary
            {
                UserId = user.UserID,
                Username = user.Username,
                DisplayName = string.IsNullOrEmpty(user.DisplayName) ? user.Username : user.DisplayName
            };
        }

        private static void AddUser(IDictionary<int, UserInfo> matches, UserInfo user)
        {
            if (user != null && user.UserID > 0)
                matches[user.UserID] = user;
        }

        private HttpResponseMessage Success()
        {
            return Request.CreateResponse(HttpStatusCode.OK, new ApiMessage { Ok = true });
        }

        private HttpResponseMessage Message(HttpStatusCode status, string message)
        {
            return Request.CreateResponse(status, new ApiMessage { Message = message });
        }

        private bool WantsJson()
        {
            if (Request.Headers.Contains("RequestVerificationToken"))
                return true;

            return Request.Content?.Headers?.ContentType?.MediaType != null
                && Request.Content.Headers.ContentType.MediaType.IndexOf("json", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ClientIp()
        {
            return HttpContext.Current?.Request?.UserHostAddress ?? "127.0.0.1";
        }

        private string SafeReturnUrl()
        {
            var request = HttpContext.Current?.Request;
            var referrer = request?.UrlReferrer;
            if (request?.Url != null && referrer != null
                && string.Equals(referrer.Host, request.Url.Host, StringComparison.OrdinalIgnoreCase))
            {
                return referrer.ToString();
            }

            if (PortalSettings.ActiveTab != null && PortalSettings.ActiveTab.TabID > 0)
                return Globals.NavigateURL(PortalSettings.ActiveTab.TabID);

            return Globals.NavigateURL();
        }
    }
}
