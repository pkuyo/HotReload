using HotReload.Patcher;
using HotReload.Plugin.resources;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace HotReload.Plugin
{
    public partial class Plugin
    {

        private List<ResourceGuardian> guardians = new();

        internal ExtEnumGuardian ExtEnumGuardian { get; private set; }

        private ConcurrentDictionary<Assembly, HashSet<MethodBase>> hookMethods = new();
        private void ResourceHooks()
        {
            guardians.Add(new AtlasGuardian());
            guardians.Add(new ShaderGuardian());
            guardians.Add(ExtEnumGuardian = new ExtEnumGuardian());
        }

        public bool IsHookMethod(MethodBase method)
        {
            return hookMethods.Values.Any(set => set.Contains(method));
        }


        private void Manager_OnHook(Assembly owner, MethodBase from, MethodBase to, object target)
        {
            hookMethods.GetOrAdd(owner, _ => new()).Add(to);
        }

        private void CleanUpAllResources(string id)
        {
            Logger.LogInfo($"[HotReload] Cleaning up resources for owner '{id}'...");
            foreach (var guardian in guardians)
            {
                guardian.CleanupByOwner(id);
            }
        }
    }
}
