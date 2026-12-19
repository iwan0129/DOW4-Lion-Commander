using System;
using System.Reflection;
using Assets.Code.Gameplay.Heroes;
using Assets.Code.GameSetup;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Factions;
using KingArt.Data;
using Assets.Code.UI.com.kingart.dow.ui.Party;
using KingArt.Ui.Public.MVVM;

[BepInPlugin("com.lion.eljonson.commander", "LionCommander", "1.0.0")]
public class LionCommanderPlugin : BasePlugin
{
    public static ManualLogSource Logger;
    internal static LionDefinition CurrentDefinition { get; private set; }

    private static bool hasLoggedResolutionFailure;

    public override void Load()
    {
        Logger = ((BasePlugin)this).Log;
        var harmony = new Harmony("com.lion.eljonson.commander");
        harmony.CreateClassProcessor(typeof(Patch_RefreshFactionHeroes)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_OnFactionHeroChanged)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_OnFactionChanged)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_BattleSlotActorChosenHeroIdentifiers)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_RegisterFactionHeroes)).Patch();
        Logger.LogInfo("[lion-cmdr] plugin loaded");
    }

    internal static bool TryRefreshDefinition()
    {
        var candidates = new System.Collections.Generic.List<LionDefinitionCandidate>();
        var unitDataEntries = AbstractScriptableData<UnitData>.AllEntries();
        if (unitDataEntries == null)
        {
            return LogResolutionFailure();
        }

        foreach (var unitData in unitDataEntries)
        {
            if (unitData == null
                || !LionDefinitionResolver.MatchesLionIdentity(
                    unitData.DisplayName,
                    unitData.Faction == Faction.SpaceMarine))
            {
                continue;
            }

            var uiData = KingArt.Data.AbstractSystemData<UIEntitySimulationData>
                .GetFirstEntry<UIEntityData>(unitData.Identifier) as UIEntityData;
            candidates.Add(new LionDefinitionCandidate(
                unitData.Identifier,
                unitData.DisplayName,
                isSpaceMarine: true,
                uiData == null ? null : uiData.CardSquareIdentifier));
        }

        if (!LionDefinitionResolver.TryResolve(candidates, out var definition))
        {
            return LogResolutionFailure();
        }

        CurrentDefinition = definition;
        hasLoggedResolutionFailure = false;
        return true;
    }

    private static bool LogResolutionFailure()
    {
        CurrentDefinition = null;
        if (!hasLoggedResolutionFailure)
        {
            Logger.LogWarning(
                "[lion-cmdr] unable to resolve a unique Lion unit with complete Space Marines UI metadata; skipping the hero entry");
            hasLoggedResolutionFailure = true;
        }

        return false;
    }
}

[HarmonyPatch(typeof(PlayerSlotViewModel), "OnFactionHeroChanged")]
public class Patch_OnFactionHeroChanged
{
    private static bool Prefix(PlayerSlotViewModel __instance, DropDownImageEntry __0)
    {
        var battleSlotId = __instance.AssignedBattleSlotId;
        var definition = LionCommanderPlugin.CurrentDefinition;
        if (definition == null || __0 == null || __0.Text != definition.Identifier)
        {
            LionSelection.SelectedSlots.Clear(battleSlotId);
            return true;
        }

        LionSelection.SelectedSlots.SelectLion(battleSlotId);
        var setupSlot = __instance.AssignedSetupSlot;
        if (setupSlot == null)
        {
            LionCommanderPlugin.Logger.LogWarning("[lion-cmdr] unable to apply Lion selection: setup slot is missing");
            return false;
        }

        setupSlot.ChangeFactionHero(definition.Identifier);
        var battleSetupSlot = setupSlot.BattleSetup;
        if (battleSetupSlot == null)
        {
            LionCommanderPlugin.Logger.LogWarning("[lion-cmdr] unable to write Lion selection to battle setup slot");
            return false;
        }

        if (battleSetupSlot.ChosenHeroIdentifiers == null)
        {
            battleSetupSlot.ChosenHeroIdentifiers = new List<string>();
        }

        LionSelection.AddLionIdentifier(battleSetupSlot.ChosenHeroIdentifiers, definition.Identifier);
        return false;
    }
}

[HarmonyPatch(typeof(PlayerSlotViewModel), "OnFactionChanged")]
public class Patch_OnFactionChanged
{
    private static void Prefix(PlayerSlotViewModel __instance)
    {
        LionSelection.SelectedSlots.Clear(__instance.AssignedBattleSlotId);
    }
}

