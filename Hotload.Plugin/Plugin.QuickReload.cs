using BepInEx.Bootstrap;
using DevInterface;
using Menu;
using RWCustom;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace HotReload.Plugin
{
    internal class PluginLoadingMethodInfo
    {
        public Assembly Assembly { get; set; }

        public string Name { get; set; } = "<Unknown>";
        public On.RainWorld.hook_PreModsInit PreModsInit { get; set; }
        public On.RainWorld.hook_OnModsInit OnModsInit { get; set; }
        public On.RainWorld.hook_PostModsInit PostModsInit { get; set; }
        public On.RainWorld.hook_LoadResources LoadResources { get; set; }
        public On.RainWorld.hook_LoadModResources LoadModResources { get; set; }

    }

    public partial class Plugin
    {
        private List<PluginLoadingMethodInfo> methodInfos = new();
        private HashSet<PluginLoadingMethodInfo> errMethodInfos = new();

        private static readonly MethodInfo onModsInit = typeof(RainWorld).GetMethod(nameof(RainWorld.OnModsInit), BindingFlags.Instance | BindingFlags.Public);
        private static readonly MethodInfo preModsInit = typeof(RainWorld).GetMethod(nameof(RainWorld.PreModsInit), BindingFlags.Instance | BindingFlags.Public);
        private static readonly MethodInfo postModsInit = typeof(RainWorld).GetMethod(nameof(RainWorld.PostModsInit), BindingFlags.Instance | BindingFlags.Public);

        private static readonly MethodInfo loadResources = typeof(RainWorld).GetMethod(nameof(RainWorld.LoadResources), BindingFlags.Instance | BindingFlags.Public);
        private static readonly MethodInfo loadModResources = typeof(RainWorld).GetMethod(nameof(RainWorld.LoadModResources), BindingFlags.Instance | BindingFlags.Public);
 
        internal void QuickReload_OnHook(MethodBase from, MethodBase to, object owner)
        {
            try
            {
                if (from == onModsInit || from == preModsInit || from == postModsInit)
                {
                    var methodInfo = methodInfos.FirstOrDefault(i => i.Assembly == to.Module.Assembly);
                    if (methodInfo == null)
                    {
                        methodInfo = new PluginLoadingMethodInfo()
                        {
                            Assembly = to.Module.Assembly,
                        };
                        methodInfos.Add(methodInfo);
                    }
                    if (from == onModsInit)
                    {
                        try
                        {
                            methodInfo.OnModsInit = (On.RainWorld.hook_OnModsInit)Delegate.CreateDelegate(
                            typeof(On.RainWorld.hook_OnModsInit), owner, (MethodInfo)to);
                            Logger.LogInfo($"Registered OnModsInit for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            Logger.LogError($"Error registering OnModsInit for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                    else if (from == preModsInit)
                    {
                        try
                        {
                            methodInfo.PreModsInit = (On.RainWorld.hook_PreModsInit)Delegate.CreateDelegate(
                                typeof(On.RainWorld.hook_PreModsInit), owner, (MethodInfo)to);
                            Logger.LogInfo($"Registered PreModsInit for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            Logger.LogError($"Error registering PreModsInit for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                    else if (from == postModsInit)
                    {
                        try
                        {
                            methodInfo.PostModsInit = (On.RainWorld.hook_PostModsInit)Delegate.CreateDelegate(
                                typeof(On.RainWorld.hook_PostModsInit), owner, (MethodInfo)to);
                            Logger.LogInfo($"Registered PostModsInit for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            Logger.LogError($"Error registering PostModsInit for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                    else if(from == loadResources)
                    {
                        try
                        {
                            methodInfo.LoadResources = (On.RainWorld.hook_LoadResources)Delegate.CreateDelegate(
                                typeof(On.RainWorld.hook_LoadResources), owner, (MethodInfo)to);
                            Logger.LogInfo($"Registered LoadResources for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            Logger.LogError($"Error registering LoadResources for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                    else if (from == loadModResources)
                    {
                        try
                        {
                            methodInfo.LoadModResources = (On.RainWorld.hook_LoadModResources)Delegate.CreateDelegate(
                                typeof(On.RainWorld.hook_LoadModResources), owner, (MethodInfo)to);
                            Logger.LogInfo($"Registered LoadModResources for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            Logger.LogError($"Error registering LoadModResources for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.LogError($"Error in OnHook: {e}");
            }
        }
        internal void QuickInvokeInitFunctions()
        {
            plugins.Clear();
            foreach (var info in Chainloader.PluginInfos)
            {
                plugins[info.Value.GetType().Module.Assembly] = info.Value;
            }
            foreach (var methodInfo in methodInfos)
            {
                if (plugins.TryGetValue(methodInfo.Assembly, out var plugin))
                {
                    methodInfo.Name = plugin.Metadata.Name;
                }
                try
                {
                    methodInfo.PreModsInit?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!errMethodInfos.Contains(methodInfo))
                    {
                        Logger.LogError($"Error invoking PreModsInit for plugin {methodInfo.Name}: {e}");
                        errMethodInfos.Add(methodInfo);
                    }
                }
            }
            foreach (var methodInfo in methodInfos.Where(i => !errMethodInfos.Contains(i)))
            {
                try
                {
                    methodInfo.OnModsInit?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!errMethodInfos.Contains(methodInfo))
                    {
                        Logger.LogError($"Error invoking OnModsInit for plugin {methodInfo.Name}: {e}");
                        errMethodInfos.Add(methodInfo);
                    }
                }
            }
            foreach (var method in methodInfos.Where(i => !errMethodInfos.Contains(i)))
            {
                try
                {
                    method.PostModsInit?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!errMethodInfos.Contains(method))
                    {
                        Logger.LogError($"Error invoking PostModsInit for plugin {method.Name}: {e}");
                        errMethodInfos.Add(method);
                    }
                }
            }
            foreach (var methodInfo in methodInfos.Where(i => !errMethodInfos.Contains(i)))
            {
                try
                {
                    methodInfo.LoadResources?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!errMethodInfos.Contains(methodInfo))
                    {
                        Logger.LogError($"Error invoking LoadResources for plugin {methodInfo.Name}: {e}");
                        errMethodInfos.Add(methodInfo);
                    }
                }
            }
            foreach (var methodInfo in methodInfos.Where(i => !errMethodInfos.Contains(i)))
            {
                try
                {
                    methodInfo.LoadModResources?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!errMethodInfos.Contains(methodInfo))
                    {
                        Logger.LogError($"Error invoking LoadModResources for plugin {methodInfo.Name}: {e}");
                        errMethodInfos.Add(methodInfo);
                    }
                }
            }
            if (errMethodInfos.Count > 0 && Custom.rainWorld.processManager.currentMainLoop is Menu.Menu menu)
            {
                var str = string.Join(", ", errMethodInfos.Select(i => i.Name));
                LogFatal($"Reload failed: {str}");
                menu.pages[0].subObjects.Add(new DialogBoxNotify(menu, menu.pages[0], "Reload failed: " + str, "RESTART", new Vector2(Custom.rainWorld.options.ScreenSize.x / 2f - 240f + (1366f - Custom.rainWorld.options.ScreenSize.x) / 2f, 224f), new Vector2(480f, 320f)));
            }
            methodInfos.Clear();
            errMethodInfos.Clear();
        }

        private void FakeMethod(RainWorld self) { }
    }
}
