using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace FortyFingers.Impersonator._40FingersLib
{
    public static class JsonHelpers
    {
        public static bool IsJson(this string s)
        {
            try
            {
                var dummy = JToken.Parse(s);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool HasProperty(this JObject jObject, string propertyName)
        {
            return jObject[propertyName] != null;
        }

        public static T GetValueOrDefault<T>(this JObject jObj, string propertyname, T defaulValue)
        {
            try
            {
                if (jObj.HasProperty(propertyname))
                {
                    return jObj[propertyname].Value<T>();
                }
            }
            catch { }
            return defaulValue;
        }
    }
}