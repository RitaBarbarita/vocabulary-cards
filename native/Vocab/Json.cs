using System.Web.Script.Serialization;

namespace Vocab
{
    public static class Json
    {
        public static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 };
        }

        public static string Write(object value)
        {
            return Serializer().Serialize(value);
        }

        public static T Read<T>(string text)
        {
            return Serializer().Deserialize<T>(text);
        }
    }
}
