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
using RWCustom;

namespace ModFirstAid.Plugin.utils
{
    internal static class Utils
    {

        public static readonly string[] SystemAsmPrefixes = [
            "BepInEx", "mscorlib", "System", "UnityEngine", "Unity.", "netstandard", "Mono.", "MonoMod",
        ];


        public static bool IsSystemOrTrampolineAssemblyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            foreach (var p in SystemAsmPrefixes)
                if (name.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool IsGameAssemblyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            if (name.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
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

        public static void DisableMod(this ModManager.Mod mod)
        {
            Custom.rainWorld.options.enabledMods.Remove(mod.id);
            Custom.rainWorld.options.Save();
        }

        public static void DisableMod(string id)
        {
            Custom.rainWorld.options.enabledMods.Remove(id);
            Custom.rainWorld.options.Save();
        }
    }
}
