using BepInEx;
using BepInEx.Bootstrap;
using HotReload.Patcher;
using HotReload.Plugin.resources;
using HotReload.Plugin.Util;
using Menu;
using Mono.Cecil;
using MonoMod.ModInterop;
using RWCustom;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace HotReload.Plugin
{
    public partial class Plugin
    {

        public Dictionary<string, string> fullAssmeblyNameMap = new();
        public Dictionary<string, string> simpleAssmeblyNameMap = new();


        public Dictionary<string, string> assmeblyNameRevMap = new();
        public Dictionary<string, string> assemblyNamePathMap = new();
        private void AddAssemblyNameMapping(string toName, string originalPath)
        {
            var originName = AssemblyName.GetAssemblyName(originalPath);
            fullAssmeblyNameMap[originName.FullName] = toName;
            simpleAssmeblyNameMap[originName.Name] = toName;
            assmeblyNameRevMap[toName] = originName.FullName;
            assemblyNamePathMap[toName] = originalPath;
        }

        private bool LoadPluginInternal(Assembly assembly,string path)
        {
            if (assembly == null)
            {
                Assembly.LoadFrom(path);
                return true;
            }
            if (typeof(Chainloader).GetField("_plugins", BindingFlags.NonPublic | BindingFlags.Static)
               .GetValue(null) is List<BaseUnityPlugin> plugins)
            {
                var types = assembly.SafeGetTypes();
                for (int i = 0; i < types.Length; i++)
                {
                    var type = types[i];
                    if (type.IsSubclassOf(typeof(BaseUnityPlugin)) && type.GetCustomAttribute<BepInPlugin>() is { } attr)
                    {

                        if (managerObject.AddComponent(type) is BaseUnityPlugin plugin)
                        {
                            plugins.Add(plugin);
                            typeof(PluginInfo).GetProperty(nameof(PluginInfo.Location))
                                .GetSetMethod(true).Invoke(plugin.Info, [path]);
                            Chainloader.PluginInfos.Add(plugin.Info.Metadata.GUID, plugin.Info);
                            Logger.LogInfo($"Reloaded plugin. ID={plugin.Info.Metadata.GUID} Location={path}");

                            return true;
                        }
                    }
                }
            }
            return false;
        }

        public void LoadPlugins(List<string> paths)
        {
            var asms = paths.Select( i=> Utils.PreloadNew(i, Resolver ??= Utils.BuildResolver(), out var asm) ? asm : null).ToList();
   
            for (int i = 0; i < paths.Count; i++)
            {
                if(asms[i] == null)
                    continue;
                AddAssemblyNameMapping(asms[i].FullName, paths[i]);
            }
            asms = Utils.SortByDependencyOrder(asms.Where(i => i!= null));
            try
            {
                for (int i = 0; i < asms.Count; i++)
                {
                    foreach (var ar in asms[i].MainModule.AssemblyReferences)
                    {
                        if (simpleAssmeblyNameMap.TryGetValue(ar.Name, out var edit))
                        {
                            var an = new AssemblyName(edit);
                            ar.Name = an.Name;
                            ar.Version = an.Version;
                            ar.Culture = an.CultureName;
                            ar.PublicKey = an.GetPublicKey();
                            ar.PublicKeyToken = an.GetPublicKeyToken();
                            ar.HashAlgorithm = an.HashAlgorithm switch
                            {
                                System.Configuration.Assemblies.AssemblyHashAlgorithm.SHA1 => AssemblyHashAlgorithm.SHA1,
                                _ => AssemblyHashAlgorithm.None,
                            };
                            Logger.LogDebug($"Remapped [{asms[i].FullName}] assembly reference. Original=" + ar.FullName + " New=" + edit);
                        }
                    }
                    LoadPluginInternal(Utils.LoadFromAssemblyDefinition(asms[i], File.Exists(assemblyNamePathMap[asms[i].FullName].Replace("dll", "pdb"))), assemblyNamePathMap[asms[i].FullName]);
                }
            }
            finally
            {
                foreach (var asm in asms) asm.Dispose();
            }
        }

        public bool LoadPlugin(string path)
        {
            try
            {
                var assembly = Utils.LoadNew(path, Resolver??= Utils.BuildResolver());
                var originName = AssemblyName.GetAssemblyName(path);
                AddAssemblyNameMapping(assembly.FullName, path);
                return LoadPluginInternal(assembly, path);
            }
            catch (Exception ex)
            {
                Logger.LogError($"Could not load plugin. Location:{path} Exception:{ex}");
                return false;
            }
        }
        public List<string> UnloadPlugin(ModManager.Mod mod, out List<string> idList)
        {
            var folder = mod.TargetedPath + "/plugins";
            if (!Directory.Exists(folder))
                folder = mod.NewestPath + "/plugins";
            if (!Directory.Exists(folder))
                folder = mod.path + "/plugins";
            idList = new List<string>();
            Resolver ??= Utils.BuildResolver();
            ((DefaultAssemblyResolver)Resolver).AddSearchDirectory(folder);
            foreach (var file in new DirectoryInfo(folder).GetFiles("*.dll"))
            {
                using var asm = AssemblyDefinition.ReadAssembly(file.FullName, new ReaderParameters
                {
                    AssemblyResolver = Resolver
                });
                foreach (var type in asm.MainModule.Types.Where(i => i.SafeIsSubTypeOf(typeof(BaseUnityPlugin))))
                {
                    var re = type.CustomAttributes.FirstOrDefault(i =>
                    { 
                        return i.AttributeType.FullName == "BepInEx.BepInPlugin";
                    });
                    if (re == null)
                        continue;
                    var id = re.ConstructorArguments.First();
                    idList.Add((string)id.Value);
                }
            }
            var location = new List<string>();
            foreach(var id in idList)
            {
                location.Add(UnloadPlugin(id));
            }
            return location;
        }
        public string UnloadPlugin(string id)
        {
            try
            {
                if (id == ModId)
                {
                    return null;

                }
                if (typeof(Chainloader).GetField("_plugins", BindingFlags.NonPublic | BindingFlags.Static)
                        .GetValue(null) is List<BaseUnityPlugin> plugins && Chainloader.PluginInfos.TryGetValue(id, out var plugin))
                {
                    Chainloader.PluginInfos.Remove(id);
                    var inst = plugins.First(i => i.Info.Metadata.GUID == plugin.Metadata.GUID);
                    HotReloadPatcher.RemoveAssemblyHooks(inst.GetType().Assembly);
                    CleanUpAllResources(inst.GetType().Assembly.GetName().Name);
                    hookMethods.TryRemove(inst.GetType().Assembly, out _);
                    plugins.RemoveAll(i => i.Info.Metadata.GUID == plugin.Metadata.GUID);
                    var comps = GetComponents(inst.GetType());
                    foreach (var c in comps)
                    {
                        if (c != null) Destroy(c);
                    }
                    return plugin.Location;
                }
                return null;
            }
            catch (Exception ex)
            {
                Logger.LogError($"Could not unload plugin. ID={id} Exception:{ex}");
                return null;
            }
        }

        public void ReloadPlugin(ModManager.Mod mod)
        {
            Resolver = Utils.BuildResolver();
            Logger.LogInfo($"Reloading plugin. ModID={mod.id}");
            var locations = UnloadPlugin(mod, out var idList);
            for (int i = 0; i < locations.Count; i++)
            {
                var id = idList[i];
                if (locations[i] is { } location)
                {
                    Logger.LogInfo($"Unload hooks.  AssemblyID={id}");
                    try
                    {
                        if (!LoadPlugin(location))
                        {
                            Logger.LogError($"Could not reload plugin. AssemblyID={id} Location={location}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError($"Could not reload plugin.  AssemblyID={id} Location={location} Exception={ex}");
                    }
                }
                else
                {
                    Logger.LogWarning($"Could not unload hooks.  AssemblyID={id}");
                }
            }
        }

    }
}
