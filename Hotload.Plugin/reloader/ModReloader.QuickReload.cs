using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using Menu;
using RWCustom;
using UnityEngine;

namespace ModFirstAid.Plugin.reloader
{
    internal class PluginLoadingMethodInfo
    {
        public string Name { get; set; } = "<Unknown>";

        public Assembly Assembly { get; set; } = Assembly.GetExecutingAssembly();

        public On.RainWorld.hook_PreModsInit? PreModsInit { get; set; }
        public On.RainWorld.hook_OnModsInit? OnModsInit { get; set; }
        public On.RainWorld.hook_PostModsInit? PostModsInit { get; set; }
        public On.RainWorld.hook_LoadResources? LoadResources { get; set; }
        public On.RainWorld.hook_LoadModResources? LoadModResources { get; set; }

    }

    public partial class ModReloader
    {
        private readonly List<PluginLoadingMethodInfo> _methodInfos = new();
        private readonly HashSet<PluginLoadingMethodInfo> _errMethodInfos = new();

        private static readonly MethodInfo OnModsInit = typeof(RainWorld).GetMethod(nameof(RainWorld.OnModsInit), BindingFlags.Instance | BindingFlags.Public)!;
        private static readonly MethodInfo PreModsInit = typeof(RainWorld).GetMethod(nameof(RainWorld.PreModsInit), BindingFlags.Instance | BindingFlags.Public)!;
        private static readonly MethodInfo PostModsInit = typeof(RainWorld).GetMethod(nameof(RainWorld.PostModsInit), BindingFlags.Instance | BindingFlags.Public)!;

        private static readonly MethodInfo LoadResources = typeof(RainWorld).GetMethod(nameof(RainWorld.LoadResources), BindingFlags.Instance | BindingFlags.Public)!;
        private static readonly MethodInfo LoadModResources = typeof(RainWorld).GetMethod(nameof(RainWorld.LoadModResources), BindingFlags.Instance | BindingFlags.Public)!;
 
