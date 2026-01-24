using BepInEx;
using BepInEx.Bootstrap;
using ModFirstAid.Patcher;
using ModFirstAid.Plugin.utils;
using Mono.Cecil;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModFirstAid.Plugin.reloader
{
    public partial class ModReloader
    {

        public Dictionary<string, string> FullAssemblyNameMap { get; } = new();
        public Dictionary<string, string> SimpleAssemblyNameMap { get; } = new();


        public Dictionary<string, string> AssemblyNameRevMap { get; } = new();
        public Dictionary<string, string> AssemblyNamePathMap { get; } = new();
        private void AddAssemblyNameMapping(string toName, string originalPath)
        {
            var originName = AssemblyName.GetAssemblyName(originalPath);
            FullAssemblyNameMap[originName.FullName] = toName;
            SimpleAssemblyNameMap[originName.Name] = toName;
            AssemblyNameRevMap[toName] = originName.FullName;
            AssemblyNamePathMap[toName] = originalPath;
        }
        /// <summary>
        /// 实际将Assembly载入到ChainLoader
        /// </summary>
        /// <param name="assembly"></param>
        /// <param name="path"></param>
        /// <returns></returns>
        private bool LoadPluginInternal(Assembly assembly, string path)
        {
            if (typeof(Chainloader).GetField("_plugins", BindingFlags.NonPublic | BindingFlags.Static)!
               .GetValue(null) is List<BaseUnityPlugin> clPlugins)
            {
                var types = assembly.SafeGetTypes();
                foreach (var type in types)
                {
                    if (type.IsSubclassOf(typeof(BaseUnityPlugin)) && type.GetCustomAttribute<BepInPlugin>() is { } attr)
                    {

                        if (_managerObject.AddComponent(type) is BaseUnityPlugin plugin)
                        {
                            clPlugins.Add(plugin);
                            typeof(PluginInfo).GetProperty(nameof(PluginInfo.Location))!
                                .GetSetMethod(true).Invoke(plugin.Info, [path]);
                            Chainloader.PluginInfos.Add(plugin.Info.Metadata.GUID, plugin.Info);
                            LogInfo($"Loaded plugin. ID={plugin.Info.Metadata.GUID} Location={path}");
                            return true;
                        }
                    }
                }
            }
            return false;
        }
        /// <summary>
        /// 读取mod
        /// </summary>
        /// <param name="paths">mod目录</param>
        public void LoadPlugins(List<string> paths)
        {
            var assemblies = paths.Select( i=> Utils.PreloadNew(i, Resolver ??= Utils.BuildResolver(),
                out var asm) ? asm : null).ToList();


            for (int i = 0; i < paths.Count; i++)
            {
                if(assemblies[i] == null)
                    continue;
                AddAssemblyNameMapping(assemblies[i]!.FullName, paths[i]);
            }
            var notNullAssemblies = Utils.SortByDependencyOrder((List<AssemblyDefinition>)assemblies.Where(i => i!= null));

            try
            {
                foreach (var assemblyDef in notNullAssemblies)
                {
                    foreach (var ar in assemblyDef.MainModule.AssemblyReferences)
                    {
                        if (SimpleAssemblyNameMap.TryGetValue(ar.Name, out var edit))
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
                            LogDebug($"Remapped [{assemblyDef.FullName}] assembly reference. Original=" + ar.FullName + " New=" + edit);
                        }
                    }
                    LoadPluginInternal(Utils.LoadFromAssemblyDefinition(assemblyDef,
                            File.Exists(AssemblyNamePathMap[assemblyDef.FullName].Replace("dll", "pdb"))),
                        AssemblyNamePathMap[assemblyDef.FullName]);
                }
            }
            finally
            {
                foreach (var asm in notNullAssemblies) asm.Dispose();
            }
        }

        public bool LoadPlugin(string path)
        {
            try
            {
                var assembly = Utils.LoadNew(path, Resolver??= Utils.BuildResolver());
                AddAssemblyNameMapping(assembly.FullName, path);
                return LoadPluginInternal(assembly, path);
            }
            catch (Exception ex)
            {
                LogError($"Could not load plugin. Location:{path} Exception:{ex}");
                return false;
            }
        }

        /// <summary>
        /// 卸载Mod
        /// </summary>
        /// <param name="mod">mod</param>
        /// <param name="idList">mod对应的BaseUnityPlugin的ID</param>
        /// <returns>mod dll的地址</returns>
        public List<string?> UnloadPlugin(ModManager.Mod mod, out List<string> idList)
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
                    var re = type.CustomAttributes.FirstOrDefault(i
                        => i.AttributeType.FullName == "BepInEx.BepInPlugin");
                    if (re == null)
                        continue;
                    //查找所有有有效Attribute的Plugin
                    var id = re.ConstructorArguments.First();
                    idList.Add((string)id.Value);
                }
            }
            var location = new List<string?>();
            foreach(var id in idList)
            {
                location.Add(UnloadPlugin(id));
            }
            return location;
        }

        /// <summary>
        /// 卸载mod
        /// </summary>
        /// <param name="id">mod ID</param>
        /// <returns>mod位置，null表示无对应mod、mod为本mod或卸载失败</returns>
        public string? UnloadPlugin(string id)
        {
            try
            {
                if (id == Plugin.ModId)
                {
                    return null;

                }
                //从ChainLoader移除，并删除对应BaseUnityPlugin
                if (typeof(Chainloader).GetField("_plugins", BindingFlags.NonPublic | BindingFlags.Static)!
                        .GetValue(null) is List<BaseUnityPlugin> clPlugins && Chainloader.PluginInfos.TryGetValue(id, out var plugin))
                {
                    Chainloader.PluginInfos.Remove(id);
                    var inst = clPlugins.First(i => i.Info.Metadata.GUID == plugin.Metadata.GUID);
                    HookRegistryPatcher.RemoveAssemblyHooks(inst.GetType().Assembly);
                    CleanUpAllResources(inst.GetType().Assembly.GetName().Name);
                    _hookMethods.TryRemove(inst.GetType().Assembly, out _);
                    clPlugins.RemoveAll(i => i.Info.Metadata.GUID == plugin.Metadata.GUID);
                    var comps = Plugin.Instance.GetComponents(inst.GetType()); //和获取对应的BaseUnityPlugin
                    foreach (var c in comps)
                    {
                        if (c != null) Object.Destroy(c);
                    }
                    return plugin.Location;
                }
                return null;
            }
            catch (Exception ex)
            {
                LogError($"Could not unload plugin. ID={id} Exception:{ex}");
                return null;
            }
        }

        public void ReloadPlugin(ModManager.Mod mod)
        {
            Resolver ??= Utils.BuildResolver();
            LogInfo($"Reloading plugin. ModID={mod.id}");
            var locations = UnloadPlugin(mod, out var idList);
            var hasLoaded = new HashSet<string>();
            for (int i = 0; i < locations.Count; i++)
            {
                var id = idList[i];
                // ReSharper disable once CanSimplifySetAddingWithSingleCall
                if (locations[i] is { } location && !hasLoaded.Contains(location))
                {
                    hasLoaded.Add(location);
                    LogInfo($"Unload hooks.  AssemblyID={id}");
                    try
                    {
                        if (!LoadPlugin(location))
                        {
                            LogError($"Could not reload plugin. AssemblyID={id} Location={location}");
                        }
                    }
                    catch (Exception ex)
                    {
                        LogError($"Could not reload plugin.  AssemblyID={id} Location={location} Exception={ex}");
                    }
                }
                else
                {
                    LogWarning($"Could not unload hooks.  AssemblyID={id}");
                }
            }
        }

    }
}
