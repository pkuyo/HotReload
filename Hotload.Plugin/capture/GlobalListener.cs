using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using ModFirstAid.Plugin.utils;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ModFirstAid.Plugin.capture
{
    internal static class GlobalListener
    {
        private static readonly Dictionary<MethodBase, int> ExceptionCounter = new();

        private static readonly Dictionary<MethodBase, IDetour> ExceptionTrackers = new();




        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            var logger = Debug.unityLogger;
            logger.logHandler = new UnityExceptionLogHandler(logger.logHandler);
        }

        public static void OnExceptionOccured(Exception e)
        {
            foreach (var (hasOfficialMethod, method) in NonSystemMethod(e))
            {
                if (!ExceptionCounter.ContainsKey(method) && !hasOfficialMethod) //第一个非系统方法异常即mod方法，直接确定
                {
                    AddMethodToExceptionTrack(method);
                    break;
                }
            }
        }

        private static IEnumerable<(bool hasOfficialMethod, MethodBase method)> NonSystemMethod(Exception exception)
        {
           
            var stackTrace = new StackTrace(exception);
            bool hasOfficialMethod = false;
            foreach (var frame in stackTrace.GetFrames() ?? [])
            {
                var method = frame.GetMethod();
                if (Utils.IsSystemAssemblyName(method.Module.Assembly.GetName().Name))
                {
                    continue;
                }
                if (Utils.IsOffcialAssemblyName(method.Module.Assembly.GetName().Name))
                {
                    hasOfficialMethod = true;
                }
                yield return (hasOfficialMethod, method);
            }
        }

        private static void AddMethodToExceptionTrack(MethodBase method)
        {
            ExceptionCounter.Add(method, 1);
            ExceptionTrackers.Add(method, AddTrackExceptionHandler(method));
        }

        private static void RemoveMethodToExceptionTrack(MethodBase method)
        {
            try
            {
                ExceptionCounter.Remove(method);

                if (ExceptionTrackers.TryGetValue(method, out var tracker))
                {
                    tracker.Dispose();
                    ExceptionTrackers.Remove(method);
                }
            }
            catch
            {
                // ignored
            }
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
                foreach (var (hasOfficialMethod, method) in NonSystemMethod(exception))
                {
                    if (!ExceptionCounter.ContainsKey(method))
                        continue;

                    ExceptionCounter[method]--;
                    return;
                }
                //TODO:无对应method 异常处理
            }
        }
    }
}