[HarmonyPatch(typeof(BattleSlotActor), "set_ChosenHeroIdentifiers")]
public class Patch_BattleSlotActorChosenHeroIdentifiers
{
    private static void Prefix(BattleSlotActor __instance, ref List<string> __0)
    {
        if (__0 == null && LionSelection.SelectedSlots.IsLionSelected(__instance.BattleSlotId))
        {
            __0 = new List<string>();
        }
    }

    private static void Postfix(BattleSlotActor __instance, List<string> __0)
    {
        if (!LionSelection.SelectedSlots.IsLionSelected(__instance.BattleSlotId))
        {
            return;
        }

        var definition = LionCommanderPlugin.CurrentDefinition;
        if (definition == null || !LionSelection.AddLionIdentifier(__0, definition.Identifier))
        {
            LionCommanderPlugin.Logger.LogWarning("[lion-cmdr] unable to write Lion selection to battle slot actor");
        }
    }
}

[HarmonyPatch(typeof(HeroSystem), "RegisterFactionHeroes")]
public class Patch_RegisterFactionHeroes
{
    private static readonly MethodInfo TryRegisterHeroMethod =
        AccessTools.Method(typeof(HeroSystem), "TryRegisterHero")
        ?? throw new MissingMethodException(typeof(HeroSystem).FullName, "TryRegisterHero");

    private static void Postfix(HeroSystem __instance, BattleSetup __1)
    {
        var definition = LionCommanderPlugin.CurrentDefinition;
        if (__1 == null || definition == null)
        {
            return;
        }

        foreach (var selectedSlot in LionSelection.SelectedSlots.SelectedSlots)
        {
            if (!__1.TryGetBattleSlotByID(selectedSlot, out var battleSetupSlot)
                || battleSetupSlot == null
                || !LionSelection.SelectedSlots.ShouldRegisterHero(
                    selectedSlot,
                    LionSelection.HasLionIdentifier(
                        battleSetupSlot.ChosenHeroIdentifiers,
                        definition.Identifier)))
            {
                continue;
            }

            var registered = TryRegisterHeroMethod.Invoke(
                __instance,
                new object[] { selectedSlot, definition.Identifier, definition.Identifier });
            if (registered is bool result && !result)
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] unable to register Lion hero mapping for battle slot {selectedSlot}");
            }
        }
    }
}

[HarmonyPatch(typeof(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel), "RefreshFactionHeroes")]
public class Patch_RefreshFactionHeroes
{
    private static void Postfix(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel __instance)
    {
        var vm = __instance.FactionHeroSetting;
        if (vm == null || vm.AvailableEntries == null)
        {
            return;
        }

        if (!LionCommanderPlugin.TryRefreshDefinition())
        {
            return;
        }

        var definition = LionCommanderPlugin.CurrentDefinition;
        bool spaceMarines = false;
        bool hasLion = false;
        int n = vm.AvailableEntries.Count;
        for (int i = 0; i < n; i++)
        {
            var text = vm.AvailableEntries[i].Text;
            if (text == null)
            {
                continue;
            }

            if (text.StartsWith("unit_spm_"))
            {
                spaceMarines = true;
            }

            if (text == definition.Identifier)
            {
                hasLion = true;
            }
        }

        if (!spaceMarines || hasLion)
        {
            return;
        }

        vm.AvailableEntries.Add(new DropDownImageEntry(definition.Identifier, definition.Icon));
        LionCommanderPlugin.Logger.LogInfo("[lion-cmdr] added Lion to Space Marines hero list");
    }
}

internal static class LionSelection
{
    internal static readonly LionSelectionState<BattleSlotId> SelectedSlots = new();

    internal static bool HasLionIdentifier(List<string> identifiers, string lionIdentifier)
    {
        if (identifiers == null)
        {
            return false;
        }

        for (int i = 0; i < identifiers.Count; i++)
        {
            if (identifiers[i] == lionIdentifier)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool AddLionIdentifier(List<string> identifiers, string lionIdentifier)
    {
        if (identifiers == null || string.IsNullOrWhiteSpace(lionIdentifier))
        {
            return false;
        }

        if (!HasLionIdentifier(identifiers, lionIdentifier))
        {
            identifiers.Add(lionIdentifier);
        }

        return true;
    }
}