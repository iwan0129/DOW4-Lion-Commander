using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Factions;
using KingArt.Data;
using KingArt.ListWrapper;
using Assets.Code.UI.com.kingart.dow.ui.Party;
using KingArt.Ui.Public.MVVM;

[BepInPlugin("com.lion.eljonson.commander", "LionCommander", "1.0.0")]
public class LionCommanderPlugin : BasePlugin
{
    public static ManualLogSource Logger;
    internal static LionDefinition CurrentDefinition { get; private set; }
    internal static System.Collections.Generic.HashSet<string> SpaceMarineUnitIdentifiers { get; private set; }

    private static bool hasAttemptedDefinitionResolution;

    public override void Load()
    {
        Logger = ((BasePlugin)this).Log;
        var harmony = new Harmony("com.lion.eljonson.commander");
        harmony.CreateClassProcessor(typeof(Patch_RefreshFactionHeroes)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_OnFactionHeroChanged)).Patch();
        Logger.LogInfo("[lion-cmdr] plugin loaded");
    }

    internal static bool TryRefreshDefinition()
    {
        if (hasAttemptedDefinitionResolution)
        {
            return CurrentDefinition != null;
        }

        hasAttemptedDefinitionResolution = true;
        try
        {
            return TryResolveDefinitionFromGameData();
        }
        catch (TypeInitializationException exception)
        {
            return LogResolutionFailure(
                $"game metadata initialization failed ({exception.GetType().Name}: {exception.Message})");
        }
        catch (TypeLoadException exception)
        {
            return LogResolutionFailure(
                $"game metadata type could not be loaded ({exception.GetType().Name}: {exception.Message})");
        }
        catch (MissingMemberException exception)
        {
            return LogResolutionFailure(
                $"game metadata API changed ({exception.GetType().Name}: {exception.Message})");
        }
    }

    private static bool TryResolveDefinitionFromGameData()
    {
        var candidates = new System.Collections.Generic.List<LionDefinitionCandidate>();
        var spaceMarineUnitIdentifiers = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        var unitDataEntries = AbstractScriptableData<UnitData>.AllEntries();
        if (unitDataEntries == null)
        {
            return LogResolutionFailure("unit configuration data is unavailable");
        }

        foreach (var unitData in unitDataEntries)
        {
            if (unitData == null)
            {
                continue;
            }

            bool isSpaceMarine = unitData.Faction == Faction.SpaceMarine;
            if (isSpaceMarine && !string.IsNullOrWhiteSpace(unitData.Identifier))
            {
                spaceMarineUnitIdentifiers.Add(unitData.Identifier);
            }

            if (!LionDefinitionResolver.MatchesLionIdentity(unitData.DisplayName, isSpaceMarine))
            {
                continue;
            }

            var uiData = SystemDataListUtil.FindDerivedOrNull<UIEntityData>(unitData.UnitySystemData);
            candidates.Add(new LionDefinitionCandidate(
                unitData.Identifier,
                unitData.DisplayName,
                isSpaceMarine: true,
                uiData == null ? null : uiData.CardSquareIdentifier));
        }

        if (!LionDefinitionResolver.TryResolve(candidates, out var definition))
        {
            return LogResolutionFailure(
                "could not find exactly one Space Marines unit named Lion El'Jonson with complete UI icon metadata");
        }

        CurrentDefinition = definition;
        SpaceMarineUnitIdentifiers = spaceMarineUnitIdentifiers;
        Logger.LogInfo(
            $"[lion-cmdr] resolved Lion metadata: identifier='{definition.Identifier}', icon='{definition.Icon}'");
        return true;
    }

    internal static bool IsSpaceMarineUnitIdentifier(string identifier)
    {
        return identifier != null
            && SpaceMarineUnitIdentifiers != null
            && SpaceMarineUnitIdentifiers.Contains(identifier);
    }

    private static bool LogResolutionFailure(string reason)
    {
        CurrentDefinition = null;
        Logger.LogWarning($"[lion-cmdr] {reason}; skipping the Lion hero entry");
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
            return true;
        }

        LionCommanderPlugin.Logger.LogInfo($"[lion-cmdr] Lion selected for battle slot {battleSlotId}");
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

        if (!LionSelection.AddLionIdentifier(battleSetupSlot.ChosenHeroIdentifiers, definition.Identifier))
        {
            LionCommanderPlugin.Logger.LogWarning(
                $"[lion-cmdr] unable to add Lion identifier to battle setup slot {battleSlotId}");
            return false;
        }

        LionCommanderPlugin.Logger.LogInfo(
            $"[lion-cmdr] added Lion identifier to battle setup slot {battleSlotId}");
        return false;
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

            if (LionCommanderPlugin.IsSpaceMarineUnitIdentifier(text))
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
    internal static bool HasLionIdentifier(List<string> identifiers, string lionIdentifier)
    {
        if (identifiers == null || string.IsNullOrWhiteSpace(lionIdentifier))
        {
            return false;
        }

        return identifiers.Contains(lionIdentifier);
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