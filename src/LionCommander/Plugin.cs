using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Data.Conditions;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Stratagem;
using KingArt.Data;
using KingArt.ListWrapper;

[BepInPlugin("com.lion.eljonson.commander", "LionCommander", "1.0.0")]
public class LionCommanderPlugin : BasePlugin
{
    public static ManualLogSource Logger;
    internal static LionDefinition CurrentDefinition { get; private set; }
    internal static System.Collections.Generic.HashSet<string> ChapterKeepIdentifiers { get; private set; }
    internal static System.Collections.Generic.HashSet<string> SpaceMarineUnitIdentifiers { get; private set; }

    internal static bool IsSpaceMarineUnitIdentifier(string identifier)
    {
        return identifier != null
            && SpaceMarineUnitIdentifiers != null
            && SpaceMarineUnitIdentifiers.Contains(identifier);
    }

    private static bool hasAttemptedDefinitionResolution;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> loggedDiagnostics =
        new(StringComparer.Ordinal);

    public override void Load()
    {
        Logger = ((BasePlugin)this).Log;
        var harmony = new Harmony("com.lion.eljonson.commander");
        harmony.CreateClassProcessor(typeof(Patch_AddLionCommanderEntry)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_SelectLionCommander)).Patch();

        var registerStratagemMethod = AccessTools.Method(
            typeof(StratagemSystem),
            nameof(StratagemSystem.RegisterStratagemToBattleSlot));
        if (registerStratagemMethod == null)
        {
            Logger.LogWarning("[lion-commander] StratagemSystem.RegisterStratagemToBattleSlot is unavailable; the Lion commander gets no command point abilities");
        }
        else
        {
            harmony.Patch(
                registerStratagemMethod,
                prefix: new HarmonyMethod(
                    typeof(Patch_GrantLionCommanderStratagems),
                    nameof(Patch_GrantLionCommanderStratagems.Prefix)),
                postfix: new HarmonyMethod(
                    typeof(Patch_GrantLionCommanderStratagems),
                    nameof(Patch_GrantLionCommanderStratagems.Postfix)));
            Logger.LogInfo("[lion-commander] commander ability hook installed");
        }

        var registerProducerMethod = AccessTools.Method(
            typeof(ProductionSystem),
            nameof(ProductionSystem.RegisterProducer));
        if (registerProducerMethod == null)
        {
            Logger.LogWarning("[lion-commander] ProductionSystem.RegisterProducer is unavailable; Lion cannot be added to Chapter Keep production");
        }
        else
        {
            harmony.Patch(
                registerProducerMethod,
                prefix: new HarmonyMethod(
                    typeof(Patch_AddLionBuildOption),
                    nameof(Patch_AddLionBuildOption.Prefix)),
                postfix: new HarmonyMethod(
                    typeof(Patch_AddLionBuildOption),
                    nameof(Patch_AddLionBuildOption.Postfix)));
            Logger.LogInfo("[lion-commander] Chapter Keep build option hook installed");
        }

