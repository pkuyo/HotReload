using Newtonsoft.Json.Serialization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace HotReload.Plugin.serialization
{
    internal class JsonRemapBinder : ISerializationBinder
    {
        private readonly ISerializationBinder _fallback = new DefaultSerializationBinder();
        public void BindToName(Type serializedType, out string assemblyName, out string typeName)
        {
            assemblyName = null;
            typeName = null;
            if (Plugin.Instance.assmeblyNameRevMap.TryGetValue(serializedType.Assembly.FullName, out var remappedAssemblyName))
            {
                assemblyName = remappedAssemblyName;
                typeName = serializedType.FullName;
            }

            foreach (var kv in Plugin.Instance.assmeblyNameRevMap)
            {
                if (serializedType.FullName.Contains(kv.Key))
                {
                    typeName = serializedType.FullName.Replace(kv.Key, kv.Value);
                    assemblyName = serializedType.Assembly.FullName;
                    break;
                }
            }

            if (assemblyName == null || typeName == null)
            {
                _fallback.BindToName(serializedType, out assemblyName, out typeName);
            }
        }

        public Type BindToType(string assemblyName, string typeName)
        {
            var simpleName = new AssemblyName(assemblyName).Name;

            foreach (var kv in Plugin.Instance.fullAssmeblyNameMap)
            {
                Plugin.LogInfo($"[RemapBinder] Checking remap [{kv.Key}] -> [{kv.Value}] for type {typeName}");
                if (typeName.Contains(kv.Key))
                {
                    typeName = typeName.Replace(kv.Key, kv.Value);
                    break;
                }
            }

            if (Plugin.Instance.fullAssmeblyNameMap.TryGetValue(assemblyName, out var remappedAssemblyName))
            {
                assemblyName = remappedAssemblyName;
            }


            var re = Type.GetType($"{typeName}, {assemblyName}", throwOnError: false);
            if (re != null) return re;
            if (!string.IsNullOrEmpty(assemblyName))
            {
                var asm = Assembly.Load(assemblyName);
                re = asm.GetType(typeName, throwOnError: false);
                if (re != null) return re;
            }
            Plugin.LogWarning($"[RemapBinder] Could not find type {typeName} in assembly {assemblyName}, retrying with simple name.");
            re = Type.GetType($"{typeName}, {simpleName}");

            if (!string.IsNullOrEmpty(simpleName))
            {
                var asm = Assembly.Load(simpleName);
                re = asm.GetType(typeName, throwOnError: false);
                if (re != null) return re;
            }

            return _fallback.BindToType(assemblyName, typeName);
        }
    }
}
