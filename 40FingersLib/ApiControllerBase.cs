using DotNetNuke.Instrumentation;
using DotNetNuke.Web.Api;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Net.Http;
using System.Web;
using System.Web.Http;
using FortyFingers.Impersonator._40FingersLib;

namespace FortyFingers.Impersonator._40FingersLib
{
    public class ApiControllerBase : DnnApiController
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
            HttpContent requestContent = Request.Content;
            string jsonContent = requestContent.ReadAsStringAsync().Result;

            if (!jsonContent.IsJson())
            {
                throw new Exception("Request body is not valid JSON");
            }

            var jtoken = JToken.Parse(jsonContent);
            if (typeof(T) == typeof(JToken) ||
                (jtoken.Type == JTokenType.Array && typeof(T) == typeof(JArray)) ||
                (jtoken.Type == JTokenType.Object && typeof(T) == typeof(JObject)))
            {
                return (T)jtoken;
            }

            throw new Exception($"Request body is not of type {typeof(T).Name}");
        }
    }
}
