using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using Menu.Remix.MixedUI;
using ModFirstAid.Plugin.reloader;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ModFirstAid.Plugin.utils
{
    internal static class Utils
    {

        public static readonly string[] SystemAsmPrefixes = [
            "BepInEx", "mscorlib", "System", "UnityEngine", "Unity.", "netstandard", "Mono.", "MonoMod",
        ];


        public static bool IsSystemAssemblyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            foreach (var p in SystemAsmPrefixes)
                if (name.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool IsOffcialAssemblyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            if (name.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static IAssemblyResolver BuildResolver()
        {
            var resolver = new DefaultAssemblyResolver();
            foreach (var refAssembly in typeof(ModReloader).Assembly.GetReferencedAssemblies())
                resolver.AddSearchDirectory(
                    Path.GetDirectoryName(AppDomain.CurrentDomain.GetAssemblies()
                        .First(i => i.GetName().Name == refAssembly.Name).Location));

            foreach (var modPath in ModManager.ActiveMods.Where(i => i.hasDLL))
            {
                resolver.AddSearchDirectory(modPath.path + "/plugins");
                resolver.AddSearchDirectory(modPath.TargetedPath + "/plugins");
                resolver.AddSearchDirectory(modPath.NewestPath + "/plugins");
            }
            return resolver;
        }

        public static bool SafeIsSubTypeOf(this TypeDefinition type, Type target)
        {
            try
            {
                return type.IsSubtypeOf(target);
            }
            catch (AssemblyResolutionException)
            {
                return false;
            }
        }

        /// <summary>
        /// Assembly拓扑排序
        /// </summary>
        /// <param name="assemblies"></param>
        /// <returns></returns>
        public static List<AssemblyDefinition> SortByDependencyOrder(
            IEnumerable<AssemblyDefinition> assemblies)
        {

            var dict = assemblies.ToDictionary(a => a.Name.Name, StringComparer.OrdinalIgnoreCase);

            var graph = dict.Keys.ToDictionary(k => k, _ => new List<string>(), StringComparer.OrdinalIgnoreCase);
            var indeg = dict.Keys.ToDictionary(k => k, _ => 0, StringComparer.OrdinalIgnoreCase);

            foreach (var asm in dict.Values)
            {
                foreach (var r in asm.MainModule.AssemblyReferences)
                {
                    if (dict.ContainsKey(r.Name))
                    {
                        graph[r.Name].Add(asm.Name.Name);
                        indeg[asm.Name.Name]++;
                    }
                }
            }
            var q = new Queue<string>(
                indeg.Where(p => p.Value == 0)
                     .Select(p => p.Key)
                     .OrderBy(s => s, StringComparer.OrdinalIgnoreCase));

            var ordered = new List<AssemblyDefinition>(dict.Count);

            while (q.Count > 0)
            {
                var u = q.Dequeue();
                ordered.Add(dict[u]);

                foreach (var v in graph[u])
                {
                    if (--indeg[v] == 0)
                        q.Enqueue(v);
                }
            }

            if (ordered.Count != dict.Count)
            {
                Plugin.LogFatal("Cyclic dependency detected");
                var remaining = indeg.Where(kv => kv.Value > 0)
                                     .Select(kv => kv.Key)
                                     .OrderBy(s => s, StringComparer.OrdinalIgnoreCase);
                ordered.AddRange(remaining.Select(k => dict[k]));
            }

            return ordered;
        }


        /// <summary>
        /// 预读取Assembly并对有效插件DLL进行名称修改
        /// </summary>
        /// <param name="dllPath"></param>
        /// <param name="resolver"></param>
        /// <param name="asm"></param>
        /// <param name="renameSimpleName"></param>
        /// <returns></returns>
        public static bool PreloadNew(string dllPath, IAssemblyResolver resolver, out AssemblyDefinition? asm, bool renameSimpleName = true)
        {
            Version? basis = null;
            try { basis = new AssemblyName(AssemblyName.GetAssemblyName(dllPath).FullName).Version; }
            catch
            {
                Plugin.LogWarning("Could not get basis version for " + dllPath);
            }

            var newVer = PluginIdentityPatcher.MakeTimestampVersion(basis);
            var rp = new ReaderParameters { ReadSymbols = File.Exists(dllPath.Replace("dll", "pdb")), AssemblyResolver = resolver };
            asm = AssemblyDefinition.ReadAssembly(dllPath, rp);
            /*
            var pluginRef = asm.MainModule.ImportReference(typeof(BaseUnityPlugin));
            if (asm.MainModule.Types.Any(i => i.SafeIsSubTypeOf(typeof(BaseUnityPlugin))))
            {
            */
            PluginIdentityPatcher.PatchIdentity
                   (asm, newVer, renameSimpleName, File.Exists(dllPath.Replace("dll", "pdb")));
                return true;
            /*
            }

            asm.Dispose();
            asm = null;
            return false;
            */
        }

        /// <summary>
        /// 加载Assembly从AssemblyDef
        /// </summary>
        /// <param name="asm"></param>
        /// <param name="symbol"></param>
        /// <returns></returns>
        public static Assembly LoadFromAssemblyDefinition(AssemblyDefinition asm, bool symbol)
        {

            var pdbStream = new MemoryStream();
            var wp = new WriterParameters()
            {
                WriteSymbols = symbol,
                SymbolWriterProvider = new PortablePdbWriterProvider(),
                SymbolStream = pdbStream
            };

            using var outMs = new MemoryStream();
            asm.Write(outMs, wp);
            return Assembly.Load(outMs.ToArray(), symbol ? pdbStream.ToArray() : null);
        }
        public static Assembly LoadNew(string dllPath, IAssemblyResolver resolver, bool renameSimpleName = true)
        {

            Version basis = null;
            try { basis = new AssemblyName(AssemblyName.GetAssemblyName(dllPath).FullName).Version; }
            catch
            {
                Plugin.LogWarning("Could not get basis version for " + dllPath);
            }
         
            var newVer = PluginIdentityPatcher.MakeTimestampVersion(basis);
            var rp = new ReaderParameters { ReadSymbols = File.Exists(dllPath.Replace("dll","pdb")), AssemblyResolver = resolver };
            using AssemblyDefinition asm = AssemblyDefinition.ReadAssembly(dllPath, rp);
            var pluginRef = asm.MainModule.ImportReference(typeof(BaseUnityPlugin));
            if (asm.MainModule.Types.Any(i => i.IsSubtypeOf(typeof(BaseUnityPlugin))))
            {
               PluginIdentityPatcher.PatchIdentity
                    (asm, newVer, renameSimpleName, File.Exists(dllPath.Replace("dll", "pdb")));
                return LoadFromAssemblyDefinition(asm, File.Exists(dllPath.Replace("dll", "pdb")));
            }
            else
            {
                return null;
            }
        }

        public static Type[] SafeGetTypes(this Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
         
                var okTypes = ex.Types?.Where(t => t != null).ToArray();

                foreach (var le in ex.LoaderExceptions)
                {
                    if (le is FileNotFoundException fnf)
                        Plugin.LogError($"[TypeLoad] {fnf.Message}\nFusion:{fnf.FusionLog}");
                    else
                        Plugin.LogError($"[TypeLoad] {le.GetType().Name}: {le.Message}");
                }
                return okTypes;
            }
        }

        public static void AddEvent(this UIelement owner, string eventName, string func)
        {
            var type = owner.GetType();
            EventInfo eInfo = type.GetEvent(eventName);
            eInfo.GetAddMethod().Invoke(owner,
                new[]
                {
                    Delegate.CreateDelegate(eInfo.EventHandlerType, owner,
                        type.GetMethod(func, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                });
        }
        public static void AddEvent(this UIelement owner, string eventName, object funcOwner, string func)
        {
            var type = owner.GetType();
            EventInfo eInfo = type.GetEvent(eventName);
            eInfo.GetAddMethod().Invoke(owner,
                new[]
                {
                    Delegate.CreateDelegate(eInfo.EventHandlerType, funcOwner,
                        funcOwner.GetType().GetMethod(func, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                });
        }
    }
}
