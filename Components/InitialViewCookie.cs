using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Xml;
using DotNetNuke.Entities.Portals;
using DotNetNuke.Entities.Users;
using FortyFingers.Library;

namespace FortyFingers.Impersonator.Components
{
    public class InitialViewCookie
    {
        private const string CookieVersion = "1";
        private int PortalId { get; set; }

        public static InitialViewCookie TryRead(int portalId)
        {
            try
            {
                if (CookieUtil.GetEncryptedCookie(CookieKeyFor(portalId)) == null)
                    return null;

                return new InitialViewCookie(portalId, createIfMissing: false);
            }
            catch
            {
                return null;
            }
        }

        public static InitialViewCookie GetOrCreate(int portalId)
        {
            return new InitialViewCookie(portalId, createIfMissing: true);
        }

        /// <summary>
        /// Drops the impersonation cookie when the original user logs out of DNN.
        /// A logout while impersonating someone else leaves the cookie in place so
        /// the bar can still switch back.
        /// </summary>
        public static void ClearIfOriginalUserIsLoggingOut()
        {
            var current = UserController.Instance.GetCurrentUserInfo();
            if (current == null || current.UserID <= 0)
                return;

            foreach (var portalId in PortalIdsFromRequest())
            {
                var cookie = TryRead(portalId);
                if (cookie != null && cookie.UserId == current.UserID)
                    cookie.Delete();
            }
        }

