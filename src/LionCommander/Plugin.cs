using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.Ui.Public.MVVM;

[BepInPlugin("com.lion.eljonson.commander", "LionCommander", "1.0.0")]
public class LionCommanderPlugin : BasePlugin
{
    public const string LionId = "unit_spm_primarch_lion";
    public const string LionIcon = "UnitCardSpriteAtlas$$Square_UnitCard_SPM_DA_Primarch";

    public static ManualLogSource Log;

    public override void Load()
    {
        Log = ((BasePlugin)this).Log;
        var harmony = new Harmony("com.lion.eljonson.commander");
        harmony.CreateClassProcessor(typeof(Patch_RefreshFactionHeroes)).Patch();
        Log.LogInfo("[lion-cmdr] plugin loaded");
    }
}

[HarmonyPatch(typeof(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel), "RefreshFactionHeroes")]
public class Patch_RefreshFactionHeroes
{
    private static void Postfix(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel __instance)
    {
        try
        {
            var vm = __instance.FactionHeroSetting;
            if (vm == null || vm.AvailableEntries == null) return;

            bool spaceMarines = false;
            bool hasLion = false;
            int n = vm.AvailableEntries.Count;
            for (int i = 0; i < n; i++)
            {
                var t = vm.AvailableEntries[i].Text;
                if (t != null)
                {
                    if (t.StartsWith("unit_spm_")) spaceMarines = true;
                    if (t == LionCommanderPlugin.LionId) hasLion = true;
                }
            }
            if (!spaceMarines || hasLion) return;

            var entry = new DropDownImageEntry(LionCommanderPlugin.LionId, LionCommanderPlugin.LionIcon);
            vm.AvailableEntries.Add(entry);
            LionCommanderPlugin.Log.LogInfo("[lion-cmdr] added Lion to Space Marines hero list");
        }
        catch (System.Exception e)
        {
            LionCommanderPlugin.Log.LogError("[lion-cmdr] EX " + e);
        }
    }
}