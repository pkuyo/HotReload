using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using ModFirstAid.Plugin.utils;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using MonoWeaver.Utils;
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
                var c = new ILCursor(il);
                var ilP = il.IL;
                var body = il.Body;
                var retVariable = il.Method.ReturnType.IsVoid() ? null : new VariableDefinition(il.Method.ReturnType);
                if (retVariable is not null)
                    body.Variables.Add(retVariable);

                var handler = new ExceptionHandler(ExceptionHandlerType.Catch)
                {
                    CatchType = il.Import(typeof(Exception)),
                    TryStart = c.Instrs[0],
                };
   
                var retDest = c.DefineLabel();

              
                foreach(var instr in body.Instructions)
                {
                    if(instr.OpCode == OpCodes.Ret)
                    {
                        if (retDest is not null)
                            ilP.InsertBefore(instr, Instruction.Create(OpCodes.Stloc, retVariable));
                        
                        instr.OpCode = OpCodes.Leave;
                        instr.Operand = retDest;
                    }
                }
                c.Index = c.Instrs.Count;
                handler.HandlerStart = c.Prev;
                c.EmitDelegate(TrackExceptionHandler);
                c.Emit(OpCodes.Rethrow);
                c.Emit(OpCodes.Nop);
                handler.HandlerEnd = c.Prev;

                c.MarkLabel();
                if (retDest is not null)
                    c.Emit(OpCodes.Ldloc, retVariable);
                c.EmitDelegate(() => RemoveMethodToExceptionTrack(method));
                c.Emit(OpCodes.Ret);
            });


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
