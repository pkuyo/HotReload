using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Permissions;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;
using MonoMod.RuntimeDetour;
using SecurityAction = System.Security.Permissions.SecurityAction;
#pragma warning disable CS0618
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore CS0618
namespace ModFirstAid.Patcher
{
    public static class HookRegistryPatcher
    {
        public static ManualLogSource Logger = new ("ModFirstAid.Patcher");
        public readonly struct LoadScope : IDisposable
        {
            public LoadScope(Action<MethodBase, MethodBase, object> onHook, Action onFinished)
            {
                this.onHook = onHook;
                this.onFinished = onFinished;
                OnHook += onHook;
            }
            public void Dispose()
            {
                OnHook -= onHook;
                onFinished?.Invoke();
            }
            readonly Action onFinished;
            readonly Action<MethodBase, MethodBase, object> onHook;
        }

        private static event Action<MethodBase, MethodBase, object> OnHook;
        public static HookModManager Manager { get; private set; }

        public static IEnumerable<string> TargetDLLs { get; } =["Assembly-CSharp.dll"];
        public static void Patch(AssemblyDefinition __)
        {
            Manager ??= new HookModManager();
            Manager.OnHook += Manager_OnHook;
            using (new DetourContext(priority: int.MaxValue))
            {
                _ = new Hook(typeof(Utility).GetMethod("TopologicalSort", BindingFlags.Public | BindingFlags.Static)!.MakeGenericMethod(typeof(string)),
                (Func<IEnumerable<string>, Func<string, IEnumerable<string>>, IEnumerable<string>> orig, IEnumerable<string> nodes, Func<string, IEnumerable<string>> dependencySelector) =>
                {
                    var re = orig(nodes, dependencySelector).ToList();
                    if (re.Contains("pkuyo.firstaid"))
                    {
                        re.Remove("pkuyo.firstaid");
                        re.Insert(0, "pkuyo.firstaid");
                    }
                    return (IEnumerable<string>)re;
                });
            }
        }

        private static void Manager_OnHook(Assembly arg1, MethodBase arg2, MethodBase arg3, object arg4)
        {
            OnHook?.Invoke(arg2, arg3, arg4);
        }

        public static void RemoveAssemblyHooks(Assembly assembly)
        {
            Manager.Unload(assembly);
        }

    }
}
