using System;
using System.Web;
using System.Web.UI;
using DotNetNuke.Common.Utilities;
using DotNetNuke.Entities.Portals;
using DotNetNuke.Entities.Users;

namespace FortyFingers.Impersonator.Components
{
    public class ImpersonatorBannerModule : IHttpModule
    {
        public void Init(HttpApplication context)
        {
            context.PreRequestHandlerExecute += OnPreRequestHandlerExecute;
        }

        public void Dispose()
        {
        }

        private static void OnPreRequestHandlerExecute(object sender, EventArgs e)
        {
            var application = (HttpApplication)sender;

            try
            {
                if (IsDnnLogoutRequest(application.Request))
                    InitialViewCookie.ClearIfOriginalUserIsLoggingOut();
            }
            catch
            {
                // A broken cookie must not take logout down.
            }

            var page = application.Context.Handler as Page;
            if (page == null)
                return;

            var path = application.Request.Url?.AbsolutePath ?? string.Empty;
            if (path.IndexOf("Dnn.PersonaBar", StringComparison.OrdinalIgnoreCase) >= 0)
                return;

            page.PreRender += OnPagePreRender;
        }

        // DNN has no logout user event. Catch the real logoff endpoints while the
        // current user is still known. Impersonation SignOut does not use these.
        private static bool IsDnnLogoutRequest(HttpRequest request)
        {
            if (request == null)
                return false;

            var path = request.Url?.AbsolutePath ?? request.Path ?? string.Empty;
            var fileName = VirtualPathUtility.GetFileName(path);
            if (string.Equals(fileName, "Logoff.aspx", StringComparison.OrdinalIgnoreCase))
                return true;

            var ctl = request.QueryString["ctl"];
            if (string.Equals(ctl, "Logoff", StringComparison.OrdinalIgnoreCase))
                return true;

            const string marker = "/ctl/Logoff";
            var idx = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
                return false;

            var after = idx + marker.Length;
            return after == path.Length || path[after] == '/';
        }

        private static void OnPagePreRender(object sender, EventArgs e)
        {
            var page = sender as Page;
            if (page?.Form == null)
                return;

            try
            {
                var portalSettings = PortalSettings.Current;
                if (portalSettings == null)
                    return;

                var cookie = InitialViewCookie.TryRead(portalSettings.PortalId);
                if (cookie == null || cookie.UserId <= 0)
                    return;

                var current = UserController.Instance.GetCurrentUserInfo();
                var currentId = current?.UserID ?? Null.NullInteger;
                if (currentId == cookie.UserId)
                    return;

                var currentLabel = currentId <= 0
                    ? "Anonymous"
                    : Label(current.DisplayName, current.Username);
                var originalLabel = Label(cookie.DisplayName, cookie.Username);
                var action = VirtualPathUtility.ToAbsolute("~/API/40Fingers/Impersonator/Impersonator/SwitchBack");

                var actionJs = HttpUtility.JavaScriptStringEncode(action);
                var html = string.Format(
                    "<div id=\"forty-fingers-impersonator-bar\" style=\"position:fixed;left:0;right:0;bottom:0;z-index:100000;background:#1b1b1b;color:#fff;padding:10px 16px;font:14px/1.4 Arial,sans-serif;box-shadow:0 -2px 8px rgba(0,0,0,.35);\">" +
                    "<div style=\"margin:0;display:flex;gap:12px;align-items:center;justify-content:center;flex-wrap:wrap;\">" +
                    "<span>Viewing as <strong>{0}</strong>.</span>" +
                    "<button type=\"button\" id=\"forty-fingers-impersonator-back\" style=\"background:#f15f27;color:#fff;border:0;padding:6px 12px;cursor:pointer;\">Switch back to {1}</button>" +
                    "<button type=\"button\" id=\"forty-fingers-impersonator-hide\" style=\"background:transparent;color:#fff;border:1px solid #888;padding:6px 12px;cursor:pointer;\">Hide</button>" +
                    "</div></div>" +
                    "<script>(function(){{" +
                    "var bar=document.getElementById('forty-fingers-impersonator-bar');" +
                    "var hide=document.getElementById('forty-fingers-impersonator-hide');" +
                    "var back=document.getElementById('forty-fingers-impersonator-back');" +
                    "if(hide)hide.onclick=function(){{bar.style.display='none';}};" +
                    "if(back)back.onclick=function(){{" +
                    "var form=document.createElement('form');form.method='post';form.action='{2}';document.body.appendChild(form);form.submit();" +
                    "}};" +
                    "}})();</script>",
                    HttpUtility.HtmlEncode(currentLabel),
                    HttpUtility.HtmlEncode(originalLabel),
                    actionJs);

                page.Form.Controls.Add(new LiteralControl(html));
            }
            catch
            {
                // A broken cookie must not take the page down.
            }
        }

        private static string Label(string displayName, string username)
        {
            if (!string.IsNullOrEmpty(displayName))
                return displayName;
            if (!string.IsNullOrEmpty(username))
                return username;
            return "Unknown user";
        }
    }
}
