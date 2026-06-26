using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ModFirstAid.Plugin.resources;

namespace ModFirstAid.Plugin.reloader
{
    public partial class ModUnloader
    {

        private readonly List<IResourceRegistry> _registries = new();


        private readonly ConcurrentDictionary<Assembly, HashSet<MethodBase>> _hookMethods = new();


        private void ResourceRegistry()
        {
            _registries.Add(AtlasRegistry.Instance);
            _registries.Add(ShaderRegistry.Instance);
        }

        public bool IsHookMethod(MethodBase? method)
        {
            if (method is null) return false;
            return _hookMethods.Values.Any(set => set.Contains(method));
        }


        private void Manager_OnHook(Assembly owner, MethodBase from, MethodBase to, object target)
        {
            _hookMethods.GetOrAdd(owner, _ => new()).Add(to);
        }

        private void CleanUpAllResources(string id)
        {
            LogInfo($"Cleaning up resources for owner '{id}'...");
            foreach (var guardian in _registries)
            {
                guardian.CleanupByOwner(id);
            }
        }
    }
}
