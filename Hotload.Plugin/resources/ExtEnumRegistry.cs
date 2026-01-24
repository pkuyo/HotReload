using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using ModFirstAid.Plugin.reloader;

namespace ModFirstAid.Plugin.resources
{
    internal class ExtEnumRegistry : ResourceRegistry
    {

        internal readonly ConcurrentDictionary<Type, ConcurrentDictionary<string, string>> OwnerMap = new();

        internal readonly ConcurrentDictionary<Type, ConcurrentDictionary<string, HashSet<string>>> ReverseIndex = new();


        private volatile int RemoveProgress;

        public ExtEnumRegistry()
        {
            On.ExtEnumType.AddEntry += ExtEnumType_AddEntry;
            On.ExtEnumType.RemoveEntry += ExtEnumType_RemoveEntry;
            ModReloader.LogInfo("[ExtEnumRegistry] ExtEnum Registry initialized.");
        }

        private void ExtEnumType_RemoveEntry(On.ExtEnumType.orig_RemoveEntry orig, ExtEnumType self, string name)
        {
            orig(self, name);
            var pair = ExtEnumBase.valueDictionary.FirstOrDefault(i => i.Value == self);
            if (pair.Key == null)
            {
                ModReloader.LogWarning($"[ExtEnumRegistry] Can't find owner type for ExtEnumType:{name}.");
                return;
            }
            var type = pair.Key;
            var dic = OwnerMap.GetOrAdd(type, (_) => new());
            if (!dic.ContainsKey(name))
            {
                ModReloader.LogWarning($"[ExtEnumRegistry] Can't find owner for ExtEnum<{type.Name}>:{name}.");
                return;
            }
            var nowOwnerId = ResolveCurrentOwnerName(depth: 5);
            var ownerId = dic[name];
            if (nowOwnerId == ownerId || RemoveProgress > 0)
            {
                dic.TryRemove(name, out _);

                if (ReverseIndex.TryGetValue(type, out var dic2) && dic2.TryGetValue(ownerId, out var set))
                {
                    set.Remove(name);
                }
                ModReloader.LogDebug($"[ExtEnumRegistry] UnRegistering ExtEnum<{type.Name}> '{name}' owned by '{ownerId}'.");
            }
            else
            {
                ModReloader.LogWarning($"[ExtEnumRegistry] '{nowOwnerId}' is removing {type.Name} value '{name}' owned by '{ownerId}'.");
            }
        }

        private void ExtEnumType_AddEntry(On.ExtEnumType.orig_AddEntry orig, ExtEnumType self, string name)
        {
            orig(self, name);
            var pair = ExtEnumBase.valueDictionary.FirstOrDefault(i => i.Value == self);
            if(pair.Key == null)
            {
                ModReloader.LogWarning($"[ExtEnumRegistry] Can't find owner type for ExtEnumType:{name}.");
                return;
            }
            var type = pair.Key;
            var dic = OwnerMap.GetOrAdd(type, (_) => new());
            if(dic.ContainsKey(name))
            {
                return;
            }
            var ownerId = ResolveCurrentOwnerName(depth: 5);
            dic.TryAdd(name, ownerId);
            ReverseIndex.GetOrAdd(type, (_) => new()).GetOrAdd(ownerId, (_) => new()).Add(name);
            ModReloader.LogDebug($"[ExtEnumRegistry]  Registering ExtEnum<{type.Name}> '{name}' owned by '{ownerId}'.");
        }

        public override void CleanupByOwner(string ownerId)
        {
            RemoveProgress++;
            try
            {
                foreach (var dic in ReverseIndex.ToDictionary(i => i.Key))
                {
                    if (dic.Value.Value.TryGetValue(ownerId, out var set))
                    {
                        foreach (var key in set.ToArray())
                        {
                            ExtEnumBase.valueDictionary[dic.Key].RemoveEntry(key);
                        }
                    }
                }
            }
            finally
            {
                RemoveProgress--;
            }
        }
    }
}
