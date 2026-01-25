using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Mono.Cecil.Cil;
using MonoMod.Cil;

namespace ModFirstAid.Plugin.capture
{
    internal class UpdatableListener : ExceptionListener
    {
        public override void Init()
        {
            IL.Room.Update += Room_Update;
            IL.Room.PausedUpdate += Room_PausedUpdate;
        }

        private void Room_PausedUpdate(ILContext il)
        {
            var module = il.Method.Module;
            var mSafeUadPausedUpdate = module.ImportReference(
                typeof(UpdatableListener).GetMethod(nameof(SafeUadPausedUpdate), BindingFlags.Static | BindingFlags.NonPublic)!);
            var uadLocal = FindLocal("UpdatableAndDeletable", il);
            if (uadLocal == null)
                throw new Exception("[UpdatableHandler] Cannot locate UpdatableAndDeletable local.");


            ReplaceCalls(
                il,
                isTarget: mr => IsMethod(mr, "UpdatableAndDeletable", "PausedUpdate", false, typeof(void)),
                rewrite: c =>
                {
                    c.Remove();
                    c.Emit(OpCodes.Call, mSafeUadPausedUpdate);
                });
        }

        private void Room_Update(ILContext il)
        {
            var module = il.Method.Module;
            var mSafeUadUpdate = module.ImportReference(
                typeof(UpdatableListener).GetMethod(nameof(SafeUadUpdate), BindingFlags.Static | BindingFlags.NonPublic)!);
            var mSafeGmUpdate = module.ImportReference(
                typeof(UpdatableListener).GetMethod(nameof(SafeGraphicsModuleUpdate), BindingFlags.Static | BindingFlags.NonPublic)!);
            var mSafeGraphicsUpdated = module.ImportReference(
                typeof(UpdatableListener).GetMethod(nameof(SafeGraphicsModuleUpdated), BindingFlags.Static | BindingFlags.NonPublic)!);

            var uadLocal = FindLocal("UpdatableAndDeletable", il);
            if (uadLocal == null)
                throw new Exception("[UpdatableHandler] Cannot locate UpdatableAndDeletable local.");

            ReplaceCalls(
                il,
                isTarget: mr => IsMethod(mr, "UpdatableAndDeletable", "Update", false, typeof(void), typeof(bool)),
                rewrite: c =>
                {
                    c.Remove();
                    c.Emit(OpCodes.Call, mSafeUadUpdate);
                });

     
            ReplaceCalls(
                il,
                isTarget: mr => IsMethod(mr, "GraphicsModule", "Update", false, typeof(void)),
                rewrite: c =>
                {
                    c.Remove();
                    c.Emit(OpCodes.Call, mSafeGmUpdate);
                });

            ReplaceCalls(
                il,
                isTarget: mr => IsMethod(mr, "PhysicalObject", "GraphicsModuleUpdated", false, typeof(void), typeof(bool), typeof(bool)),
                rewrite: c =>
                {
                    c.Remove();
                    c.Emit(OpCodes.Call, mSafeGraphicsUpdated);
                });

        }



        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SafeUadUpdate(UpdatableAndDeletable self, bool evenUpdate)
        {
            try
            {
                self.Update(evenUpdate);
            }
            catch (Exception ex)
            {
                OnCatch?.Invoke(ex, self, self.GetType().GetMethod(nameof(UpdatableAndDeletable.Update)));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SafeUadPausedUpdate(UpdatableAndDeletable self)
        {
            try
            {
                self.PausedUpdate();
            }
            catch (Exception ex)
            {
                OnCatch?.Invoke(ex, self, self.GetType().GetMethod(nameof(UpdatableAndDeletable.PausedUpdate)));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SafeGraphicsModuleUpdate(GraphicsModule self)
        {
            try
            {
                self.Update();
            }
            catch (Exception ex)
            {
                OnCatch?.Invoke(ex, self, self.GetType().GetMethod(nameof(GraphicsModule.Update)));
            }
        }



        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SafeGraphicsModuleUpdated(PhysicalObject self, bool hadModule, bool evenUpdate)
        {
            try
            {
                self.GraphicsModuleUpdated(hadModule, evenUpdate);
            }
            catch (Exception ex)
            {
                OnCatch?.Invoke(ex, self, self.GetType().GetMethod(nameof(PhysicalObject.GraphicsModuleUpdated)));
            }
        }

      
    }
}
