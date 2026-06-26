using BepInEx;
using ModFirstAid.Patcher;
using ModFirstAid.Plugin.capture;
using ModFirstAid.Plugin.reloader;
using ModFirstAid.Plugin.utils;
using ModFirstAid.Plugin.verifier;
using MonoMod;
using System.IO;
using System.Security.Permissions;
using UnityEngine;

#pragma warning disable CS0618
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore CS0618
namespace ModFirstAid.Plugin
{
    [BepInPlugin(ModId, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {

        public static Plugin Instance { get; set; } = null!;

        public static bool NeedDebugLog { get; private set; }

        public void Awake()
        {
            Instance = this;
            NeedDebugLog = File.Exists(Path.Combine(Application.streamingAssetsPath, "pkuyo.dev"));
            HookRegistryPatcher.Logger = Logger;

            _ = ModNameMapper.Instance;
            _ = ModUnloader.Instance;
            _ = ManipulatorVerifier.Instance;

            GlobalTracker.Init();
        }

        public const string ModId = "pkuyo.firstaid";
        public const string Name = "Mod First Aid";
        public const string Version = "0.1.0";


        public static void LogInfo(string message, string? header = null)
        {
            Instance.Logger.LogInfo(message);
        }


        public static void LogWarning(string message, string? header = null)
        {
            message = header is null ? message : $"[{header}\t{message}";
            Instance.Logger.LogWarning(message);
        }
        public static void LogError(string message, string? header = null)
        {
            message = header is null ? message : $"[{header}\t{message}";
            Instance.Logger.LogError(message);
        }

        public static void LogDebug(string message, string? header = null)
        {
            if (NeedDebugLog)
            {
                message = header is null ? message : $"[{header}\t{message}";
                Instance.Logger.LogDebug(message);
            }
        }

        public static void LogFatal(string message, string? header = null)
        {
            message = header is null ? message : $"[{header}\t{message}";
            Instance.Logger.LogFatal(message);
        }
    }
}
