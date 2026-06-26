using MonoWeaver.CFG;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ModFirstAid.Plugin
{

     enum HookFailedBehaivor
    {
        LeaveOriginal = 0,
        Discard = 1,
        TemporaryDisable = 2,
        PermanentDisable = 3, //TODO:
    }

    internal class Options
    {

        public static int MaxExceptionCount => 20;
        public static VerifyOptions VerifyOptions => VerifyOptions.Light;
        public static HookFailedBehaivor HookBehaivor => HookFailedBehaivor.TemporaryDisable;
    }
}