        internal void QuickReload_OnHook(MethodBase from, MethodBase to, object owner)
        {
            try
            {
                if (from == OnModsInit || from == PreModsInit || from == PostModsInit)
                {
                    var methodInfo = _methodInfos.FirstOrDefault(i => i.Assembly == to.Module.Assembly);
                    if (methodInfo == null)
                    {
                        methodInfo = new PluginLoadingMethodInfo()
                        {
                            Assembly = to.Module.Assembly,
                        };
                        _methodInfos.Add(methodInfo);
                    }
                    if (from == OnModsInit)
                    {
                        try
                        {
                            methodInfo.OnModsInit = (On.RainWorld.hook_OnModsInit)Delegate.CreateDelegate(
                            typeof(On.RainWorld.hook_OnModsInit), owner, (MethodInfo)to);
                            LogInfo($"Registered OnModsInit for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            LogError($"Error registering OnModsInit for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                    else if (from == PreModsInit)
                    {
                        try
                        {
                            methodInfo.PreModsInit = (On.RainWorld.hook_PreModsInit)Delegate.CreateDelegate(
                                typeof(On.RainWorld.hook_PreModsInit), owner, (MethodInfo)to);
                            LogInfo($"Registered PreModsInit for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            LogError($"Error registering PreModsInit for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                    else if (from == PostModsInit)
                    {
                        try
                        {
                            methodInfo.PostModsInit = (On.RainWorld.hook_PostModsInit)Delegate.CreateDelegate(
                                typeof(On.RainWorld.hook_PostModsInit), owner, (MethodInfo)to);
                            LogInfo($"Registered PostModsInit for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            LogError($"Error registering PostModsInit for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                    else if(from == LoadResources)
                    {
                        try
                        {
                            methodInfo.LoadResources = (On.RainWorld.hook_LoadResources)Delegate.CreateDelegate(
                                typeof(On.RainWorld.hook_LoadResources), owner, (MethodInfo)to);
                            LogInfo($"Registered LoadResources for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            LogError($"Error registering LoadResources for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                    else if (from == LoadModResources)
                    {
                        try
                        {
                            methodInfo.LoadModResources = (On.RainWorld.hook_LoadModResources)Delegate.CreateDelegate(
                                typeof(On.RainWorld.hook_LoadModResources), owner, (MethodInfo)to);
                            LogInfo($"Registered LoadModResources for assembly {to.Module.Assembly.FullName}");
                        }
                        catch (Exception e)
                        {
                            LogError($"Error registering LoadModResources for assembly {to.Module.Assembly.FullName}: {e}");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                LogError($"Error in OnHook: {e}");
            }
        }
        internal void QuickInvokeInitFunctions()
        {
            _plugins.Clear();
            foreach (var info in Chainloader.PluginInfos)
            {
                _plugins[info.Value.GetType().Module.Assembly] = info.Value;
            }
            foreach (var methodInfo in _methodInfos)
            {
                if (_plugins.TryGetValue(methodInfo.Assembly, out var plugin))
                {
                    methodInfo.Name = plugin.Metadata.Name;
                }
                try
                {
                    methodInfo.PreModsInit?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!_errMethodInfos.Contains(methodInfo))
                    {
                        LogError($"Error invoking PreModsInit for plugin {methodInfo.Name}: {e}");
                        _errMethodInfos.Add(methodInfo);
                    }
                }
            }
            foreach (var methodInfo in _methodInfos.Where(i => !_errMethodInfos.Contains(i)))
            {
                try
                {
                    methodInfo.OnModsInit?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!_errMethodInfos.Contains(methodInfo))
                    {
                        LogError($"Error invoking OnModsInit for plugin {methodInfo.Name}: {e}");
                        _errMethodInfos.Add(methodInfo);
                    }
                }
            }
            foreach (var method in _methodInfos.Where(i => !_errMethodInfos.Contains(i)))
            {
                try
                {
                    method.PostModsInit?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!_errMethodInfos.Contains(method))
                    {
                        LogError($"Error invoking PostModsInit for plugin {method.Name}: {e}");
                        _errMethodInfos.Add(method);
                    }
                }
            }
            foreach (var methodInfo in _methodInfos.Where(i => !_errMethodInfos.Contains(i)))
            {
                try
                {
                    methodInfo.LoadResources?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!_errMethodInfos.Contains(methodInfo))
                    {
                        LogError($"Error invoking LoadResources for plugin {methodInfo.Name}: {e}");
                        _errMethodInfos.Add(methodInfo);
                    }
                }
            }
            foreach (var methodInfo in _methodInfos.Where(i => !_errMethodInfos.Contains(i)))
            {
                try
                {
                    methodInfo.LoadModResources?.Invoke(FakeMethod, Custom.rainWorld);
                }
                catch (Exception e)
                {
                    if (!_errMethodInfos.Contains(methodInfo))
                    {
                        LogError($"Error invoking LoadModResources for plugin {methodInfo.Name}: {e}");
                        _errMethodInfos.Add(methodInfo);
                    }
                }
            }
            if (_errMethodInfos.Count > 0 && Custom.rainWorld.processManager.currentMainLoop is Menu.Menu menu)
            {
                var str = string.Join(", ", _errMethodInfos.Select(i => i.Name));
                LogFatal($"Reload failed: {str}");
                menu.pages[0].subObjects.Add(new DialogBoxNotify(menu, menu.pages[0], "Reload failed: " + str, "RESTART", new Vector2(Custom.rainWorld.options.ScreenSize.x / 2f - 240f + (1366f - Custom.rainWorld.options.ScreenSize.x) / 2f, 224f), new Vector2(480f, 320f)));
            }
            _methodInfos.Clear();
            _errMethodInfos.Clear();
        }

        private void FakeMethod(RainWorld self) { }
    }
}
