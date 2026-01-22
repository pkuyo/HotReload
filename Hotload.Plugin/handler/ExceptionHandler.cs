using HotReload.Plugin.Util;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace HotReload.Plugin.handler
{
    internal static class ExceptionHandler
    {
        private static Dictionary<MethodBase, int> exceptionCounter = new();

        private static Dictionary<MethodBase, IDetour> exceptionTrackers = new();

        private static int ExceptionThreshold => 5;

        private static int WaitThreshold => 40;


        public static void Init()
        {
            On.RainWorld.Update += RainWorld_Update;
        }


        private static void RainWorld_Update(On.RainWorld.orig_Update orig, RainWorld self)
        {
            try
            {
                orig(self);
            }
            catch (Exception e)
            {
                foreach (var (hasOfficalMethod, method) in NonSystemMethod(e))
                {
                    if (!exceptionCounter.ContainsKey(method) && !hasOfficalMethod) //第一个非系统方法异常即mod方法，直接确定
                    {
                        AddMethodToExceptionTrack(method);
                        break;
                    }
                }

                throw;
            }
        }

        private static IEnumerable<(bool hasOfficalMethod, MethodBase method)> NonSystemMethod(Exception exception)
        {
            var stackTrace = new StackTrace(exception);
            bool hasOfficalMethod = false;
            foreach (var frame in stackTrace.GetFrames())
            {
                var method = frame.GetMethod();
                if (Utils.IsSystemAssemblyName(method.Module.Assembly.GetName().Name))
                {
                    continue;
                }
                if (Utils.IsOfficalAssemblyName(method.Module.Assembly.GetName().Name))
                {
                    hasOfficalMethod = true;
                }
                yield return (hasOfficalMethod, method);
            }
        }

        private static void AddMethodToExceptionTrack(MethodBase method)
        {
            exceptionCounter.Add(method, 1);
            exceptionTrackers.Add(method, AddTrackExceptionHandler(method));
        }

        private static void RemoveMethodToExceptionTrack(MethodBase method)
        {
            try
            {
                exceptionCounter.Remove(method);

                if (exceptionTrackers.TryGetValue(method, out var tracker))
                {
                    tracker.Dispose();
                    exceptionTrackers.Remove(method);
                }
            }
            catch { }
        }

 

        private static ILHook AddTrackExceptionHandler(MethodBase method)
        {
            return new ILHook(method, (il) =>
            {
                AppendOperation(method, il);

                var c = new ILCursor(il);
                var body = il.Body;
                var exceptionLocal = new VariableDefinition(body.Method.Module.ImportReference(typeof(Exception)));
                body.Variables.Add(exceptionLocal);

                var tryStart = c.Instrs[0];
                c.Index = c.Instrs.Count;

                c.Emit(OpCodes.Stloc, exceptionLocal);
                Instruction handlerStart = c.Prev;
                c.Emit(OpCodes.Ldloc, exceptionLocal);
                c.EmitDelegate(TrackExceptionHandler);
                c.Emit(OpCodes.Rethrow);
                c.Emit(OpCodes.Nop);
                Instruction handlerEnd = c.Prev;

            });


            static void AppendOperation(MethodBase method, ILContext il)
            {
                var c = new ILCursor(il);
                while (c.TryGotoNext(MoveType.Before, i => i.OpCode == OpCodes.Ret))
                {
                    c.EmitDelegate(() => RemoveMethodToExceptionTrack(method));
                    c.Index++;
                }
            }

            static void TrackExceptionHandler(Exception exception)
            {
                foreach (var (hasOfficalMethod, method) in NonSystemMethod(exception))
                {
                    if (!exceptionCounter.ContainsKey(method))
                        continue;

                    exceptionCounter[method]--;
                    return;
                }
                //TODO:无对应method 异常处理
            }
        }
    }
}
