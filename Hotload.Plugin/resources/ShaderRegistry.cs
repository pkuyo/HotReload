using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ModFirstAid.Plugin.reloader;
using MonoMod.RuntimeDetour;
using RWCustom;
using UnityEngine;

namespace ModFirstAid.Plugin.resources
{
    internal class ShaderRegistry : ResourceRegistry
    {

        internal readonly ConcurrentDictionary<string, string> OwnerMap = new();

        internal readonly ConcurrentDictionary<string, HashSet<string>> ReverseIndex = new();

        public ShaderRegistry() 
        {
            if (Custom.rainWorld.Shaders != null)
            {
                foreach (var key in Custom.rainWorld.Shaders.Keys)
                {
                    OwnerMap.TryAdd(key, GAME_OWNER);
                }
            }
            var dictType = typeof(Dictionary<string, FShader>);

            _ = new Hook(dictType.GetMethod("Add", [typeof(string), typeof(FShader)]), OnAdd);

            var prop = dictType.GetProperty(
                "Item",
                BindingFlags.Instance | BindingFlags.Public,
                binder: null,
                returnType: typeof(FShader),
                types: [typeof(string)],
                modifiers: null);

            _ = new Hook(prop!.GetSetMethod(), OnSetItem);

            ModReloader.LogInfo("[ShaderRegistry] Shader Registry initialized.");
        }

        private void OnAdd(Action<Dictionary<string, FShader>, string, FShader> orig,
            Dictionary<string, FShader> self, string key, FShader value)
        {
            if (self == null || Custom.rainWorld.Shaders == null || !ReferenceEquals(self, Custom.rainWorld.Shaders))
            {
                orig(self, key, value);
                return;
            }
            var ownerId = ResolveCurrentOwnerName();

            if (!OwnerMap.TryGetValue(key, out var existingOwner))
            {
                OwnerMap[key] = ownerId;
                ReverseIndex.GetOrAdd(ownerId, _ => new HashSet<string>()).Add(key);
                orig(self, key, value);
                ModReloader.LogDebug($"[ShaderRegistry] Registering shader '{key}' owned by '{ownerId}'.");
                return;
            }

            if (existingOwner == ownerId)
            {
                self[key] = value;
            }

            // 抛异常
            orig(self, key, value);
        }
        private void OnSetItem(Action<Dictionary<string, FShader>, string, FShader> orig, 
            Dictionary<string, FShader> self, string key, FShader value)
        {
            if (self == null || Custom.rainWorld.Shaders == null || !ReferenceEquals(self, Custom.rainWorld.Shaders))
            {
                orig(self, key, value);
                return;
            }
            var ownerId = ResolveCurrentOwnerName();

            if (!OwnerMap.TryGetValue(key, out var existingOwner))
            {
                OwnerMap[key] = ownerId;
                ReverseIndex.GetOrAdd(ownerId, _ => new HashSet<string>()).Add(key);
                ModReloader.LogDebug($"[ShaderRegistry] Registering atlas '{key}' owned by '{ownerId}'.");
            }

            if (existingOwner != ownerId)
            {
                ModReloader.LogWarning($"[ShaderRegistry] '{ownerId}' is overwriting key '{key}' owned by '{existingOwner}'.");
            }
            orig(self, key, value);
        }



        public override void CleanupByOwner(string ownerId)
        {
            if (string.IsNullOrEmpty(ownerId) || Custom.rainWorld.Shaders == null) return;

            if (ReverseIndex.TryGetValue(ownerId, out var keys))
            {
                foreach (var k in keys.ToArray())
                {
                    if (OwnerMap.TryGetValue(k, out var who) && who == ownerId)
                    {
                        ModReloader.LogDebug($"[ShaderRegistry] Unloading shader '{Custom.rainWorld.Shaders[k].name}' owned by '{ownerId}'.");
                        GameObject.Destroy(Custom.rainWorld.Shaders[k].shader);
                        Custom.rainWorld.Shaders.Remove(k);
                        OwnerMap.TryRemove(k, out _);
                        keys.Remove(k);
                    }
                }
                if (keys.Count == 0) ReverseIndex.TryRemove(ownerId, out _);
            }
        }
    }
}