        Logger.LogMessage("[lion-commander] plugin loaded");
    }

    internal static bool ShouldLog(string key)
    {
        return loggedDiagnostics.TryAdd(key, 0);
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

        var chapterKeepIdentifiers = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        var structureEntries = AbstractScriptableData<StructureData>.AllEntries();
        if (structureEntries != null)
        {
            foreach (var structure in structureEntries)
            {
                if (structure != null
                    && !string.IsNullOrWhiteSpace(structure.Identifier)
                    && LionChapterKeepResolver.IsChapterKeep(
                        structure.DisplayName,
                        structure.Faction == Faction.SpaceMarine))
                {
                    chapterKeepIdentifiers.Add(structure.Identifier);
                    EnsurePresentationBuildOption(structure, definition.Identifier);
                }
            }
        }

        if (chapterKeepIdentifiers.Count == 0)
        {
            return LogResolutionFailure("could not find the Space Marines Chapter Keep structure data");
        }

        CurrentDefinition = definition;
        ChapterKeepIdentifiers = chapterKeepIdentifiers;
        SpaceMarineUnitIdentifiers = spaceMarineUnitIdentifiers;
        Logger.LogMessage(
            $"[lion-commander] resolved Lion metadata: identifier='{definition.Identifier}', icon='{definition.Icon}', " +
            $"Chapter Keep structures=[{string.Join(", ", chapterKeepIdentifiers)}]");
        LogInheritedCommanderAbilities(definition.Identifier);
        return true;
    }

    private static void LogInheritedCommanderAbilities(string lionIdentifier)
    {
        try
        {
            var connectedHeroes = Patch_GrantLionCommanderStratagems.GetConnectedHeroes();
            if (connectedHeroes == null)
            {
                Logger.LogWarning("[lion-commander] command point ability data is not loaded yet; abilities are reported when a battle starts");
                return;
            }

            var byCommander = new System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.List<string>>(StringComparer.Ordinal);
            foreach (var pair in connectedHeroes)
            {
                if (LionCommanderStratagems.GetSkipReason(lionIdentifier, pair.Key, pair.Value, SpaceMarineUnitIdentifiers) != null)
                {
                    continue;
                }

                if (!byCommander.TryGetValue(pair.Value, out var abilities))
                {
                    abilities = new System.Collections.Generic.List<string>();
                    byCommander[pair.Value] = abilities;
                }

                abilities.Add(pair.Key);
            }

            if (byCommander.Count == 0)
            {
                Logger.LogWarning("[lion-commander] found no other Space Marines commander abilities for the Lion commander");
                return;
            }

            var parts = new System.Collections.Generic.List<string>();
            int total = 0;
            foreach (var pair in byCommander)
            {
                pair.Value.Sort(StringComparer.Ordinal);
                total += pair.Value.Count;
                parts.Add($"{pair.Key}: {string.Join(", ", pair.Value)}");
            }

            Logger.LogMessage(
                $"[lion-commander] as commander the Lion inherits {total} command point abilities from {byCommander.Count} commanders " +
                "(plus the abilities every commander has, and other mods' call-ins whitelisted for the slot)");
            foreach (var part in parts)
            {
                Logger.LogInfo($"[lion-commander]   {part}");
            }
        }
        catch (Exception exception)
        {
            Logger.LogWarning($"[lion-commander] could not list the Lion commander's abilities: {exception.Message}");
        }
    }

    // The production UI builds its tiles from the structure's Unity-side build options,
    // so the Lion must also exist there, not only in the simulation producer.
    private static void EnsurePresentationBuildOption(StructureData structure, string lionIdentifier)
    {
        try
        {
            var systemData = structure.UnitySystemData;
            if (systemData == null)
            {
                Logger.LogWarning($"[lion-commander] '{structure.Identifier}' has no Unity system data");
                return;
            }

            UnitData lionUnitData = null;
            foreach (var unitData in AbstractScriptableData<UnitData>.AllEntries())
            {
                if (unitData != null && unitData.Identifier == lionIdentifier)
                {
                    lionUnitData = unitData;
                    break;
                }
            }

            if (lionUnitData == null)
            {
                Logger.LogWarning($"[lion-commander] Lion unit data '{lionIdentifier}' not found");
                return;
            }

            int count = systemData.Count;
            var existingDescriptions = new System.Collections.Generic.List<string>();
            for (int index = 0; index < count; index++)
            {
                var existing = systemData[index]?.TryCast<UnitBuildOptionData>();
                if (existing == null)
                {
                    continue;
                }

                if (existing.Unit != null && existing.Unit.Identifier == lionIdentifier)
                {
                    return;
                }

                existingDescriptions.Add(
                    $"{existing.Unit?.Identifier}(id='{existing.Id}', sim={existing.SimulationData?.UnitIdentifier ?? "null"})");
            }

            Logger.LogInfo(
                $"[lion-commander] '{structure.Identifier}' presentation build options: [{string.Join("; ", existingDescriptions)}]");

            var option = new UnitBuildOptionData
            {
                Id = $"{structure.Identifier}.{lionIdentifier}",
                SimulationData = Patch_AddLionBuildOption.GetSharedSimulationData(structure.Identifier, lionIdentifier),
                Unit = lionUnitData,
                Conditions = new KingArt.ListWrapper.ConditionDataList(),
                UnitBuiltEffects = new KingArt.ListWrapper.ActionDataList(),
                ConditionalBuffs = new KingArt.Data.ConditionalBuffProductionDataList(),
                HideIfConditionsFail = false,
                AlwaysHide = false,
            };
            systemData.Add(option.Cast<IAbstractSystemData>());
            Logger.LogInfo(
                $"[lion-commander] added the Lion presentation build option to '{structure.Identifier}' " +
                $"(system data {count} -> {systemData.Count})");
        }
        catch (Exception exception)
        {
            Logger.LogWarning(
                $"[lion-commander] could not add the Lion presentation build option to '{structure.Identifier}': {exception}");
        }
    }

    private static bool LogResolutionFailure(string reason)
    {
        CurrentDefinition = null;
        ChapterKeepIdentifiers = null;
        SpaceMarineUnitIdentifiers = null;
        Logger.LogWarning($"[lion-commander] {reason}; skipping the Lion production option");
        return false;
    }
}

