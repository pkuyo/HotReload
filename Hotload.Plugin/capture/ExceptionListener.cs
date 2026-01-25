using System;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MethodBody = Mono.Cecil.Cil.MethodBody;

namespace ModFirstAid.Plugin.capture
{
    internal abstract class ExceptionListener
    {

        public abstract void Init();

        public static Action<Exception, object, MethodBase>? OnCatch;

        protected VariableDefinition? FindLocal(string typeName, ILContext il)
        {
            var vars = il.Body.Variables
                .Where(v => TypeNameEquals(v.VariableType, typeName))
                .ToList();

            if (vars.Count == 1) return vars[0];

            var c = new ILCursor(il);
            while (c.TryGotoNext(MoveType.After, instr =>
                (instr.OpCode == OpCodes.Callvirt || instr.OpCode == OpCodes.Call) &&
                instr.Operand is MethodReference mr &&
                mr.Name == "get_Item" &&
                TypeNameEquals(mr.ReturnType, typeName)))
            {
                var st = c.Next;
                if (st != null && TryGetStlocVar(st, il.Body, out var v))
                    return v;
            }


            return vars.FirstOrDefault();
        }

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

        protected bool IsMethod(
            MethodReference? mr,
            string declaringTypeName,
            string methodName,
            bool isStatic,
            Type returnType,
            params Type[] parameters)
        {
            if (mr == null) return false;
            if (mr.Name != methodName) return false;
            if (isStatic == mr.HasThis) return false;
            if (!TypeNameEquals(mr.DeclaringType, declaringTypeName)) return false;
            if (mr.ReturnType != mr.Module.ImportReference(returnType)) return false;
            if (mr.Parameters.Count != parameters.Length) return false;

            for (int i = 0; i < parameters.Length; i++)
            {
                if (mr.Module.ImportReference(parameters[i]) != mr.Parameters[i].ParameterType)
                    return false;
            }

            return true;
        }

        protected bool TypeNameEquals(TypeReference? tr, string name)
        {
            if (tr == null) return false;
            if (tr.Name == name) return true;
            return tr.FullName != null && tr.FullName.EndsWith("." + name, StringComparison.Ordinal);
        }

        protected bool TryGetStlocVar(Instruction ins, MethodBody body, out VariableDefinition var)
        {
            var = null!;
            switch (ins.OpCode.Code)
            {
                case Code.Stloc_0: var = body.Variables[0]; return true;
                case Code.Stloc_1: var = body.Variables[1]; return true;
                case Code.Stloc_2: var = body.Variables[2]; return true;
                case Code.Stloc_3: var = body.Variables[3]; return true;
                case Code.Stloc:
                case Code.Stloc_S:
                    if (ins.Operand is VariableDefinition vd) { var = vd; return true; }
                    return false;
                default:
                    return false;
            }
        }
    }
}
