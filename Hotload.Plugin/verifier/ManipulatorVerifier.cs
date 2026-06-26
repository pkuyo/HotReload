using ModFirstAid.Patcher;
using ModFirstAid.Plugin.utils;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using MonoWeaver.CFG;
using MonoWeaver.Utils;
using RWCustom;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using static MonoWeaver.CFG.ILMethodVerifier;

namespace ModFirstAid.Plugin.verifier
{
    public class ManipulatorVerifier
    {
        private static Lazy<ManipulatorVerifier> _instance = new Lazy<ManipulatorVerifier>(() => new ManipulatorVerifier());

        public static ManipulatorVerifier Instance => _instance.Value;


        public ManipulatorVerifier() 
        {
            _ = new Hook(typeof(ILContext).GetMethod("Invoke"), 
                (Action<ILContext, ILContext.Manipulator> orig, ILContext self, ILContext.Manipulator manipulator) =>
            {
                var snapshot = CaptureBody(self.Body);
                try
                {
                    orig(self, manipulator);
                    if (Options.VerifyOptions != 0)
                        self.Body.Verify(Options.VerifyOptions & ~VerifyOptions.AccessTest).ThrowIfHasErrors();
                }
                catch (Exception e)
                {
                    RestoreBody(self.Body, snapshot);
                    Debug.LogException(e);
                    if (e is CfgVerifyException ve)
                        Plugin.LogError($"ILHook verify failed, at {self.Method.FullName}, Message: {e.Message}", nameof(ManipulatorVerifier));
                    else
                        Plugin.LogError($"ILHook apply failed, at {self.Method.FullName}, Message: {e.Message}", nameof(ManipulatorVerifier));
                    switch (Options.HookBehaivor)
                    {
                        case HookFailedBehaivor.LeaveOriginal:
                            throw;
                        case HookFailedBehaivor.Discard:
                            return;
                        case HookFailedBehaivor.PermanentDisable:
                            if (manipulator.Method.DeclaringType.Assembly is { } asm)
                                HookModManager.Manager.Unload(asm);
                            else
                            {
                                Plugin.LogWarning($"can't find ILHook Manipulator's owner mod, mehtod {manipulator.Method.DeclaringType.FullName}::{manipulator.Method.Name}",
                                    nameof(ManipulatorVerifier));
                            }
                            break;
                        case HookFailedBehaivor.TemporaryDisable:
                            if (manipulator.Method.DeclaringType.Assembly is { } asm2 &&
                                ModNameMapper.Instance.TryGet(asm2, out var info))
                            {
                                info._mod.DisableMod();
                                HookModManager.Manager.Unload(asm2);
                            }
                            else
                            {
                                Plugin.LogWarning($"can't find ILHook Manipulator's owner mod, mehtod {manipulator.Method.DeclaringType.FullName}::{manipulator.Method.Name}",
                                    nameof(ManipulatorVerifier));
                            }
                            break;
                    }

                }
            });
        }

        private sealed record MethodBodySnapshot(Instruction[] Instructions, OpCode[] OpCodes,
            object?[] Operands, VariableDefinition[] Variables,
            ExceptionHandler[] Handlers, int MaxStack);


        private static MethodBodySnapshot CaptureBody(MethodBody body)
        {
            var instructions = body.Instructions.ToArray();
            return new MethodBodySnapshot(instructions,
                instructions.Select(static instruction => instruction.OpCode).ToArray(),
                instructions.Select(static instruction => instruction.Operand).ToArray(),
                body.Variables.ToArray(),
                body.ExceptionHandlers.Select(CloneHandler).ToArray(),
                body.MaxStackSize);
        }

        private static void RestoreBody(MethodBody body, MethodBodySnapshot snapshot)
        {
            body.Instructions.Clear();
            for (var i = 0; i < snapshot.Instructions.Length; i++)
            {
                var instruction = snapshot.Instructions[i];
                instruction.OpCode = snapshot.OpCodes[i];
                instruction.Operand = snapshot.Operands[i];
                body.Instructions.Add(instruction);
            }

            body.Variables.Clear();
            foreach (var variable in snapshot.Variables)
                body.Variables.Add(variable);

            body.ExceptionHandlers.Clear();
            foreach (var handler in snapshot.Handlers)
                body.ExceptionHandlers.Add(CloneHandler(handler));

            body.MaxStackSize = snapshot.MaxStack;
        }

        private static ExceptionHandler CloneHandler(ExceptionHandler handler)
            => new(handler.HandlerType)
            {
                TryStart = handler.TryStart,
                TryEnd = handler.TryEnd,
                HandlerStart = handler.HandlerStart,
                HandlerEnd = handler.HandlerEnd,
                FilterStart = handler.FilterStart,
                CatchType = handler.CatchType,
            };
    }
}