[HarmonyPatch(typeof(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel), "RefreshFactionHeroes")]
public class Patch_AddLionCommanderEntry
{
    private static void Postfix(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel __instance)
    {
        var entries = __instance?.FactionHeroSetting?.AvailableEntries;
        if (entries == null || !LionCommanderPlugin.TryRefreshDefinition())
        {
            return;
        }

        var definition = LionCommanderPlugin.CurrentDefinition;
        bool spaceMarines = false;
        for (int index = 0; index < entries.Count; index++)
        {
            var text = entries[index]?.Text;
            if (text == definition.Identifier)
            {
                return;
            }

            if (LionCommanderPlugin.IsSpaceMarineUnitIdentifier(text))
            {
                spaceMarines = true;
            }
        }

        if (!spaceMarines)
        {
            return;
        }

        entries.Add(new KingArt.Ui.Public.MVVM.DropDownImageEntry(definition.Identifier, definition.Icon));
        if (LionCommanderPlugin.ShouldLog("commander-entry-added"))
        {
            LionCommanderPlugin.Logger.LogMessage("[lion-commander] added the Lion to the Space Marines commander list");
        }
    }
}

[HarmonyPatch(typeof(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel), "OnFactionHeroChanged")]
public class Patch_SelectLionCommander
{
    private static bool Prefix(
        Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel __instance,
        KingArt.Ui.Public.MVVM.DropDownImageEntry __0)
    {
        var definition = LionCommanderPlugin.CurrentDefinition;
        if (definition == null || __0 == null || __0.Text != definition.Identifier)
        {
            return true;
        }

        var setupSlot = __instance.AssignedSetupSlot;
        if (setupSlot == null)
        {
            LionCommanderPlugin.Logger.LogWarning("[lion-commander] cannot select the Lion as commander: the setup slot is missing");
            return false;
        }

        setupSlot.ChangeFactionHero(definition.Identifier);
        var battleSetupSlot = setupSlot.BattleSetup;
        if (battleSetupSlot == null)
        {
            LionCommanderPlugin.Logger.LogWarning("[lion-commander] cannot select the Lion as commander: the battle setup slot is missing");
            return false;
        }

        if (battleSetupSlot.ChosenHeroIdentifiers == null)
        {
            battleSetupSlot.ChosenHeroIdentifiers = new Il2CppSystem.Collections.Generic.List<string>();
        }

        if (!battleSetupSlot.ChosenHeroIdentifiers.Contains(definition.Identifier))
        {
            battleSetupSlot.ChosenHeroIdentifiers.Add(definition.Identifier);
        }

        LionCommanderPlugin.Logger.LogMessage(
            $"[lion-commander] Lion selected as commander for battle slot {battleSetupSlot.BattleSlotId}");
        return false;
    }
}

// The game offers the faction's command point abilities to the Lion's slot, but registers a hero-linked
// ability only when it is whitelisted for the slot and its hero is one of the slot's chosen commanders.
// For the Lion, the prefix whitelists the other Space Marines commanders' abilities and counts their hero
// as chosen only while the game registers that ability; the postfix restores the chosen commanders.
public class Patch_GrantLionCommanderStratagems
{
    private static System.Collections.Generic.Dictionary<string, string> connectedHeroes;

