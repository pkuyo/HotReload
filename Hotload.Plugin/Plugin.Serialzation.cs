using HotReload.Plugin.serialization;
using MonoMod.RuntimeDetour;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;
using System.Threading.Tasks;

namespace HotReload.Plugin
{
    public partial class Plugin
    {
        private void SerialzationHooks()
        {
            _ = new Hook(typeof(BinaryFormatter).GetMethod("Deserialize", BindingFlags.NonPublic | BindingFlags.Instance,
                null, [typeof(Stream), typeof(HeaderHandler), typeof(bool), typeof(bool), typeof(IMethodCallMessage)], null),
                (Func<BinaryFormatter, Stream, HeaderHandler, bool, bool, IMethodCallMessage, object> orig, BinaryFormatter self,
                Stream serializationStream, HeaderHandler handler, bool fCheck, bool isCrossAppDomain, IMethodCallMessage methodCallMessage) =>
                {
                    if(self.Binder == null)
                    {
                        self.Binder = new RemapBinder();
                    }
                    return orig(self, serializationStream, handler, fCheck, isCrossAppDomain, methodCallMessage);
                });

            _ = new Hook(typeof(BinaryFormatter).GetMethod("Serialize", BindingFlags.NonPublic | BindingFlags.Instance,
                 null, [typeof(Stream), typeof(object), typeof(Header[]), typeof(bool)], null),
                 (Action<BinaryFormatter, Stream, object, Header[], bool> orig, BinaryFormatter self,
                Stream serializationStream, object graph, Header[] headers, bool fCheck) =>
                 {
                     if (self.Binder == null)
                     {
                         self.Binder = new RemapBinder();
                     }
                     orig(self, serializationStream, graph, headers, fCheck);
                 });

            _ = new Hook(typeof(Assembly).GetProperty(nameof(Assembly.Location)).GetGetMethod(),
                (Func<Assembly, string> orig, Assembly self) =>
                {
                    if (Instance.assemblyNamePathMap.TryGetValue(self.FullName, out var assemblyPath))
                        return assemblyPath;
                    return orig(self);
                });

            var type = Type.GetType("Newtonsoft.Json.JsonSerializer, Newtonsoft.Json");
            if(type != null)
            {
                JsonSerialzationHooks();
            }
        }

        private void JsonSerialzationHooks()
        {   
        }
    }
}
