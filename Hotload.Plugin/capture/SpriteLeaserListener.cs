using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using UnityEngine;

namespace ModFirstAid.Plugin.capture
{
    internal class SpriteLeaserListener : ExceptionListener
    {
        public override void Init()
        {
            IL.RoomCamera.DrawUpdate += RoomCamera_DrawUpdate;
        }

        private void RoomCamera_DrawUpdate(ILContext il)
        {
            var module = il.Method.Module;
            var mSafeUadUpdate = module.ImportReference(
                typeof(UpdatableListener).GetMethod(nameof(SafeSpriteLeaserUpdate), BindingFlags.Static | BindingFlags.NonPublic)!);


            ReplaceCalls(
                il,
                isTarget: mr => IsMethod(mr, "SpriteLeaser", "Update", false,
                    typeof(void), typeof(float), typeof(RoomCamera), typeof(Vector2)),
                rewrite: c =>
                {
                    c.Remove();
                    c.Emit(OpCodes.Call, mSafeUadUpdate);
                });


        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SafeSpriteLeaserUpdate(RoomCamera.SpriteLeaser self, float timeStacker, RoomCamera cam, Vector2 camPos)
        {
            try
            {
                self.Update(timeStacker, cam, camPos);
            }
            catch (Exception ex)
            {
                OnCatch?.Invoke(ex, self, self.GetType().GetMethod(nameof(RoomCamera.SpriteLeaser.Update)));
            }
        }
    }
}
