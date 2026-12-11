using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace PowerPosWin
{
    /// <summary>Small JSON facade used for pending-bill item payloads.</summary>
    public static class Json
    {
        public static string Encode(object value)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 8 * 1024 * 1024;
            return serializer.Serialize(value);
        }

        public static object Decode(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 8 * 1024 * 1024;
                return serializer.DeserializeObject(text);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static List<Dictionary<string, object>> AsList(object value)
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            object[] array = value as object[];
            if (array == null) return result;
            foreach (object item in array)
            {
                Dictionary<string, object> map = item as Dictionary<string, object>;
                if (map != null) result.Add(map);
            }
            return result;
        }

        public static string Str(Dictionary<string, object> map, string key, string fallback)
        {
            if (map == null || !map.ContainsKey(key) || map[key] == null) return fallback;
            return Convert.ToString(map[key], System.Globalization.CultureInfo.InvariantCulture);
        }

        public static double Num(Dictionary<string, object> map, string key, double fallback)
        {
            if (map == null || !map.ContainsKey(key) || map[key] == null) return fallback;
            try { return Convert.ToDouble(map[key], System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception) { return fallback; }
        }

        public static long Long(Dictionary<string, object> map, string key, long fallback)
        {
            if (map == null || !map.ContainsKey(key) || map[key] == null) return fallback;
            try { return Convert.ToInt64(map[key], System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception) { return fallback; }
        }
    }
}