    internal static void Prefix(string __0, BattleSlot __1, ref string __state)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(__0)
                || __1?.StratagemWhitelist == null
                || __1.ChosenHeroIdentifiers == null
                || !LionCommanderPlugin.TryRefreshDefinition())
            {
                return;
            }

            string connectedHero = GetConnectedHero(__0);
            var chosenHeroes = ToManaged(__1.ChosenHeroIdentifiers);
            string lionIdentifier = LionCommanderPlugin.CurrentDefinition.Identifier;
            if (!LionCommanderStratagems.IsLionChosen(chosenHeroes, lionIdentifier))
            {
                return;
            }

            string skipReason = LionCommanderStratagems.GetSkipReason(
                lionIdentifier,
                __0,
                connectedHero,
                LionCommanderPlugin.SpaceMarineUnitIdentifiers);
            if (skipReason != null)
            {
                if (LionCommanderPlugin.ShouldLog($"stratagem-skipped:{__1.Id}:{__0}"))
                {
                    LionCommanderPlugin.Logger.LogInfo(
                        $"[lion-commander] Lion commander in slot {__1.Id}: ability '{__0}' left to the game: {skipReason}");
                }

                return;
            }

            if (!__1.ChosenHeroIdentifiers.Contains(connectedHero))
            {
                __1.ChosenHeroIdentifiers.Add(connectedHero);
                __state = connectedHero;
            }

            if (!IsWhitelisted(__1, __0))
            {
                __1.StratagemWhitelist.Add(new KingArt.BattleLib.Config.StratagemWhitelistEntry(
                    __0,
                    KingArt.BattleLib.Actors.Stratagem.StratagemActor.StratagemLockStatus.Visible));
            }

            if (LionCommanderPlugin.ShouldLog($"stratagem-granted:{__1.Id}:{__0}"))
            {
                LionCommanderPlugin.Logger.LogMessage(
                    $"[lion-commander] Lion commander in slot {__1.Id}: granted command point ability '{__0}' of '{connectedHero}'");
            }
        }
        catch (Exception exception)
        {
            if (LionCommanderPlugin.ShouldLog("stratagem-grant-failed"))
            {
                LionCommanderPlugin.Logger.LogWarning($"[lion-commander] failed to grant a command point ability to the Lion: {exception}");
            }
        }
    }

    internal static void Postfix(BattleSlot __1, string __state)
    {
        if (__state == null)
        {
            return;
        }

        try
        {
            __1?.ChosenHeroIdentifiers?.Remove(__state);
        }
        catch (Exception exception)
        {
            LionCommanderPlugin.Logger.LogWarning($"[lion-commander] failed to restore the Lion slot's chosen commanders: {exception}");
        }
    }

    private static bool IsWhitelisted(BattleSlot slot, string stratagemIdentifier)
    {
        var enumerator = slot.StratagemWhitelist.GetEnumerator();
        while (enumerator.MoveNext())
        {
            if (enumerator.Current?.Identifier == stratagemIdentifier)
            {
                return true;
            }
        }

        return false;
    }

    internal static string GetConnectedHero(string stratagemIdentifier)
    {
        if (connectedHeroes == null)
        {
            var map = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);
            var all = AbstractScriptableData<StratagemData>.AllEntries();
            if (all != null)
            {
                foreach (var stratagem in all)
                {
                    if (stratagem == null || string.IsNullOrWhiteSpace(stratagem.Identifier))
                    {
                        continue;
                    }

                    string hero = stratagem.SimulationData?.ConnectedHeroIdentifier;
                    if (string.IsNullOrWhiteSpace(hero))
                    {
                        hero = stratagem.ConnectedHero?.Identifier;
                    }

                    map[stratagem.Identifier] = hero;
                }
            }

            if (map.Count > 0)
            {
                connectedHeroes = map;
            }
        }

        return connectedHeroes != null && connectedHeroes.TryGetValue(stratagemIdentifier, out var connected)
            ? connected
            : null;
    }

    internal static System.Collections.Generic.IReadOnlyDictionary<string, string> GetConnectedHeroes()
    {
        GetConnectedHero(string.Empty);
        return connectedHeroes;
    }

    private static System.Collections.Generic.List<string> ToManaged(Il2CppSystem.Collections.Generic.List<string> list)
    {
        var result = new System.Collections.Generic.List<string>();
        for (int index = 0; list != null && index < list.Count; index++)
        {
            result.Add(list[index]);
        }

        return result;
    }
}
// The game creates a Chapter Keep's production options by calling RegisterProducer once for every
// UnitBuildOptionSimulationData owned by the structure. Registering one more option for the Lion
// through the same call lets the game build the production model, the option actor and the UI tile.
public class Patch_AddLionBuildOption
{
    private static readonly System.Collections.Generic.Dictionary<string, UnitBuildOptionSimulationData> lionBuildOptions =
        new(StringComparer.Ordinal);

