using Mono.Cecil;
using Mono.Cecil.Cil;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace HotReload.Plugin.Util
{
    public static class PluginIdentityPatcher
    {
        public static void PatchIdentity(AssemblyDefinition asm, Version newVersion, bool renameSimpleName, bool symbol)
        {
            asm.Name.Version = newVersion;

            if (renameSimpleName)
                asm.Name.Name = asm.Name.Name + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
        }
        public static (byte[] pe, byte[] pdb) PatchIdentityOutput(AssemblyDefinition asm, Version newVersion, bool renameSimpleName, bool symbol)
        {
            PatchIdentity(asm, newVersion, renameSimpleName, symbol);
            var pdbStream = new MemoryStream();
            var wp = new WriterParameters() {
                WriteSymbols = symbol, 
                SymbolWriterProvider = new PortablePdbWriterProvider(), 
                SymbolStream = pdbStream
            };

            using var outMs = new MemoryStream();
            asm.Write(outMs, wp);
            return (outMs.ToArray(), symbol ? pdbStream.ToArray() : null);
        }

   
        public static Version MakeTimestampVersion(Version basis = null)
        {
            var now = DateTime.UtcNow;
            int build = (int)(now - new DateTime(2000, 1, 1)).TotalDays;
            int rev = now.Hour * 60 + now.Minute;
            int major = basis?.Major ?? 1;
            int minor = basis?.Minor ?? 0;
            return new Version(major, minor, build, rev);
        }
    }
}

