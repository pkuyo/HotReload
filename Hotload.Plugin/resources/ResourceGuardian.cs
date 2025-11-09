using BepInEx;
using BepInEx.Bootstrap;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace HotReload.Plugin.resources
{
    internal abstract class ResourceGuardian
    {
        protected static readonly string[] SystemAsmPrefixes = [
           "BepInEx", "mscorlib", "System", "UnityEngine", "Unity.", "netstandard", "Mono.", "MonoMod",
        ];

        protected const string GAME_OWNER = "<GAME>";



        protected static string ResolveCurrentOwnerName(HashSet<MethodBase> methods = null, int depth = 2)
        {
            var st = new StackTrace(skipFrames: depth, fNeedFileInfo: false);
            for (int i = 0; i < st.FrameCount; i++)
            {
                var mi = st.GetFrame(i)?.GetMethod();
                if (Plugin.Instance.IsHookMethod(mi) || (methods?.Contains(mi) ?? false)) continue;
                var asm = mi?.Module?.Assembly;
                if (asm == null) continue;

                var an = asm.GetName().Name;

                if (IsSystemAssemblyName(an)) continue;

                if (an.StartsWith("Assembly-CSharp"))
                    return GAME_OWNER;
                return an;
            }

            return GAME_OWNER;
        }

        private static bool IsSystemAssemblyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            foreach (var p in SystemAsmPrefixes)
                if (name.StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }
        public abstract void CleanupByOwner(string ownerName);
    }
}
