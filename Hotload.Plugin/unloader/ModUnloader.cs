using BepInEx;
using BepInEx.Bootstrap;
using ModFirstAid.Patcher;
using ModFirstAid.Plugin.utils;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using MonoWeaver.Cecil;
using MonoWeaver.Patterns;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Permissions;
using System.Threading;
using UnityEngine;

namespace ModFirstAid.Plugin.reloader
{

    public partial class ModUnloader
    {

        private readonly SynchronizationContext _ctx;

        private readonly static Lazy<ModUnloader> _instance = new Lazy<ModUnloader>(() => new ModUnloader());

        public static ModUnloader Instance => _instance.Value;

        private IAssemblyResolver? Resolver { get; set; }

        private ModUnloader()
        {
            _ctx = SynchronizationContext.Current;
            ResourceRegistry();

            try
            {
                HookModManager.Manager.SkippDetourTracker.Add(typeof(On.AboveCloudsView).Assembly);
                HookModManager.Manager.SkippDetourTracker.Add(typeof(AboveCloudsView).Assembly);
                HookModManager.Manager.OnHook += Manager_OnHook;
                using (new DetourContext(priority: int.MaxValue))
                {
                    On.ModManager.WrapModsInit += (orig) => MarkWarpHook(() => orig());
                    On.ModManager.WrapPreModsInit += (orig) => MarkWarpHook(() => orig());
                    On.ModManager.WrapPreModsDisabledEnabled += (orig) => MarkWarpHook(() => orig());
                    On.ModManager.WrapPostModsInit += (orig) => MarkWarpHook(() => orig());
                    On.ModManager.WrapOnModsDisabled += (orig) => MarkWarpHook(() => orig());

                    IL.ModManager.WrapModsInit += MarkWarpHook;
                    IL.ModManager.WrapPreModsInit += MarkWarpHook;
                    IL.ModManager.WrapPreModsDisabledEnabled += MarkWarpHook;
                    IL.ModManager.WrapPostModsInit += MarkWarpHook;
                    IL.ModManager.WrapOnModsDisabled += MarkWarpHook;
                }
            }
            catch (Exception ex)
            {
                LogError("Failed to initialize ModUnloader: " + ex);
                Debug.LogException(ex);
            }
        }

        private void MarkWarpHook(ILContext il)
        {
            il.Method.Match(Cil.Value(() => P.Any<Type>("type").Assembly)).Single()
                .Observe(static ass => HookModManager.Manager.WarpAssembly = ass);
        }
        private void MarkWarpHook(Action warp)
        {
            HookModManager.Manager.IsWarping = true;
            try
            {
                warp();
            }
            finally
            {
                HookModManager.Manager.IsWarping = false;
            }
        }

    }

    partial class ModUnloader
    {
        /// <summary>
        /// 卸载Mod
        /// </summary>
        /// <param name="mod">mod</param>
        /// <param name="idList">mod对应的BaseUnityPlugin的ID</param>
        public bool UnloadPlugin(ModManager.Mod mod)
        {
            return UnloadPlugin(mod.id);
        }

        /// <summary>
        /// 卸载mod
        /// </summary>
        /// <param name="id">mod ID</param>
        /// <returns>mod位置，null表示无对应mod、mod为本mod或卸载失败</returns>
        public bool UnloadPlugin(string id)
        {
            try
            {
                if (id == Plugin.ModId)
                {
                    return false;
                }

                Utils.DisableMod(id);

                //从ChainLoader移除，并删除对应BaseUnityPlugin
                if (typeof(Chainloader).GetField("_plugins", BindingFlags.NonPublic | BindingFlags.Static)!
                        .GetValue(null) is List<BaseUnityPlugin> clPlugins && Chainloader.PluginInfos.TryGetValue(id, out var plugin))
                {
                    Chainloader.PluginInfos.Remove(id);
                    var inst = clPlugins.First(i => i.Info.Metadata.GUID == plugin.Metadata.GUID);
                    clPlugins.RemoveAll(i => i.Info.Metadata.GUID == plugin.Metadata.GUID);
                    var comps = Plugin.Instance.GetComponents(inst.GetType()); //和获取对应的BaseUnityPlugin
                    foreach (var c in comps)
                    {
                        if (c != null) UnityEngine.Object.Destroy(c);
                    }

                    foreach(var asm in ModNameMapper.Instance[id]._modAssemblies)
                    {
                        HookModManager.Manager.Unload(asm);
                        CleanUpAllResources(asm.GetName().Name);
                        _hookMethods.TryRemove(asm, out _);
                    }
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                LogError($"Could not unload plugin. ID={id} Exception:{ex}");
                return false;
            }
        }
    }

    partial class ModUnloader
    {
        public static void LogWarning(string message)
        {
            Plugin.LogWarning(message, "ModUnloader");
        }
        public static void LogError(string message)
        {
            Plugin.LogError(message, "ModUnloader");
        }

        public static void LogInfo(string message)
        {
            Plugin.LogInfo(message, "ModUnloader");
        }

        public static void LogDebug(string message)
        {
            Plugin.LogDebug(message, "ModUnloader");
        }

        public static void LogFatal(string message)
        {
            Plugin.LogFatal(message, "ModUnloader");
        }
    }
}
