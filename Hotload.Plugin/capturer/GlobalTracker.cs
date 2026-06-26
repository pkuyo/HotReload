using ModFirstAid.Plugin.utils;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using MonoWeaver.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using UnityEngine;
using static ModFirstAid.Plugin.utils.ModNameMapper;
using Debug = UnityEngine.Debug;

namespace ModFirstAid.Plugin.capture
{
    internal static class GlobalTracker
    {

        private static readonly Dictionary<MethodBase, MethodTrackerInfo> MethodTrackers = new();

        private static readonly Dictionary<object, InstanceTrackerInfo> InstanceTrackers = new();

        private static readonly Dictionary<ModInfo, ModErrorInfo> ErrorInfoMap = new();

        private static float timeStacker = 0; //不考虑RainWorldGame可能的时间减缓

        private class ModErrorInfo
        {
            List<TrackInfo> infos = new();

            bool useCanceledDisable = false;

            public bool IsNeedDisable()
            {
                if (useCanceledDisable)
                    return false;
                if (infos.Any(i => i.NeedDisabled))
                    return true;
                return false;
            }


        }

        internal abstract class TrackInfo
        {
            public int ExceptionCounter { get; set; }
            public abstract bool NeedDisabled { get; }
        }


        internal class MethodTrackerInfo(IDetour trackDetour) : TrackInfo
        {
            public IDetour TrackDetour { get; } = trackDetour;

            public override bool NeedDisabled => ExceptionCounter > Options.MaxExceptionCount;
        }

        internal class InstanceTrackerInfo(object instance) : TrackInfo
        {
            public object Instance { get; } = instance;

            public override bool NeedDisabled => ExceptionCounter > Options.MaxExceptionCount;
        }


        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            var logger = Debug.unityLogger;
            logger.logHandler = new UnityExceptionLogHandler(logger.logHandler);
        }

        public static void Init()
        {
            _ = UpdatableListener.Instance;
            _ = SpriteLeaserListener.Instance;

            On.RainWorld.Update += RainWorld_Update;
        }
        
        private static void RainWorld_Update(On.RainWorld.orig_Update orig, RainWorld self)
        {
            try
            {
                orig(self);
            }
            finally
            {
                try
                {
                    timeStacker += Time.deltaTime;
                    if (timeStacker > 1/40f)
                    {
                        timeStacker -= 1 / 40f;
                        foreach(var pair in ErrorInfoMap)
                        {
                            if(pair.Value.IsNeedDisable())
                            {
                                //TODO: 显示UI或根据配置静默处理
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Plugin.LogError(e.ToString(), "GlobalTracker");
                }
            }
        }

        public static void OnMethodExceptionOccured(Exception e)
        {
            try
            {
                if (TryFindFirstModMethod(e, out var method))
                {
                    if (MethodTrackers.TryGetValue(method!, out var trackerInfo))
                        trackerInfo.ExceptionCounter++;
                    else
                        MethodTrackers.Add(method!, new MethodTrackerInfo(AddTrackExceptionHandler(method!)));
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Plugin.LogError(ex.ToString(), "GlobalTracker");
            }
        }

        public static void NoMethodExceptionOccured(MethodBase method)
        {
            try
            {
                if (MethodTrackers.TryGetValue(method, out var tracker))
                {
                    tracker.ExceptionCounter -= 2;
                    if (tracker.ExceptionCounter <= 0)
                    {
                        tracker.TrackDetour.Dispose();
                        MethodTrackers.Remove(method);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Plugin.LogError(e.ToString(), "GlobalTracker");
            }
        }

        public static void OnInstanceExceptionOccured(Exception e, object instance, MethodBase method)
        {
            try
            {
                if (InstanceTrackers.TryGetValue(instance, out var trackerInfo))
                    trackerInfo.ExceptionCounter++;
                else
                    InstanceTrackers.Add(instance, new InstanceTrackerInfo(instance));
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Plugin.LogError(ex.ToString(), "GlobalTracker");
            }
        }

        public static void NoInstanceExceptionOccured(object instance)
        {
            try
            {
                if (InstanceTrackers.TryGetValue(instance, out var tracker))
                {
                    tracker.ExceptionCounter -= 1;
                    if (tracker.ExceptionCounter <= 0)
                    {
                        InstanceTrackers.Remove(instance);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Plugin.LogError(e.ToString(), "GlobalTracker");
            }
        }

        private static bool TryFindFirstModMethod(Exception exception, out MethodBase? method)
        {
            foreach (var (hasGameMethod, outMethod) in AllNonBuiltinMethods(exception))
            {
                if (!MethodTrackers.ContainsKey(outMethod) && !hasGameMethod) //第一个非系统方法且无游戏方法异常即mod方法，直接确定
                {
                    method = outMethod;
                    return true;
                }
            }
            method = null;
            return false;
        }

        private static IEnumerable<(bool hasBuiltinMethod, MethodBase method)> AllNonBuiltinMethods(Exception exception)
        {
           
            var stackTrace = new StackTrace(exception);
            bool hasGameMethod = false;
            foreach (var frame in stackTrace.GetFrames() ?? [])
            {
                var method = frame.GetMethod();
                if (Utils.IsSystemOrTrampolineAssemblyName(method.Module.Assembly.GetName().Name))
                {
                    continue;
                }
                if (Utils.IsGameAssemblyName(method.Module.Assembly.GetName().Name))
                {
                    hasGameMethod = true;
                }
                yield return (hasGameMethod, method);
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
                c.EmitDelegate(OnMethodExceptionOccured);
                c.Emit(OpCodes.Nop);
                handler.HandlerEnd = c.Prev;

                c.MarkLabel();
                if (retDest is not null)
                    c.Emit(OpCodes.Ldloc, retVariable);
                c.EmitDelegate(() => NoMethodExceptionOccured(method));
                c.Emit(OpCodes.Ret);
            });
        }

        public static void ReplaceCalls(ILContext il, Func<MethodReference, bool> isTarget, Action<ILCursor> rewrite)
        {
            var c = new ILCursor(il);
            while (c.TryGotoNext(MoveType.Before, instr =>
                (instr.OpCode == OpCodes.Callvirt || instr.OpCode == OpCodes.Call) &&
                instr.Operand is MethodReference mr &&
                isTarget(mr)))
            {
                rewrite(c);
                c.Index++;
            }
        }
    }
}
