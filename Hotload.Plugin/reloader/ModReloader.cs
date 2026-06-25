using BepInEx;
using ModFirstAid.Patcher;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using MonoWeaver.Cecil;
using MonoWeaver.Patterns;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Permissions;
using System.Threading;
using UnityEngine;

namespace ModFirstAid.Plugin.reloader
{

   

    public partial class ModReloader
    {

        private readonly GameObject _managerObject;
        private readonly Dictionary<Assembly, PluginInfo> _plugins = new();
 

        private readonly SynchronizationContext _ctx;

        private readonly static Lazy<ModReloader> _instance = new Lazy<ModReloader>(() => new ModReloader());

        public static ModReloader Instance => _instance.Value;

        private IAssemblyResolver? Resolver { get; set; }

        private ModReloader()
        {
            _ctx = SynchronizationContext.Current;
            _managerObject = Plugin.Instance.gameObject;
            ResourceRegistry();

            try
            {
                HookRegistryPatcher.Manager.Skipped.Add(typeof(On.AboveCloudsView).Assembly);
                HookRegistryPatcher.Manager.Skipped.Add(typeof(AboveCloudsView).Assembly);
                HookRegistryPatcher.Manager.OnHook += Manager_OnHook;
                using (new DetourContext(priority: int.MaxValue))
                {
                    On.ModManager.WrapModsInit += (orig) => ProtectHooksFromWarp(() => orig());
                    On.ModManager.WrapPreModsInit += (orig) => ProtectHooksFromWarp(() => orig());
                    On.ModManager.WrapPreModsDisabledEnabled += (orig) => ProtectHooksFromWarp(() => orig());
                    On.ModManager.WrapPostModsInit += (orig) => ProtectHooksFromWarp(() => orig());
                    On.ModManager.WrapOnModsDisabled += (orig) => ProtectHooksFromWarp(() => orig());

                    IL.ModManager.WrapModsInit += ProtectHooksFromWarp;
                    IL.ModManager.WrapPreModsInit += ProtectHooksFromWarp;
                    IL.ModManager.WrapPreModsDisabledEnabled += ProtectHooksFromWarp;
                    IL.ModManager.WrapPostModsInit += ProtectHooksFromWarp;
                    IL.ModManager.WrapOnModsDisabled += ProtectHooksFromWarp;

                    NoRestartApplyHooks();
                    SerializationHooks();
                }
                LogInfo("HotReload plugin initialized.");
            }
            catch (Exception ex)
            {
                LogError("Failed to initialize HotReload plugin: " + ex);
                Debug.LogException(ex);
            }
        }

        private void SyncStart(Action action)
        {
            _ctx.Post(_ =>
            {
                try
                {
                    action();
                }
                catch(Exception e)
                {
                    LogError($"Failed to execute sync action, {e}");
                }
            }, null);

        }

        private void ProtectHooksFromWarp(ILContext il)
        {
            il.Method.Match(Cil.Value(() => P.Any<Type>("type").Assembly)).Single()
                .Observe(static ass => HookRegistryPatcher.Manager.WarpAssembly = ass);
        }
        private void ProtectHooksFromWarp(Action warp)
        {
            HookRegistryPatcher.Manager.IsWarping = true;
            try
            {
                warp();
            }
            finally
            {
                HookRegistryPatcher.Manager.IsWarping = false;
            }
        }
        public static void LogWarning(string message)
        {
            Plugin.LogWarning(message, "ModReloader");
        }
        public static void LogError(string message)
        {
            Plugin.LogError(message, "ModReloader");
        }

        public static void LogInfo(string message)
        {
            Plugin.LogInfo(message, "ModReloader");
        }

        public static void LogDebug(string message)
        {
            Plugin.LogDebug(message, "ModReloader");
        }

        public static void LogFatal(string message)
        {
            Plugin.LogFatal(message, "ModReloader");
        }

    }
}
