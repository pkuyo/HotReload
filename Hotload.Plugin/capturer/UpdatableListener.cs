using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoWeaver.Utils;

namespace ModFirstAid.Plugin.capture
{
    internal class UpdatableListener
    {
        private static Lazy<UpdatableListener> _instance = new Lazy<UpdatableListener>(() => new UpdatableListener());
        public static UpdatableListener Instance => _instance.Value;

        private UpdatableListener()
        {
            IL.Room.Update += Room_Update;
            IL.Room.PausedUpdate += Room_PausedUpdate;
        }

        private void Room_PausedUpdate(ILContext il)
        {
            var module = il.Method.Module;
            var mSafeUadPausedUpdate = module.ImportReference(
                typeof(UpdatableListener).GetMethod(nameof(SafeUadPausedUpdate), BindingFlags.Static | BindingFlags.NonPublic)!);

            GlobalTracker.ReplaceCalls(
                il,
                isTarget: mr => CecilHelper.MethodMatches(mr, typeof(UpdatableAndDeletable).GetMethod("PausedUpdate")),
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



            GlobalTracker.ReplaceCalls(
                il,
                isTarget: mr => CecilHelper.MethodMatches(mr, typeof(UpdatableAndDeletable).GetMethod("Update")),
                rewrite: c =>
                {
                    c.Remove();
                    c.Emit(OpCodes.Call, mSafeUadUpdate);
                });


            GlobalTracker.ReplaceCalls(
                il,
                isTarget: mr => CecilHelper.MethodMatches(mr, typeof(GraphicsModule).GetMethod("Update")),
                rewrite: c =>
                {
                    c.Remove();
                    c.Emit(OpCodes.Call, mSafeGmUpdate);
                });

            GlobalTracker.ReplaceCalls(
                il,
                isTarget: mr => CecilHelper.MethodMatches(mr, typeof(PhysicalObject).GetMethod("GraphicsModuleUpdated")),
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
                GlobalTracker.OnInstanceExceptionOccured
                    (ex, self, self.GetType().GetMethod(nameof(UpdatableAndDeletable.Update)));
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
                GlobalTracker.OnInstanceExceptionOccured
                    (ex, self, self.GetType().GetMethod(nameof(UpdatableAndDeletable.PausedUpdate)));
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
                GlobalTracker.OnInstanceExceptionOccured
                    (ex, self, self.GetType().GetMethod(nameof(GraphicsModule.Update)));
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
                GlobalTracker.OnInstanceExceptionOccured
                    (ex, self, self.GetType().GetMethod(nameof(PhysicalObject.GraphicsModuleUpdated)));
            }
        }

      
    }
}
