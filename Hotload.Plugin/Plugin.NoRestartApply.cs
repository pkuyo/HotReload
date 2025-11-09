using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HotReload.Plugin
{
    public partial class Plugin
    {
        AutoResetEvent applyPluginEvent;


        private void NoRestartApplyHooks()
        {
            On.ModManager.ModApplyer.ApplyModsThread += ModApplyer_ApplyModsThread;
        }

        private void ModApplyer_ApplyModsThread(On.ModManager.ModApplyer.orig_ApplyModsThread orig, ModManager.ModApplyer self)
        {
            Logger.LogInfo("Attempting to apply mods without restart...");
            try
            {
                var selfMod = ModManager.ActiveMods.FirstOrDefault(i => i.id == ModId);
                if (selfMod != null)
                {
                    var index = ModManager.InstalledMods.IndexOf(selfMod);
                    if (self.pendingEnabled[index] != ModManager.InstalledMods[index].enabled)
                    {
                        orig(self);
                        return;
                    }
                }
                applyPluginEvent = new AutoResetEvent(false);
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
                                Logger.LogInfo("Unloading mod without restart: " + mod.id);
                                SyncStart(() => UnloadPlugin(mod, out _));
                            }
                            else
                            {
                                Logger.LogInfo("Applying mod without restart: " + mod.id);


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
                            Logger.LogError("Failed to hot-reload mod " + mod.id + " : " + e);
                        }
                    }
                }

                SyncStart(() =>
                {
                    try
                    {
                        if(simpleAssmeblyNameMap.TryGetValue("SlugBase", out var fullName))
                            ExtEnumGuardian.CleanupByOwner(new AssemblyName(fullName).Name);
                        else
                            ExtEnumGuardian.CleanupByOwner("SlugBase");
                        LoadPlugins(pendingLoad);
                    }
                    finally
                    {
                        applyPluginEvent.Set();
                    }
                });
                applyPluginEvent.WaitOne();
                orig(self);
                self.requiresRestart = false;

            }

            catch (Exception e)
            {
                Logger.LogFatal("Failed to apply mods without restart: " + e);
                self.requiresRestart = true;
            }
            finally
            {
                applyPluginEvent?.Dispose();
            }
        }
    }
}
