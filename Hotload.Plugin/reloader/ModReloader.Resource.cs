using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ModFirstAid.Plugin.resources;

namespace ModFirstAid.Plugin.reloader
{
    public partial class ModReloader
    {

        private readonly List<ResourceRegistry> _registries = new();


        private readonly ConcurrentDictionary<Assembly, HashSet<MethodBase>> _hookMethods = new();

        internal ExtEnumRegistry ExtEnumRegistry { get; private set; } = null!;

        private void ResourceRegistry()
        {
            _registries.Add(new AtlasRegistry());
            _registries.Add(new ShaderRegistry());
            _registries.Add(ExtEnumRegistry = new ExtEnumRegistry());
        }

        public bool IsHookMethod(MethodBase method)
        {
            return _hookMethods.Values.Any(set => set.Contains(method));
        }


        private void Manager_OnHook(Assembly owner, MethodBase from, MethodBase to, object target)
        {
            _hookMethods.GetOrAdd(owner, _ => new()).Add(to);
        }

        private void CleanUpAllResources(string id)
        {
            LogInfo($"[HotReload] Cleaning up resources for owner '{id}'...");
            foreach (var guardian in _registries)
            {
                guardian.CleanupByOwner(id);
            }
        }
    }
}