        private static IEnumerable<int> PortalIdsFromRequest()
        {
            var ids = new HashSet<int>();

            try
            {
                var portalSettings = PortalSettings.Current;
                if (portalSettings != null && portalSettings.PortalId >= 0)
                    ids.Add(portalSettings.PortalId);
            }
            catch
            {
                // Logoff.aspx may not have portal settings yet.
            }

            var context = HttpContext.Current;
            var cookies = context?.Request?.Cookies;
            if (cookies?.AllKeys == null)
                return ids;

            var prefix = Constants.InitialViewCookieName + "-";
            foreach (var rawKey in cookies.AllKeys)
            {
                if (string.IsNullOrEmpty(rawKey))
                    continue;

                var key = context.Server.UrlDecode(rawKey) ?? rawKey;
                if (!key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (int.TryParse(key.Substring(prefix.Length), out var portalId))
                    ids.Add(portalId);
            }

            return ids;
        }

        private InitialViewCookie(int portalId, bool createIfMissing)
        {
            PortalId = portalId;

            if (CookieUtil.GetEncryptedCookie(CookieKey) == null)
            {
                if (!createIfMissing)
                    throw new InvalidOperationException("Impersonation cookie is missing.");

                CreateXml();
                SetCookie();
            }
            else
            {
                GetCookie();
            }
        }

        private static string CookieKeyFor(int portalId)
        {
            return string.Format("{0}-{1}", Constants.InitialViewCookieName, portalId);
        }

        private string CookieKey
        {
            get { return CookieKeyFor(PortalId); }
        }

        private void GetCookie()
        {
            var value = CookieUtil.GetEncryptedCookieValue(CookieKey);

            if (string.IsNullOrEmpty(value))
                throw new InvalidOperationException("Impersonation cookie is empty.");

            CookieXmlDoc = new XmlDocument();
            CookieXmlDoc.LoadXml(value);

            var versionNode = CookieXmlDoc.SelectSingleNode("userselector/version");
            if (versionNode == null || versionNode.InnerText != CookieVersion)
                throw new InvalidOperationException("Impersonation cookie is not current.");

            // Rewrite under the plain cookie name. Never rebuild it from the user who is logged in now.
            SetCookie();
        }

        private void SetCookie()
        {
            var value = CookieXmlDoc.OuterXml;

            CookieUtil.SetEncryptedCookie(CookieKey, value);
        }

        private XmlDocument CookieXmlDoc { get; set; }

        private void CreateXml()
        {
            CookieXmlDoc = new XmlDocument();
            CookieXmlDoc.AppendChild(CookieXmlDoc.CreateElement("userselector"));

            Version = CookieVersion;
            UserId = CurrentUserInfo.UserID;
            Username = CurrentUserInfo.Username;
            DisplayName = CurrentUserInfo.DisplayName;
            UserRoles = CurrentUserInfo.Roles.ToList();
            IsSuperUser = CurrentUserInfo.IsSuperUser;
        }

        private UserInfo _currentUserInfo=null;
        private UserInfo CurrentUserInfo
        {
            get
            {
                if(_currentUserInfo == null)
                {
                    _currentUserInfo = UserController.Instance.GetCurrentUserInfo();
                }
                return _currentUserInfo;
            }
        }

        public string Version
        {
            get
            {
                var versionNode = CookieXmlDoc.SelectSingleNode("userselector/version");
                return versionNode == null ? string.Empty : versionNode.InnerText;
            }
            private set
            {
                // see if the element exists
                var versionNode = CookieXmlDoc.SelectSingleNode("userselector/version");
                if (versionNode == null)
                {
                    // create the element if needed
                    versionNode = CookieXmlDoc.CreateElement("version");
                    CookieXmlDoc.DocumentElement.AppendChild(versionNode);
                }
                versionNode.InnerText = value;
            }
        }

        public string Username
        {
            get
            {
                // check for possible nullreferences
                if (CookieXmlDoc.SelectSingleNode("userselector/username") == null)
                {
                    // initialize if needed
                    Username = CurrentUserInfo.Username;
                }

                return CookieXmlDoc.SelectSingleNode("userselector/username").InnerText;
            }
            private set
            {
                // see if the element exists
                var usernameNode = CookieXmlDoc.SelectSingleNode("userselector/username");
                if (usernameNode==null)
                {
                    // create the element if needed
                    usernameNode = CookieXmlDoc.CreateElement("username");
                    CookieXmlDoc.DocumentElement.AppendChild(usernameNode);
                }
                usernameNode.InnerText = value;
            }
        }

        public string DisplayName
        {
            get
            {
                // check for possible nullreferences
                if (CookieXmlDoc.SelectSingleNode("userselector/displayname") == null)
                {
                    // initialize if needed
                    DisplayName = CurrentUserInfo.DisplayName;
                }

                return CookieXmlDoc.SelectSingleNode("userselector/displayname").InnerText;
            }
            private set
            {
                // see if the element exists
                var displaynameNode = CookieXmlDoc.SelectSingleNode("userselector/displayname");
                if (displaynameNode == null)
                {
                    // create the element if needed
                    displaynameNode = CookieXmlDoc.CreateElement("displayname");
                    CookieXmlDoc.DocumentElement.AppendChild(displaynameNode);
                }
                displaynameNode.InnerText = value;
            }
        }

        public int UserId
        {
            get
            {
                // check for possible nullreferences
                if (CookieXmlDoc.SelectSingleNode("userselector/userid") == null)
                {
                    // initialize if needed
                    UserId = CurrentUserInfo.UserID;
                }

                return int.Parse(CookieXmlDoc.SelectSingleNode("userselector/userid").InnerText);
            }
            private set
            {
                // see if the element exists
                var useridNode = CookieXmlDoc.SelectSingleNode("userselector/userid");
                if (useridNode==null)
                {
                    // create the element if needed
                    useridNode = CookieXmlDoc.CreateElement("userid");
                    CookieXmlDoc.DocumentElement.AppendChild(useridNode);
                }
                useridNode.InnerText = value.ToString();
            }
        }

        public bool IsSuperUser
        {
            get
            {
                // check for possible nullreferences
                if (CookieXmlDoc.SelectSingleNode("userselector/isSuperUser") == null)
                {
                    // initialize if needed
                    IsSuperUser = CurrentUserInfo.IsSuperUser;
                }

// ReSharper disable PossibleNullReferenceException
                return bool.Parse(CookieXmlDoc.SelectSingleNode("userselector/isSuperUser").InnerText);
// ReSharper restore PossibleNullReferenceException
            }
            private set
            {
                // see if the element exists
                var isSuperUserNode = CookieXmlDoc.SelectSingleNode("userselector/isSuperUser");
                if (isSuperUserNode == null)
                {
                    // create the element if needed
                    isSuperUserNode = CookieXmlDoc.CreateElement("isSuperUser");
                    CookieXmlDoc.DocumentElement.AppendChild(isSuperUserNode);
                }
                isSuperUserNode.InnerText = value.ToString();
            }
        }

        public List<string> UserRoles
        {
            get
            {
                // check for possible nullreferences
                if(CookieXmlDoc.SelectSingleNode("userselector/roles") == null 
                    || CookieXmlDoc.SelectNodes("userselector/roles/role") == null)
                {
                    // initialize if needed
                    UserRoles = CurrentUserInfo.Roles.ToList();
                }

                var roles = new List<String>();
// ReSharper disable PossibleNullReferenceException (Has been avoided)
                foreach (XmlNode roleElement in CookieXmlDoc.SelectNodes("userselector/roles/role"))
// ReSharper restore PossibleNullReferenceException
                {
                    roles.Add(roleElement.InnerText);
                }
                return roles;
            }
            private set
            {
                // see if the element exists
                var rolesNode = CookieXmlDoc.SelectSingleNode("userselector/roles");
                if(rolesNode == null)
                {
                    // create the element if needed
                    rolesNode = CookieXmlDoc.CreateElement("roles");
                    CookieXmlDoc.DocumentElement.AppendChild(rolesNode);
                }

                // clear all "role" elements
                rolesNode.InnerXml = "";

                foreach (string role in value)
                {
                    // recreate the needed ones
                    var roleNode = CookieXmlDoc.CreateElement("role");
                    roleNode.InnerText = role;
                    rolesNode.AppendChild(roleNode);
                }
            }
        }

        /// <summary>
        /// Removes the initialviewcookie
        /// </summary>
        public void Delete()
        {
            CookieUtil.DeleteEncryptedCookie(CookieKey);
        }
    }
}