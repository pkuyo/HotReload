using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace ModFirstAid.Plugin.reloader
{
    public partial class ModReloader
    {
        private TaskCompletionSource<bool>? _applyPluginTask;


        private void NoRestartApplyHooks()
        {
            On.ModManager.ModApplyer.ApplyModsThread += ModApplyer_ApplyModsThread;
        }

        private void ModApplyer_ApplyModsThread(On.ModManager.ModApplyer.orig_ApplyModsThread orig, ModManager.ModApplyer self)
        {
            LogInfo("Attempting to apply mods without restart...");
            try
            {
                var selfMod = ModManager.ActiveMods.FirstOrDefault(i => i.id == Plugin.ModId);
                if (selfMod != null)
                {
                    var index = ModManager.InstalledMods.IndexOf(selfMod);
                    if (self.pendingEnabled[index] != ModManager.InstalledMods[index].enabled)
                    {
                        orig(self);
                        return;
                    }
                }
                _applyPluginTask = new TaskCompletionSource<bool>();
                var pendingLoad = new List<string>();
                for (int i = 0; i < ModManager.InstalledMods.Count; i++)
                {
                    if (self.pendingEnabled[i] != ModManager.InstalledMods[i].enabled
                        && !ModManager.InstalledMods[i].DLCMissing && ModManager.InstalledMods[i].hasDLL)
                    {
                        var mod = ModManager.InstalledMods[i];

                        try
                        {
                            if (self.pendingEnabled[i] == false)
                            {
                                LogInfo("Unloading mod without restart: " + mod.id);
                                SyncStart(() => UnloadPlugin(mod, out _));
                            }
                            else
                            {
                                LogInfo("Applying mod without restart: " + mod.id);


                                var folder = mod.TargetedPath + "/plugins";
                                if (!Directory.Exists(folder))
                                    folder = mod.NewestPath + "/plugins";
                                if (!Directory.Exists(folder))
                                    folder = mod.path + "/plugins";
                                foreach (var file in new DirectoryInfo(folder).GetFiles("*.dll"))
                                {
                                    pendingLoad.Add(file.FullName);
                                }
                            }

                        }
                        catch (Exception e)
                        {
                            LogError("Failed to hot-reload mod " + mod.id + " : " + e);
                        }
                    }
                }

                SyncStart(() =>
                {
                    try
                    {
                        ExtEnumRegistry.CleanupByOwner(SimpleAssemblyNameMap.TryGetValue("SlugBase", out var fullName) 
                            ? new AssemblyName(fullName).Name
                            : "SlugBase");

                        LoadPlugins(pendingLoad);
                    }
                    finally
                    {
                        _applyPluginTask.SetResult(true);
                    }
                });
                _applyPluginTask.Task.GetAwaiter().GetResult();
                orig(self);
                self.requiresRestart = false;

            }

            catch (Exception e)
            {
                LogFatal("Failed to apply mods without restart: " + e);
                self.requiresRestart = true;
            }
        }
    }
}
