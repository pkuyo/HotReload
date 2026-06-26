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


        public static IEnumerable<string> TargetDLLs { get; } = ["Assembly-CSharp.dll"];


        public static void Patch(AssemblyDefinition __)
        {
            _ = HookModManager.Manager;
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

 
    }
}
