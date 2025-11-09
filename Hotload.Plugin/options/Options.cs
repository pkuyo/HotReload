using BepInEx.Configuration;
using HotReload.Patcher;
using Menu;
using Menu.Remix.MixedUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace HotReload.Plugin.options
{
    internal class Options : OptionInterface
    {
        public Options()
        {
    
        }

        public override void Initialize()
        {
            base.Initialize();
            var tab = InitNewTab("option");


            var list = ModManager.ActiveMods.Where(i => i.hasDLL && i.id != Plugin.ModId).Select(i => i.id).ToArray();
            modid ??= config.Bind("selectedModID", list[0], new ConfigAcceptableList<string>(list));
            comboBox = new OpComboBox(modid, new Vector2(50, 400), 200, list);
            reloadButton = new OpSimpleButton(new Vector2(350, 400), new Vector2(200, 24), "Quick Reload");
            reloadButton.OnClick += ReloadButton_OnClick;
            tab.AddItems(comboBox, reloadButton);
            Tabs = [tab];
        }

        private OpTab InitNewTab(string name, Color? color = null)
        {
            color ??= MenuColorEffect.rgbMediumGrey;
            OpTab tab = new OpTab(this, name) { colorButton = color.Value };
            float yIndex = 1.5f;

            AppendItems(tab, 0, 600, ref yIndex,
                new OpLabel(Vector2.zero, Vector2.zero, "Useless HotReload", FLabelAlignment.Center, true));
            AppendItems(tab, 0, DefaultMaxXSize, ref yIndex,
                new OpLabel(Vector2.zero, Vector2.zero, $"Version {Plugin.Version}", FLabelAlignment.Left),
                new OpLabel(Vector2.zero, Vector2.zero, "by: Pkuyo", FLabelAlignment.Right) { color = color.Value });
            return tab;
        }

        private void AppendItems(IHoldUIelements tab, float overrideSpacing, float maxSizeX, float height, params UIelement[] elements)
        {
            for (int i = 0; i < elements.Length; i++)
            {
                var ele = elements[i];
                if (ele == null) continue;
                var size = 1;
                for (int j = i + 1; j < elements.Length; j++)
                    if (elements[j] == null) size++;
                    else break;
                var sizeX = Mathf.Min(tab.CanvasSize.x / elements.Length * size - 2 * overrideSpacing, maxSizeX);

                ele.pos = new Vector2(tab.CanvasSize.x / elements.Length * i + overrideSpacing +
                                      ((tab.CanvasSize.x / elements.Length * size - 2 * overrideSpacing) - sizeX) / 2 +
                                      (ele is OpCheckBox ? sizeX - 24 : 0) / 2, height);

                ele.size = new Vector2(sizeX, YItemSize);

                if (ele is UIconfig con)
                    con.description = con.cfgEntry.info.description;
            }

            tab.AddItems(elements.Where(i => i != null).ToArray());
        }

        private void AppendItems(IHoldUIelements tab, float overrideSpacing, float maxSizeX, ref float yIndex, params UIelement[] elements)
        {
            AppendItems(tab, overrideSpacing, maxSizeX, tab.CanvasSize.y - yIndex * YSize, elements);
            yIndex++;
        }


        private const float YSize = 35;
        private const float YItemSize = 30;
        private const float XSpacing = 50;
        private const float DefaultMaxXSize = 150;

        private void ReloadButton_OnClick(UIfocusable trigger)
        {
            using var _ = new HotReloadPatcher.LoadScope(
                (from, to, owner) => Plugin.Instance.QuickReload_OnHook(from, to, owner), 
                () => Plugin.Instance.QuickInvokeInitFunctions());
            var mod = ModManager.ActiveMods.FirstOrDefault(i => i.id == comboBox.value);
            if (mod != null)
            {
                Plugin.Instance.ReloadPlugin(mod);
            }
        }


        private OpComboBox comboBox;
        private OpSimpleButton reloadButton;


        private Configurable<string> modid;
    }
}
