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
using KingArt.Data;
using KingArt.ListWrapper;

[BepInPlugin("com.lion.eljonson.commander", "LionUnit", "1.0.0")]
public class LionUnitPlugin : BasePlugin
{
    public static ManualLogSource Logger;
    internal static LionDefinition CurrentDefinition { get; private set; }
    internal static System.Collections.Generic.HashSet<string> ChapterKeepIdentifiers { get; private set; }

    private static bool hasAttemptedDefinitionResolution;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> loggedDiagnostics =
        new(StringComparer.Ordinal);

    public override void Load()
    {
        Logger = ((BasePlugin)this).Log;
        var harmony = new Harmony("com.lion.eljonson.commander");
        harmony.CreateClassProcessor(typeof(Patch_RemoveLionUnit)).Patch();

        var registerProducerMethod = AccessTools.Method(
            typeof(ProductionSystem),
            nameof(ProductionSystem.RegisterProducer));
        if (registerProducerMethod == null)
        {
            Logger.LogWarning("[lion-unit] ProductionSystem.RegisterProducer is unavailable; Lion cannot be added to Chapter Keep production");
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
            Logger.LogInfo("[lion-unit] Chapter Keep build option hook installed");
        }

        Logger.LogInfo("[lion-unit] plugin loaded");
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
        Logger.LogInfo(
            $"[lion-unit] resolved Lion metadata: identifier='{definition.Identifier}', icon='{definition.Icon}', " +
            $"Chapter Keep structures=[{string.Join(", ", chapterKeepIdentifiers)}]");
        return true;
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
                Logger.LogWarning($"[lion-unit] '{structure.Identifier}' has no Unity system data");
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
                Logger.LogWarning($"[lion-unit] Lion unit data '{lionIdentifier}' not found");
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
                $"[lion-unit] '{structure.Identifier}' presentation build options: [{string.Join("; ", existingDescriptions)}]");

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
                $"[lion-unit] added the Lion presentation build option to '{structure.Identifier}' " +
                $"(system data {count} -> {systemData.Count})");
        }
        catch (Exception exception)
        {
            Logger.LogWarning(
                $"[lion-unit] could not add the Lion presentation build option to '{structure.Identifier}': {exception}");
        }
    }

    private static bool LogResolutionFailure(string reason)
    {
        CurrentDefinition = null;
        ChapterKeepIdentifiers = null;
        Logger.LogWarning($"[lion-unit] {reason}; skipping the Lion production option");
        return false;
    }
}

[HarmonyPatch(typeof(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel), "RefreshFactionHeroes")]
public class Patch_RemoveLionUnit
{
    private static void Postfix(Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel __instance)
    {
        if (__instance == null || !LionUnitPlugin.TryRefreshDefinition())
        {
            return;
        }

        var definition = LionUnitPlugin.CurrentDefinition;
        var heroSetting = __instance.FactionHeroSetting;
        if (heroSetting?.AvailableEntries != null)
        {
            for (int index = heroSetting.AvailableEntries.Count - 1; index >= 0; index--)
            {
                var entry = heroSetting.AvailableEntries[index];
                if (entry != null && entry.Text == definition.Identifier)
                {
                    heroSetting.AvailableEntries.RemoveAt(index);
                }
            }
        }

        var chosenHeroIdentifiers = __instance.AssignedSetupSlot?.BattleSetup?.ChosenHeroIdentifiers;
        if (chosenHeroIdentifiers == null)
        {
            return;
        }

        bool removedStaleSelection = false;
        for (int index = chosenHeroIdentifiers.Count - 1; index >= 0; index--)
        {
            if (chosenHeroIdentifiers[index] != definition.Identifier)
            {
                continue;
            }

            chosenHeroIdentifiers.RemoveAt(index);
            removedStaleSelection = true;
        }

        if (removedStaleSelection && LionUnitPlugin.ShouldLog("stale-commander-selection-removed"))
        {
            LionUnitPlugin.Logger.LogInfo(
                "[lion-unit] removed the Lion from a saved commander selection; he is available through Chapter Keep production");
        }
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
        var definition = LionUnitPlugin.CurrentDefinition;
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
            if (LionUnitPlugin.ShouldLog("add-failed:" + __1))
            {
                LionUnitPlugin.Logger.LogWarning(
                    $"[lion-unit] failed to add the Lion to Chapter Keep '{__1}' production: {exception}");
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
            || !LionUnitPlugin.TryRefreshDefinition())
        {
            return;
        }

        var definition = LionUnitPlugin.CurrentDefinition;
        if (LionUnitPlugin.ShouldLog("producer:" + structureIdentifier))
        {
            LionUnitPlugin.Logger.LogInfo(
                $"[lion-unit] producer '{structureIdentifier}' registered (entity={entityId}, slot={battleSlotId}, " +
                $"chapterKeep={LionUnitPlugin.ChapterKeepIdentifiers.Contains(structureIdentifier)})");
        }

        if (registeredOption.UnitIdentifier == definition.Identifier
            || !LionUnitPlugin.ChapterKeepIdentifiers.Contains(structureIdentifier)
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
            if (LionUnitPlugin.ShouldLog("not-registered:" + structureIdentifier))
            {
                LionUnitPlugin.Logger.LogWarning(
                    $"[lion-unit] the game did not register the Lion build option for Chapter Keep '{structureIdentifier}'");
            }

            return;
        }

        if (LionUnitPlugin.ShouldLog($"registered:{structureIdentifier}:{battleSlotId}"))
        {
            productionSystem.IsProductionProvider(entityId, out var providerId);
            productionSystem.TryGetProductionOptionModelId(providerId, definition.Identifier, out var optionId);
            var model = productionSystem.GetProductionOption(optionId);
            LionUnitPlugin.Logger.LogInfo(
                $"[lion-unit] added the Lion to Chapter Keep '{structureIdentifier}' production: entity={entityId}, slot={battleSlotId}, " +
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
            if (LionUnitPlugin.ShouldLog("template-missing:" + structureIdentifier))
            {
                LionUnitPlugin.Logger.LogWarning(
                    $"[lion-unit] Chapter Keep '{structureIdentifier}' has no unit build option to base the Lion on: [{string.Join("; ", diagnostics)}]");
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

        LionUnitPlugin.Logger.LogInfo(
            $"[lion-unit] Chapter Keep '{structureIdentifier}' build options: [{string.Join("; ", diagnostics)}]; " +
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