    internal static bool Prefix(ProductionSystem __instance, int __0, UnitBuildOptionSimulationData __3)
    {
        var definition = LionCommanderPlugin.CurrentDefinition;
        if (__instance == null || __3 == null || definition == null || __3.UnitIdentifier != definition.Identifier)
        {
            return true;
        }

        return !HasLionOption(__instance, __0, definition.Identifier);
    }

    internal static void Postfix(
        ProductionSystem __instance,
        int __0,
        string __1,
        BattleSlotId __2,
        UnitBuildOptionSimulationData __3)
    {
        try
        {
            AddLionOption(__instance, __0, __1, __2, __3);
        }
        catch (Exception exception)
        {
            if (LionCommanderPlugin.ShouldLog("add-failed:" + __1))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-commander] failed to add the Lion to Chapter Keep '{__1}' production: {exception}");
            }
        }
    }

    private static void AddLionOption(
        ProductionSystem productionSystem,
        int entityId,
        string structureIdentifier,
        BattleSlotId battleSlotId,
        UnitBuildOptionSimulationData registeredOption)
    {
        if (productionSystem == null
            || registeredOption == null
            || string.IsNullOrWhiteSpace(structureIdentifier)
            || !LionCommanderPlugin.TryRefreshDefinition())
        {
            return;
        }

        var definition = LionCommanderPlugin.CurrentDefinition;
        if (LionCommanderPlugin.ShouldLog("producer:" + structureIdentifier))
        {
            LionCommanderPlugin.Logger.LogInfo(
                $"[lion-commander] producer '{structureIdentifier}' registered (entity={entityId}, slot={battleSlotId}, " +
                $"chapterKeep={LionCommanderPlugin.ChapterKeepIdentifiers.Contains(structureIdentifier)})");
        }

        if (registeredOption.UnitIdentifier == definition.Identifier
            || !LionCommanderPlugin.ChapterKeepIdentifiers.Contains(structureIdentifier)
            || HasLionOption(productionSystem, entityId, definition.Identifier))
        {
            return;
        }

        var lionOption = GetOrCreateLionBuildOption(structureIdentifier, definition.Identifier);
        if (lionOption == null)
        {
            return;
        }

        productionSystem.RegisterProducer(entityId, structureIdentifier, battleSlotId, lionOption);
        if (!HasLionOption(productionSystem, entityId, definition.Identifier))
        {
            if (LionCommanderPlugin.ShouldLog("not-registered:" + structureIdentifier))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-commander] the game did not register the Lion build option for Chapter Keep '{structureIdentifier}'");
            }

            return;
        }

        if (LionCommanderPlugin.ShouldLog($"registered:{structureIdentifier}:{battleSlotId}"))
        {
            productionSystem.IsProductionProvider(entityId, out var providerId);
            productionSystem.TryGetProductionOptionModelId(providerId, definition.Identifier, out var optionId);
            var model = productionSystem.GetProductionOption(optionId);
            LionCommanderPlugin.Logger.LogMessage(
                $"[lion-commander] added the Lion to Chapter Keep '{structureIdentifier}' production: entity={entityId}, slot={battleSlotId}, " +
                $"option={optionId}, status={model?.Status}, limited={model?.IsLimitedUnit}");
        }
    }

    private static bool HasLionOption(ProductionSystem productionSystem, int entityId, string lionIdentifier)
    {
        return productionSystem.IsProductionProvider(entityId, out var providerId)
            && productionSystem.TryGetProductionOptionModelId(providerId, lionIdentifier, out _);
    }

    private static readonly System.Collections.Generic.Dictionary<string, UnitBuildOptionSimulationData> sharedSimulationData =
        new(StringComparer.Ordinal);

    // The presentation option and the simulation producer share one simulation data object,
    // because the production UI links presentation options to simulation options through it.
    internal static UnitBuildOptionSimulationData GetSharedSimulationData(string structureIdentifier, string lionIdentifier)
    {
        if (!sharedSimulationData.TryGetValue(structureIdentifier, out var data))
        {
            data = new UnitBuildOptionSimulationData();
            data.UnitIdentifier = lionIdentifier;
            data.SpawnsBuildingInsteadOfUnit = false;
            data.Conditions = new Il2CppReferenceArray<AbstractConditionData>(0);
            data.UnitBuiltEffects = new Il2CppReferenceArray<KingArt.BattleLib.Data.AbstractActionConfigData>(0);
            data.ConditionalBuffs = new Il2CppReferenceArray<ConditionalBuffProductionOptionSimulationData>(0);
            data._OwnerIdentifier_k__BackingField = structureIdentifier;
            sharedSimulationData[structureIdentifier] = data;
        }

        return data;
    }

    private static UnitBuildOptionSimulationData GetOrCreateLionBuildOption(
        string structureIdentifier,
        string lionIdentifier)
    {
        if (lionBuildOptions.TryGetValue(structureIdentifier, out var cached))
        {
            return cached;
        }

        var keepOptions = KingArt.BattleLib.Data.AbstractSystemData<UnitBuildOptionSimulationData>.AllEntries(structureIdentifier);
        var templates = new System.Collections.Generic.Dictionary<string, UnitBuildOptionSimulationData>(StringComparer.Ordinal);
        var candidates = new System.Collections.Generic.List<LionBuildOptionCandidate>();
        var diagnostics = new System.Collections.Generic.List<string>();
        for (int index = 0; keepOptions != null && index < keepOptions.Count; index++)
        {
            var option = keepOptions[index];
            if (option == null || string.IsNullOrWhiteSpace(option.UnitIdentifier))
            {
                continue;
            }

            float totalCost = 0;
            var costs = option.BuildCost;
            for (int costIndex = 0; costs != null && costIndex < costs.Length; costIndex++)
            {
                totalCost += costs[costIndex].Amount;
            }

            templates[option.UnitIdentifier] = option;
            candidates.Add(new LionBuildOptionCandidate(
                option.UnitIdentifier,
                option.SpawnsBuildingInsteadOfUnit,
                totalCost));
            diagnostics.Add(
                $"{option.UnitIdentifier}(cost={totalCost}, time={option.BuildTime}, building={option.SpawnsBuildingInsteadOfUnit}, " +
                $"conditions={DescribeTypes(option.Conditions)}, effects={DescribeTypes(option.UnitBuiltEffects)})");
        }

        if (!LionBuildOptionTemplateSelector.TrySelect(candidates, lionIdentifier, out var templateIdentifier)
            || !templates.TryGetValue(templateIdentifier, out var template))
        {
            if (LionCommanderPlugin.ShouldLog("template-missing:" + structureIdentifier))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-commander] Chapter Keep '{structureIdentifier}' has no unit build option to base the Lion on: [{string.Join("; ", diagnostics)}]");
            }

            return null;
        }

        var lionOption = GetSharedSimulationData(structureIdentifier, lionIdentifier);
        lionOption._buildTime = template._buildTime;
        lionOption._buildCost = template._buildCost;
        lionOption._skirmishOverrides = template._skirmishOverrides;
        lionOption.UnitRefundsCostOnDeath = template.UnitRefundsCostOnDeath;
        lionOption.SpawnsBuildingInsteadOfUnit = false;
        lionOption.Conditions = new Il2CppReferenceArray<AbstractConditionData>(0);
        lionOption.UnitBuiltEffects = new Il2CppReferenceArray<KingArt.BattleLib.Data.AbstractActionConfigData>(0);
        lionOption.ConditionalBuffs = new Il2CppReferenceArray<ConditionalBuffProductionOptionSimulationData>(0);
        lionOption._OwnerIdentifier_k__BackingField = structureIdentifier;
        lionBuildOptions[structureIdentifier] = lionOption;

        LionCommanderPlugin.Logger.LogInfo(
            $"[lion-commander] Chapter Keep '{structureIdentifier}' build options: [{string.Join("; ", diagnostics)}]; " +
            $"the Lion uses the costs of '{templateIdentifier}'");
        return lionOption;
    }

    private static string DescribeTypes<T>(Il2CppReferenceArray<T> items)            where T : Il2CppSystem.Object
    {
        if (items == null || items.Length == 0)
        {
            return "none";
        }

        var names = new System.Collections.Generic.List<string>();
        foreach (var item in items)
        {
            names.Add(item == null ? "null" : item.GetIl2CppType().Name);
        }

        return string.Join("+", names);
    }
}
