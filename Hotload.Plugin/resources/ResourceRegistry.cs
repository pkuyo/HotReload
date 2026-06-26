using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using ModFirstAid.Plugin.reloader;
using ModFirstAid.Plugin.utils;

namespace ModFirstAid.Plugin.resources
{

    internal interface IResourceRegistry
    {
        void CleanupByOwner(string ownerAssemblyName);
    }

    internal abstract class ResourceRegistry<T> : IResourceRegistry where T : ResourceRegistry<T>, new()
    {
 

        protected const string GAME_OWNER = "<GAME>";

        private static Lazy<T> _instance = new Lazy<T>(() => new T());

        public static T Instance => _instance.Value;


        protected static string ResolveCurrentOwnerAssemblyName(HashSet<MethodBase>? methods = null, int depth = 2)
        {
            var st = new StackTrace(skipFrames: depth, fNeedFileInfo: false);
            for (int i = 0; i < st.FrameCount; i++)
            {
                var mi = st.GetFrame(i)?.GetMethod();
                if (mi is null || ModUnloader.Instance.IsHookMethod(mi) || (methods?.Contains(mi) ?? false)) continue;
                var asm = mi?.Module?.Assembly;

                if (asm == null) 
                    continue;

                var an = asm.GetName().Name;

                if (Utils.IsSystemOrTrampolineAssemblyName(an)) 
                    continue;

                if (Utils.IsGameAssemblyName(an))
                    return GAME_OWNER;
                return an;
            }

            return GAME_OWNER;
        }


        public abstract void CleanupByOwner(string ownerAssemblyName);
    }
}
