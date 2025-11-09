using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HotReload.Patcher;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Permissions;
using System.Threading;
using UnityEngine;
using SecurityAction = System.Security.Permissions.SecurityAction;
#pragma warning disable CS0618
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore CS0618
namespace HotReload.Plugin
{

   

    [BepInPlugin(ModId, Name, Version)]
    public partial class Plugin : BaseUnityPlugin
    {
        public const string ModId = "pkuyo.hotreload";
        public const string Name = "HotReload";
        public const string Version = "0.1.0";  

        private GameObject managerObject;
        private bool isLoaded = false;
        private options.Options options;
        private Dictionary<Assembly, PluginInfo> plugins = new();
 

        private SynchronizationContext ctx;
        private IAssemblyResolver Resolver { get; set; }

        public static Plugin Instance;

        public static bool NeedDebugLog { get; private set; } 

        private void Awake()
        {
            try
            {
                NeedDebugLog = File.Exists(Path.Combine(Application.streamingAssetsPath, "pkuyo.dev"));
                Instance = this;
                ctx = SynchronizationContext.Current;
                managerObject = new GameObject("HotReloadManager");
                HotReloadPatcher.Logger = Logger;
                HotReloadPatcher.Manager.Skiped.Add(typeof(On.AboveCloudsView).Assembly);
                HotReloadPatcher.Manager.Skiped.Add(typeof(AboveCloudsView).Assembly);
                HotReloadPatcher.Manager.OnHook += Manager_OnHook;
                using (new DetourContext(priority: int.MaxValue))
                {
                
                    On.RainWorld.OnModsInit += RainWorld_OnModsInit;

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
                    SerialzationHooks();
                    ResourceHooks();
                }
                options = new options.Options();
                Logger.LogInfo("HotReload plugin initialized.");
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to initialize HotReload plugin: " + ex);
                Debug.LogException(ex);
            }
        }

        private void SyncStart(Action action)
        {
            ctx.Post(_ =>
            {
                try
                {
                    action();
                }
                catch(Exception e)
                {
                    Logger.LogError($"Failed to execute sync action, {e}");
                }
            }, null);

        }

        private void ProtectHooksFromWarp(ILContext il)
        {
            ILCursor c = new(il);
            c.GotoNext(MoveType.After, i => i.MatchCallvirt<Type>("get_Assembly"));
            c.Emit(OpCodes.Dup);
            c.EmitDelegate<Action<Assembly>>((ass) => HotReloadPatcher.Manager.WarpAssembly = ass);
        }
        private void ProtectHooksFromWarp(Action warp)
        {
            HotReloadPatcher.Manager.IsWarping = true;
            try
            {
                warp();
            }
            finally
            {
                HotReloadPatcher.Manager.IsWarping = false;
            }
        }



        private void RainWorld_OnModsInit(On.RainWorld.orig_OnModsInit orig, RainWorld self)
        {
            orig(self);
            if (!isLoaded)
            {
                isLoaded = true;
                try
                {
                    MachineConnector.SetRegisteredOI(ModId, options);
                }
                catch (Exception ex)
                {
                    Logger.LogError("Failed to set up HotReload options: " + ex);
                    Debug.LogException(ex);
                }
            }
        }


        public static void LogInfo(string message)
        {
            Instance.Logger.LogInfo(message);
        }
        public static void LogWarning(string message)
        {
            Instance.Logger.LogWarning(message);
        }
        public static void LogError(string message)
        {
            Instance.Logger.LogError(message);
        }

        public static void LogDebug(string message)
        {
            if (NeedDebugLog)
                Instance.Logger.LogDebug(message);
        }

        public static void LogFatal(string message)
        {
            Instance.Logger.LogFatal(message);
        }
    }
}
