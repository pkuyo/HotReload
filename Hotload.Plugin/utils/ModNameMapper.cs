using MonoMod.RuntimeDetour;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace ModFirstAid.Plugin.utils
{
    internal class ModNameMapper
    {
        public static ModNameMapper Instance => _instance.Value;

        public ModInfo this[string id] => _idToInfo[id];
   

        public ModInfo this[Assembly asm] => _assemblyToInfo[asm];
            
        

        public bool TryGet(string id, out ModInfo info)
        {
            if (_idToInfo.TryGetValue(id, out info))
                return true;
            return false;
        }


        public bool TryGet(Assembly asm, out ModInfo info)
        {
            if (_assemblyToInfo.TryGetValue(asm, out info))
                return true;
            return false;
        }

        private static readonly Lazy<ModNameMapper> _instance = new(() => new ModNameMapper());

        private Dictionary<string, ModInfo> _idToInfo = new Dictionary<string, ModInfo>();
        private Dictionary<Assembly, ModInfo> _assemblyToInfo = new Dictionary<Assembly, ModInfo>();

        private ModNameMapper()
        {
            On.RainWorld.PostModsDisabledEnabled += RainWorld_PostModsDisabledEnabled;
            On.RainWorld.PreModsInit += RainWorld_PreModsInit;
            AppDomain.CurrentDomain.AssemblyLoad += CurrentDomain_AssemblyLoad;

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                OnAseemblyLoaded(asm);
        }

        private void CurrentDomain_AssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            OnAseemblyLoaded(args.LoadedAssembly);
        }

        private void RainWorld_PreModsInit(On.RainWorld.orig_PreModsInit orig, RainWorld self)
        {
            try
            {
                orig(self);
            }
            finally
            {
                AddModInfos();
            }
        }

        private void RainWorld_PostModsDisabledEnabled(On.RainWorld.orig_PostModsDisabledEnabled orig, RainWorld self)
        {
            try
            {
                orig(self);
            }
            finally
            {
                AddModInfos();
            }
        }

        private void AddModInfos()
        {
            try
            {
                foreach (var mod in ModManager.ActiveMods)
                    if (mod.hasDLL && !_idToInfo.TryGetValue(mod.id, out _))
                        _idToInfo.Add(mod.id, new ModInfo(mod));
            }
            catch (Exception e)
            {
                Plugin.LogError(e.Message, "ModNameMapper");
                Debug.LogException(e);
            }
        }

        private void OnAseemblyLoaded(Assembly asm)
        {
            if (string.IsNullOrEmpty(asm.Location)) return;
            foreach (var info in _idToInfo.Values)
            {
                if (info.IsModAssemblies(asm))
                {
                    Plugin.LogDebug($"Add assembly to mod:{info._mod.name}, {asm.FullName}");
                    _assemblyToInfo.Add(asm, info);
                }
            }
        }

        public class ModInfo(ModManager.Mod mod)
        {
            public ModManager.Mod _mod = mod;
            public List<Assembly> _modAssemblies = new List<Assembly>();

            public bool IsModAssemblies(Assembly assembly)
            {
                if (_modAssemblies.Contains(assembly)) return true;
                if (string.IsNullOrEmpty(assembly.Location)) return false;
                string fileFullPath = Path.GetFullPath(assembly.Location);
                string dirFullPath = Path.GetFullPath(_mod.basePath);

                dirFullPath = dirFullPath.TrimEnd(
                        Path.DirectorySeparatorChar,
                        Path.AltDirectorySeparatorChar
                    ) + Path.DirectorySeparatorChar;

                bool result = fileFullPath.StartsWith(dirFullPath, StringComparison.OrdinalIgnoreCase);

                if (result)  _modAssemblies.Add(assembly);
                return result;
            }

        }
    }
}
