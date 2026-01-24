using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using ModFirstAid.Plugin.reloader;
using UnityEngine;

namespace ModFirstAid.Plugin.resources
{
    internal class AtlasRegistry : ResourceRegistry
    {

        internal readonly ConcurrentDictionary<string, string> OwnerMap = new();
        
        internal readonly ConcurrentDictionary<string, HashSet<string>> ReverseIndex = new();

        private volatile int RemoveProgress;

        private readonly FAtlasManager fakeManager = (FAtlasManager)FormatterServices.GetUninitializedObject(typeof(FAtlasManager));

        private readonly HashSet<MethodBase> originMethods;



        public AtlasRegistry()
        {
       
            originMethods = 
                [
                    MethodInfo(fakeManager.LoadAtlas),
                    MethodInfo(fakeManager.UnloadAtlas),
                    MethodInfo(fakeManager.LoadImage),
                    MethodInfo(fakeManager.UnloadImage),
                    MethodInfo(fakeManager.LoadAtlasFromAddress),
                    MethodInfo((Func<string, Texture, bool, FAtlas>)fakeManager.LoadAtlasFromTexture),
                    MethodInfo((Func<string, string, Texture, bool, FAtlas>)fakeManager.LoadAtlasFromTexture),
                    MethodInfo(fakeManager.AddAtlas),
                ];
            On.FAtlasManager.ActuallyLoadAtlasOrImage += FAtlasManager_ActuallyLoadAtlasOrImage;
            On.FAtlasManager.ActuallyLoadAtlasOrImageFromAddress += FAtlasManager_ActuallyLoadAtlasOrImageFromAddress;
            On.FAtlasManager.ActuallyUnloadAtlasOrImage += FAtlasManager_ActuallyUnloadAtlasOrImage;

            ModReloader.LogInfo("[AtlasRegistry] Atlas Registry initialized.");

            MethodInfo MethodInfo(Delegate a)
            {
                return a.Method;
            }
        }

        private void FAtlasManager_ActuallyUnloadAtlasOrImage(On.FAtlasManager.orig_ActuallyUnloadAtlasOrImage orig, FAtlasManager self, string name)
        {
            var ownerId = ResolveCurrentOwnerName(originMethods);
            if(name != "Atlases/fontAtlas" && name != "Atlases/displayFontAtlas" && OwnerMap.TryGetValue(name, out var existingOwner))
            {
                if (existingOwner != ownerId && RemoveProgress == 0)
                {
                    ModReloader.LogWarning($"[AtlasRegistry] Atlas unload mismatch: atlas '{name}' is owned by '{existingOwner}', but '{ownerId}' is trying to unload it.");
                }
                ModReloader.LogDebug($"[AtlasRegistry] Unloading atlas '{name}' owned by '{existingOwner}'.");
                OwnerMap.TryRemove(name, out _);
                if (ReverseIndex.TryGetValue(ownerId, out var set))
                {
                    set.Remove(name);
                    if (set.Count == 0)
                    {
                        ReverseIndex.TryRemove(ownerId, out _);
                    }
                }
            }
            orig(self, name);
        }

        private FAtlas FAtlasManager_ActuallyLoadAtlasOrImageFromAddress(On.FAtlasManager.orig_ActuallyLoadAtlasOrImageFromAddress orig, FAtlasManager self, string name, string imagePath, string dataPath, string address)
        {
            var has = Futile.atlasManager.DoesContainAtlas(name);
            var re = orig(self, name, imagePath, dataPath, address);
            if(!has)
                RegisterAtlas(name);
            return re;
        }

        private FAtlas FAtlasManager_ActuallyLoadAtlasOrImage(On.FAtlasManager.orig_ActuallyLoadAtlasOrImage orig, FAtlasManager self, string name, string imagePath, string dataPath)
        {
            var has = Futile.atlasManager.DoesContainAtlas(name);
            var re = orig(self, name, imagePath, dataPath);
            if (!has)
                RegisterAtlas(name);
            return re;
        }

        private void RegisterAtlas(string atlasName)
        {
            if (atlasName == "Atlases/fontAtlas" || atlasName == "Atlases/displayFontAtlas")
                return;
            var ownerId = ResolveCurrentOwnerName(originMethods);
            if (!OwnerMap.ContainsKey(atlasName))
            {
                ModReloader.LogDebug($"[AtlasRegistry] Registering atlas '{atlasName}' owned by '{ownerId}'.");
                OwnerMap[atlasName] = ownerId;
                var set = ReverseIndex.GetOrAdd(ownerId, _ => new());
                set.Add(atlasName);
            }
        }

        public override void CleanupByOwner(string ownerId)
        {
            RemoveProgress++;
            try
            {
                if (ReverseIndex.TryGetValue(ownerId, out var set))
                {
                    foreach (var atlasName in set.ToArray())
                    {
                        Futile.atlasManager.UnloadAtlas(atlasName);
                    }
                    ReverseIndex.TryRemove(ownerId, out _);
                }
            }
            finally
            {
                RemoveProgress--;
            }
        }

    }
}
