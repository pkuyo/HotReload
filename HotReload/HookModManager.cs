using BepInEx;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using MonoMod.RuntimeDetour.HookGen;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace HotReload.Patcher
{

    public sealed class HookModManager : IDisposable
    {
        private readonly Dictionary<IDetour, Assembly> DetourOwners = new Dictionary<IDetour, Assembly>();

        private readonly Dictionary<Assembly, List<IDetour>> OwnedDetourLists = new Dictionary<Assembly, List<IDetour>>();

        public HashSet<Assembly> Ignored = new HashSet<Assembly>();

        public HashSet<Assembly> Skiped = new HashSet<Assembly>();

        private bool Disposed;

        private static readonly string SkipAssemblyNamePart = "MonoMod" ;

        public bool IsWarping { get; set; }

        public event Action<Assembly, MethodBase, ILContext.Manipulator> OnILHook;

        public event Action<Assembly, MethodBase, MethodBase, object> OnHook;

        public Assembly WarpAssembly { get; set; }

        public HookModManager(params Assembly[] skiped)
        {
            Skiped = new(skiped);
            Skiped.Add(typeof(Hook).Assembly);
            Skiped.Add(typeof(HookModManager).Assembly);
            Skiped.Add(typeof(object).Assembly);
            ILHook.OnDetour += RegisterILHook;
            ILHook.OnUndo += UnregisterDetour;
            Hook.OnDetour += RegisterHook;
            Hook.OnUndo += UnregisterDetour;
            Detour.OnUndo += UnregisterDetour;
        }

        public void Dispose()
        {
            if (!Disposed)
            {
                Disposed = true;
                OwnedDetourLists.Clear();
                ILHook.OnDetour -= RegisterILHook;
                ILHook.OnUndo -= UnregisterDetour;
                Hook.OnDetour -= RegisterHook;
                Hook.OnUndo -= UnregisterDetour;
                Detour.OnUndo -= UnregisterDetour;
            }
        }

        public void Unload(Assembly asm)
        {
            if ((object)asm == null || Ignored.Contains(asm))
            {
                return;
            }
            HotReloadPatcher.Logger.LogInfo("Try unload assmebly hooks: " + asm.FullName);
            if (OwnedDetourLists.TryGetValue(asm, out var value))
            {
                IDetour[] array = value.ToArray();
                for (int i = 0; i < array.Length; i++)
                {
                    array[i].Dispose();
                }
                OwnedDetourLists.Remove(asm);
            }
        }

        internal Assembly GetHookOwner(StackTrace stack = null)
        {
            if(IsWarping && WarpAssembly != null)
            {
                var re = WarpAssembly;
                HotReloadPatcher.Logger.LogInfo(re.FullName);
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
                if (Skiped.Contains(assembly))
                {
                    continue;
                }
                if(assembly.GetName().Name.Contains(SkipAssemblyNamePart))
                {
                    continue;
                }
                break;
                
            }
            if (Ignored.Contains(assembly))
            {
                return null;
            }
            return assembly;
        }

        internal void TrackDetour(Assembly owner, IDetour detour)
        {
            if (!OwnedDetourLists.TryGetValue(owner, out var value))
            {
                value = (OwnedDetourLists[owner] = new List<IDetour>());
            }
            value.Add(detour);
            DetourOwners[detour] = owner;
        }

        internal bool RegisterILHook(ILHook _detour, MethodBase from, ILContext.Manipulator manipulator)
        {
            Assembly hookOwner = GetHookOwner();
            HotReloadPatcher.Logger.LogDebug("Registered ILHook: [" + _detour.Method.DeclaringType.FullName + "] -> [" + _detour.Manipulator.Method.Name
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
            Assembly hookOwner = GetHookOwner();
            HotReloadPatcher.Logger.LogDebug("Registered Hook: [" + _detour.Method.DeclaringType.FullName + "] -> [" + _detour.Target.Name 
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
            if (DetourOwners.TryGetValue(_detour, out var value))
            {
                DetourOwners.Remove(_detour);
                OwnedDetourLists[value].Remove(_detour);
                if(!Skiped.Contains(value))
                {
                    lastAssembly = value;
                }
   
            }
            if (_detour is Hook hook)
            {
                HotReloadPatcher.Logger.LogDebug("Unregistered Hook: [" + hook.Method.DeclaringType.FullName + "] -> [" + hook.Target.Name
                         + "]  Assembly:" + lastAssembly?.FullName);
            }
            if (_detour is ILHook il)
            {
                HotReloadPatcher.Logger.LogDebug("Unregistered ILHook: [" + il.Method.DeclaringType.FullName + "] -> [" + il.Manipulator.Method.Name
                         + "]  Assembly:" + lastAssembly?.FullName);
            }
            return true;
        }
    }

}
