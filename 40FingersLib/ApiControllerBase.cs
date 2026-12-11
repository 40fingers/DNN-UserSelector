using DotNetNuke.Common.Utilities;
using DotNetNuke.Entities.Portals;
using DotNetNuke.Entities.Users;
using DotNetNuke.Instrumentation;
using DotNetNuke.Security;
using DotNetNuke.Web.Api;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Web;
using System.Web.Http;

namespace FortyFingers.Impersonator._40FingersLib
{
    [SupportedModules("40Fingers Impersonator")]
    [DnnModuleAuthorize(AccessLevel = SecurityAccessLevel.Admin)]
    public class ApiControllerBase  : DnnApiController
    {
        private HttpRequest CurrentRequest => HttpContext.Current?.Request;

        public ILog Logger { get; }

        protected ApiControllerBase()
        {
            Logger = LoggerSource.Instance.GetLogger(GetType());
        }

        public void LogError(Exception exc)
        {
            try
            {
                if (exc != null)
                {
                    Logger.Error(exc.Message, exc);

                    if (exc.InnerException != null)
                    {
                        LogError(exc.InnerException);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex.Message, ex);
            }
        }

        public string GetBodyContent()
        {
            using var buffer = new MemoryStream();
            CurrentRequest.InputStream.CopyTo(buffer);
            CurrentRequest.InputStream.Seek(0, SeekOrigin.Begin);
            return CurrentRequest.ContentEncoding.GetString(buffer.ToArray());
        }

        public T ContentJ<T>() where T : JToken
        {
            // get content from the request into a string
            HttpContent requestContent = Request.Content;
            string jsonContent = requestContent.ReadAsStringAsync().Result;

            // see if it's actually JSON
            if (!jsonContent.IsJson())
            {
                throw new Exception("Request body is not valid JSON");
            }

            // Parse the json string
            var jtoken = JToken.Parse(jsonContent);
            // see if it's the correct type
            if (typeof(T) == typeof(JToken) ||
                (jtoken.Type == JTokenType.Array && typeof(T) == typeof(JArray)) ||
                (jtoken.Type == JTokenType.Object && typeof(T) == typeof(JObject)))
            {
                // we can safely return it
                return (T)jtoken;
            }

            throw new Exception($"Request body is not of type {typeof(T).Name}");
        }

        [HttpGet]
        [ActionName("GetConfig")]
        public HttpResponseMessage GetConfig()
        {
            PortalDefaults.Ensure(PortalSettings.PortalId);
            // Links in task mail need the page BTrack lives on (docs/06, section 35).
            Vissmane.BTrack.Features.Pathways.Services.TaskMail.RememberPage(PortalSettings.PortalId, Request.Headers.Referrer);
            var enabled = BModules.EnabledKeys(PortalSettings.PortalId);
            var retval = new ModuleConfigModel
            {
                // Module View is enough to edit (docs/06 section 8). The pathways screens
                // still hide write controls when this is false.
                CanEdit = true,
                IsAdministrator = UserInfo.IsAdmin,
                IsSuperUser = UserInfo.IsSuperUser,
                BModules = enabled,
                UserId = UserInfo.UserID,
            };

            return Request.CreateResponse(retval);
        }
    }
}