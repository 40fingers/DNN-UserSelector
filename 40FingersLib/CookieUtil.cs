using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using FortyFingers.Impersonator.Components;

namespace FortyFingers.Library
{
    public class CookieUtil
    {

        // SetTripleDESEncryptedCookie - key & value only
        public static void SetTripleDESEncryptedCookie(string key, string value)
        {
            // Convert parts
            if (!HttpContext.Current.IsDebuggingEnabled)
            {
                key = EncryptionUtils.EncryptTripleDES(key);
                value = EncryptionUtils.EncryptTripleDES(value);
            }
            SetCookie(key, value);
        }

        // SetTripleDESEncryptedCookie - overloaded method with expires parameter
        public static void SetTripleDESEncryptedCookie(string key, string value, DateTime expires)
        {
            // Convert parts
            if (!HttpContext.Current.IsDebuggingEnabled)
            {
                key = EncryptionUtils.EncryptTripleDES(key);
                value = EncryptionUtils.EncryptTripleDES(value);
            }
            SetCookie(key, value, expires);
        }

        // SetEncryptedCookie - key & value only.
        // The name stays plain. Encrypting it does not round-trip: the browser
        // sends the name back and ASP.NET decodes it, so the lookup misses.
        public static void SetEncryptedCookie(string key, string value)
        {
            if (!HttpContext.Current.IsDebuggingEnabled)
            {
                value = EncryptionUtils.Encrypt(value);
            }
            SetCookie(key, value);
        }

        // SetEncryptedCookie - overloaded method with expires parameter
        public static void SetEncryptedCookie(string key, string value, DateTime expires)
        {
            if (!HttpContext.Current.IsDebuggingEnabled)
            {
                value = EncryptionUtils.Encrypt(value);
            }
            SetCookie(key, value, expires);
        }

        // SetCookie - key & value only
        public static void SetCookie(string key, string value)
        {
            // Encode Part
            key = HttpContext.Current.Server.UrlEncode(key);
            value = HttpContext.Current.Server.UrlEncode(value);
            HttpCookie cookie;
            cookie = new HttpCookie(key, value);
            SetCookie(cookie);
        }

        // SetCookie - overloaded with expires parameter
        public static void SetCookie(string key, string value, DateTime expires)
        {
            // Encode Parts
            key = HttpContext.Current.Server.UrlEncode(key);
            value = HttpContext.Current.Server.UrlEncode(value);
            HttpCookie cookie;
            cookie = new HttpCookie(key, value);
            cookie.Expires = expires;
            SetCookie(cookie);
        }

        // SetCookie - HttpCookie only
        // final step to set the cookie to the response clause
        public static void SetCookie(HttpCookie cookie)
        {
            cookie.Path = "/";
            cookie.HttpOnly = true;
            DeleteCookie(cookie.Name);
            HttpContext.Current.Response.Cookies.Add(cookie);
        }

        public static void DeleteEncryptedCookie(string key)
        {
            ExpireCookie(HttpContext.Current.Server.UrlEncode(key));

            // Drop a cookie left behind by the old encrypted-name format.
            if (!HttpContext.Current.IsDebuggingEnabled)
            {
                var encrypted = EncryptionUtils.Encrypt(key);
                ExpireCookie(encrypted);
                ExpireCookie(HttpContext.Current.Server.UrlEncode(encrypted));
            }
        }

        private static void ExpireCookie(string key)
        {
            var expired = new HttpCookie(key, "")
            {
                Expires = DateTime.UtcNow.AddDays(-1),
                Path = "/",
                HttpOnly = true
            };
            HttpContext.Current.Response.Cookies.Set(expired);
        }

        public static void DeleteCookie(string key)
        {
            if (HttpContext.Current.Response.Cookies[key] != null)
            {
                HttpContext.Current.Response.Cookies.Remove(key);
            }
        }

        // GET COOKIE FUNCTIONS *****************************************************
        public static string GetTripleDESEncryptedCookieValue(string key)
        {
            // encrypt key only - encoding done in GetCookieValue
            if (!HttpContext.Current.IsDebuggingEnabled)
            {
                key = EncryptionUtils.EncryptTripleDES(key);
            }
            // get value 
            string value;
            value = GetCookieValue(key);
            // decrypt value
            if (!HttpContext.Current.IsDebuggingEnabled)
            {
                value = EncryptionUtils.DecryptTripleDES(value);
            }
            return value;
        }

        public static HttpCookie GetTripleDESEncryptedCookie(string key)
        {
            // encrypt key only - encoding done in GetCookieValue
            if (!HttpContext.Current.IsDebuggingEnabled)
            {
                key = EncryptionUtils.EncryptTripleDES(key);
            }
            return GetCookie(key);
        }

        public static string GetEncryptedCookieValue(string key)
        {
            var cookie = FindRequestCookie(key);
            if (cookie == null || string.IsNullOrEmpty(cookie.Value))
                return "";

            var decoded = HttpContext.Current.Server.UrlDecode(cookie.Value);
            if (HttpContext.Current.IsDebuggingEnabled)
                return decoded;

            try
            {
                return EncryptionUtils.Decrypt(decoded);
            }
            catch
            {
                try
                {
                    return EncryptionUtils.Decrypt(cookie.Value);
                }
                catch
                {
                    return "";
                }
            }
        }

        public static HttpCookie GetEncryptedCookie(string key)
        {
            return FindRequestCookie(key);
        }

        private static HttpCookie FindRequestCookie(string key)
        {
            var request = HttpContext.Current.Request;
            var server = HttpContext.Current.Server;
            var cookie = request.Cookies.Get(server.UrlEncode(key));
            if (cookie != null || HttpContext.Current.IsDebuggingEnabled)
                return cookie;

            // Older builds encrypted the name. ASP.NET decodes that name before
            // it lands in Request.Cookies, so check both forms.
            var encrypted = EncryptionUtils.Encrypt(key);
            return request.Cookies.Get(encrypted)
                ?? request.Cookies.Get(server.UrlEncode(encrypted));
        }

        public static HttpCookie GetCookie(string key)
        {
            // encode key for retrieval
            key = HttpContext.Current.Server.UrlEncode(key);
            return HttpContext.Current.Request.Cookies.Get(key);
        }

        public static string GetCookieValue(string key)
        {
            try
            {
                // don't encode key for retrieval here
                // done in the GetCookie function
                // get value 
                string value;
                value = GetCookie(key).Value;
                // decode stored value
                value = HttpContext.Current.Server.UrlDecode(value);
                return value;
            }
            catch 
            {
                return "";
            }
        }
    }
}