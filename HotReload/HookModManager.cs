using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using static MonoMod.Cil.ILContext;

namespace ModFirstAid.Patcher
{

    public sealed class HookModManager : IDisposable
    {
        private readonly Dictionary<IDetour, Assembly> _detourOwners = new();

        private readonly Dictionary<Assembly, List<IDetour>> _ownedDetourLists = new();

        private bool _disposed;

        public HashSet<Assembly> SkippDetourTracker { get; }

        private const string SkipAssemblyNamePart = "MonoMod";

        public bool IsWarping { get; set; }

        public event Action<Assembly, MethodBase, ILContext.Manipulator> OnILHook;

        public event Action<Assembly, MethodBase, MethodBase, object> OnHook;

        private static HashSet<Assembly> _disabledAssemblies = new();

        public Assembly WarpAssembly { get; set; }

        private static Lazy<HookModManager> _instance = new Lazy<HookModManager>(() => new HookModManager());

        public static HookModManager Manager => _instance.Value;

        private HookModManager(params Assembly[] skipped)
        {
            SkippDetourTracker =
            [
                ..skipped,
                typeof(Hook).Assembly,
                typeof(HookModManager).Assembly,
                typeof(object).Assembly
            ];
            ILHook.OnDetour += RegisterILHook;
            ILHook.OnUndo += UnregisterDetour;
            Hook.OnDetour += RegisterHook;
            Hook.OnUndo += UnregisterDetour;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _ownedDetourLists.Clear();
                ILHook.OnDetour -= RegisterILHook;
                ILHook.OnUndo -= UnregisterDetour;
                Hook.OnDetour -= RegisterHook;
                Hook.OnUndo -= UnregisterDetour;
            }
        }

        public void Unload(Assembly asm)
        {
            HookRegistryPatcher.Logger.LogInfo("Try unload assembly hooks: " + asm.FullName);
            _disabledAssemblies.Add(asm);
            if (_ownedDetourLists.TryGetValue(asm, out var value))
            {
                IDetour[] array = value.ToArray();
                for (int i = 0; i < array.Length; i++)
                {
                    array[i].Dispose();
                }
                _ownedDetourLists.Remove(asm);
            }
        }

        internal Assembly GetHookOwner(StackTrace stack = null)
        {
            if(IsWarping && WarpAssembly != null)
            {
                var re = WarpAssembly;
                HookRegistryPatcher.Logger.LogInfo(re.FullName);
                return re;
            }
            if (stack == null)
            {
                stack = new StackTrace(fNeedFileInfo: false);
            }
            Assembly assembly = null;
            int frameCount = stack.FrameCount;
            for (int i = 0; i < frameCount; i++)
            {
                MethodBase method = stack.GetFrame(i).GetMethod();
                if ((object)method?.DeclaringType == null)
                {
                    continue;
                }
                string fullName = method.DeclaringType.FullName;
                assembly = method?.DeclaringType.Assembly;
                if (SkippDetourTracker.Contains(assembly))
                {
                    continue;
                }
                if(assembly.GetName().Name.Contains(SkipAssemblyNamePart))
                {
                    continue;
                }
                break;
                
            }
            return assembly;
        }

        internal void TrackDetour(Assembly owner, IDetour detour)
        {
            if (!_ownedDetourLists.TryGetValue(owner, out var value))
            {
                value = (_ownedDetourLists[owner] = new List<IDetour>());
            }
            value.Add(detour);
            _detourOwners[detour] = owner;
        }

        internal bool RegisterILHook(ILHook _detour, MethodBase from, ILContext.Manipulator manipulator)
        {
            if (manipulator.Method.DeclaringType is not null && _disabledAssemblies.Contains(manipulator.Method.DeclaringType.Assembly))
            {
                HookRegistryPatcher.Logger.LogDebug($"Disabled Hook for '{manipulator.Method.DeclaringType.Assembly.FullName}'.");
                return false;
            }
                
            Assembly hookOwner = GetHookOwner();
            HookRegistryPatcher.Logger.LogDebug("Registered ILHook: [" + _detour.Method.DeclaringType.FullName + "] -> [" + _detour.Manipulator.Method.Name
                                                + "]  Assembly:" + hookOwner?.FullName);
            if ((object)hookOwner == null)
            {
                return true;
            }
            this.OnILHook?.Invoke(hookOwner, from, manipulator);
            TrackDetour(hookOwner, _detour);
            return true;
        }

        internal bool RegisterHook(Hook _detour, MethodBase from, MethodBase to, object target)
        {
            if (to.DeclaringType is not null && _disabledAssemblies.Contains(to.DeclaringType.Assembly))
            {
                HookRegistryPatcher.Logger.LogDebug($"Disabled Hook for '{to.DeclaringType.Assembly.FullName}'.");
                return false;
            }
            Assembly hookOwner = GetHookOwner();
            HookRegistryPatcher.Logger.LogDebug("Registered Hook: [" + _detour.Method.DeclaringType.FullName + "] -> [" + _detour.Target.Name 
                                                + "]  Assembly:" + hookOwner?.FullName);
            if ((object)hookOwner == null)
            {
                return true;
            }
            this.OnHook?.Invoke(hookOwner, from, to, target);
            TrackDetour(hookOwner, _detour);
            return true;
        }

        internal bool UnregisterDetour(IDetour _detour)
        {
             Assembly lastAssembly = null;
            if (_detourOwners.TryGetValue(_detour, out var value))
            {
                _detourOwners.Remove(_detour);
                _ownedDetourLists[value].Remove(_detour);
                if(!SkippDetourTracker.Contains(value))
                {
                    lastAssembly = value;
                }
   
            }
            if (_detour is Hook hook)
            {
                HookRegistryPatcher.Logger.LogDebug("Unregistered Hook: [" + hook.Method.DeclaringType.FullName + "] -> [" + hook.Target.Name
                                                    + "]  Assembly:" + lastAssembly?.FullName);
            }
            if (_detour is ILHook il)
            {
                HookRegistryPatcher.Logger.LogDebug("Unregistered ILHook: [" + il.Method.DeclaringType.FullName + "] -> [" + il.Manipulator.Method.Name
                                                    + "]  Assembly:" + lastAssembly?.FullName);
            }
            return true;
        }
    }

}
