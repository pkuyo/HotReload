using System;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoWeaver.Utils;
using MethodBody = Mono.Cecil.Cil.MethodBody;

namespace ModFirstAid.Plugin.capture
{
    internal abstract class ExceptionListener
    {

        public abstract void Init();

        public static Action<Exception, object, MethodBase>? OnCatch;


        protected void ReplaceCalls(ILContext il, Func<MethodReference, bool> isTarget, Action<ILCursor> rewrite)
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
