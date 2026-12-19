using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using KingArt.BattleLib.Actors.Production;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.Data;
using KingArt.ListWrapper;
using Assets.Code.UI.com.kingart.dow.ui.Party;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.Ui.Public.MVVM;

[BepInPlugin("com.lion.eljonson.commander", "LionCommander", "1.0.0")]
public class LionCommanderPlugin : BasePlugin
{
    public static ManualLogSource Logger;
    internal static LionDefinition CurrentDefinition { get; private set; }
    internal static UnitData CurrentLionUnitData { get; private set; }
    internal static UIEntityData CurrentLionUiEntityData { get; private set; }
    internal static System.Collections.Generic.HashSet<string> SpaceMarineUnitIdentifiers { get; private set; }
    internal static readonly LionSelectionState SelectedSlots = new();

    private static bool hasAttemptedDefinitionResolution;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> missingProductionModels =
        new(StringComparer.Ordinal);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> enabledProductionProviders =
        new(StringComparer.Ordinal);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> productionDiagnostics =
        new(StringComparer.Ordinal);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<
        int,
        (ProductionOptionId OptionId, string BattleSlotId)> lionProductionOptionsByEntity = new();

    public override void Load()
    {
        Logger = ((BasePlugin)this).Log;
        var harmony = new Harmony("com.lion.eljonson.commander");
        harmony.CreateClassProcessor(typeof(Patch_RefreshFactionHeroes)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_OnFactionHeroChanged)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_OnFactionChanged)).Patch();
        var productionOptionsMethod = AccessTools.Method(
            typeof(ProductionSystem),
            nameof(ProductionSystem.GetAvailableProductionOptionsFill));
        if (productionOptionsMethod == null)
        {
            Logger.LogWarning("[lion-cmdr] production option hook is unavailable; Lion cannot be added to building production");
        }
        else
        {
            harmony.Patch(
                productionOptionsMethod,
                prefix: new HarmonyMethod(
                    typeof(Patch_ExposeLionProductionOption),
                    nameof(Patch_ExposeLionProductionOption.Prefix)),
                postfix: new HarmonyMethod(
                    typeof(Patch_ExposeLionProductionOption),
                    nameof(Patch_ExposeLionProductionOption.Postfix)));
            Logger.LogInfo("[lion-cmdr] production option hook installed");
        }

        var refreshProductionOptionsMethod = AccessTools.Method(
            typeof(ProductionModuleViewModel),
            nameof(ProductionModuleViewModel.RefreshProductionOptions));
        if (refreshProductionOptionsMethod == null)
        {
            Logger.LogWarning("[lion-cmdr] production UI refresh hook is unavailable; Lion may not appear in the building panel");
        }
        else
        {
            harmony.Patch(
                refreshProductionOptionsMethod,
                postfix: new HarmonyMethod(
                    typeof(Patch_EnsureLionProductionOptionActor),
                    nameof(Patch_EnsureLionProductionOptionActor.Postfix)));
            Logger.LogInfo("[lion-cmdr] production UI refresh hook installed");
        }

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
        UnitData lionUnitData = null;
        UIEntityData lionUiEntityData = null;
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
            lionUnitData = unitData;
            lionUiEntityData = uiData;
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

        if (lionUnitData == null || lionUiEntityData == null)
        {
            return LogResolutionFailure("Lion unit production metadata is unavailable");
        }

        CurrentDefinition = definition;
        CurrentLionUnitData = lionUnitData;
        CurrentLionUiEntityData = lionUiEntityData;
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
        CurrentLionUnitData = null;
        CurrentLionUiEntityData = null;
        Logger.LogWarning($"[lion-cmdr] {reason}; skipping the Lion hero entry");
        return false;
    }

    internal static bool ShouldLogMissingProductionModel(string providerId)
    {
        return missingProductionModels.TryAdd(providerId, 0);
    }

    internal static bool ShouldLogEnabledProductionProvider(string providerId)
    {
        return enabledProductionProviders.TryAdd(providerId, 0);
    }

    internal static bool ShouldLogProductionDiagnostic(string key)
    {
        return productionDiagnostics.TryAdd(key, 0);
    }

    internal static void RememberLionProductionOption(
        int entityId,
        string battleSlotId,
        ProductionOptionId optionId)
    {
        lionProductionOptionsByEntity[entityId] = (optionId, battleSlotId);
    }

    internal static bool TryGetLionProductionOption(
        int entityId,
        out ProductionOptionId optionId,
        out string battleSlotId)
    {
        if (lionProductionOptionsByEntity.TryGetValue(entityId, out var registration))
        {
            optionId = registration.OptionId;
            battleSlotId = registration.BattleSlotId;
            return true;
        }

        optionId = ProductionOptionId.Invalid;
        battleSlotId = string.Empty;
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
            LionCommanderPlugin.SelectedSlots.Clear(GetSelectionSlotId(__instance));
            return true;
        }

        LionCommanderPlugin.SelectedSlots.Clear(GetSelectionSlotId(__instance));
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

        string setupBattleSlotId = battleSetupSlot.BattleSlotId.ToString();
        LionCommanderPlugin.SelectedSlots.SelectLion(setupBattleSlotId);
        LionCommanderPlugin.Logger.LogInfo(
            $"[lion-cmdr] Lion selected for setup battle slot {setupBattleSlotId} (view-model slot {battleSlotId})");
        LionCommanderPlugin.Logger.LogInfo(
            $"[lion-cmdr] added Lion identifier to battle setup slot {setupBattleSlotId}");
        return false;
    }

    internal static string GetSelectionSlotId(PlayerSlotViewModel slotViewModel)
    {
        var setupSlot = slotViewModel.AssignedSetupSlot;
        var battleSetup = setupSlot == null ? null : setupSlot.BattleSetup;
        return battleSetup == null
            ? slotViewModel.AssignedBattleSlotId.ToString()
            : battleSetup.BattleSlotId.ToString();
    }
}

[HarmonyPatch(typeof(PlayerSlotViewModel), "OnFactionChanged")]
public class Patch_OnFactionChanged
{
    private static void Prefix(PlayerSlotViewModel __instance)
    {
        LionCommanderPlugin.SelectedSlots.Clear(
            Patch_OnFactionHeroChanged.GetSelectionSlotId(__instance));
    }
}

[HarmonyPatch]
public class Patch_ExposeLionProductionOption
{
    internal static void Prefix(ProductionSystem __instance, ref ProductionProviderId __0)
    {
        var providerMap = __instance?._entityIdToProducerId;
        if (providerMap == null)
        {
            return;
        }

        var providers = new System.Collections.Generic.List<LionProductionProviderCandidate>();
        foreach (var entry in providerMap)
        {
            var producer = __instance.GetProductionProvider(entry.Value);
            if (producer != null)
            {
                providers.Add(new LionProductionProviderCandidate(
                    entry.Value.ToString(),
                    producer.BattleSlotId.ToString()));
            }
        }

        string currentProviderId = __0.ToString();
        if (!LionProductionProviderSelector.TrySelectUniqueProvider(
                providers,
                LionCommanderPlugin.SelectedSlots.SelectedSlots,
                currentProviderId,
                out var selectedProviderId))
        {
            return;
        }

        foreach (var entry in providerMap)
        {
            if (entry.Value.ToString() != selectedProviderId)
            {
                continue;
            }

            __0 = entry.Value;
            if (LionCommanderPlugin.ShouldLogProductionDiagnostic(
                    $"redirect:{currentProviderId}:{selectedProviderId}"))
            {
                LionCommanderPlugin.Logger.LogInfo(
                    $"[lion-cmdr] redirected production query from provider {currentProviderId} to selected battle slot provider {selectedProviderId}");
            }

            return;
        }
    }

    internal static void Postfix(
        ProductionSystem __instance,
        ProductionProviderId __0,
        List<ProductionOptionId> __1)
    {
        string providerId = __0.ToString();
        if (LionCommanderPlugin.ShouldLogProductionDiagnostic("invoked:" + providerId))
        {
            LionCommanderPlugin.Logger.LogInfo(
                $"[lion-cmdr] production hook invoked for provider {providerId}");
        }

        var definition = LionCommanderPlugin.CurrentDefinition;
        if (definition == null)
        {
            if (LionCommanderPlugin.ShouldLogProductionDiagnostic("definition-unavailable"))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    "[lion-cmdr] production hook skipped because Lion metadata is unavailable");
            }

            return;
        }

        var producer = __instance.GetProductionProvider(__0);
        if (producer == null)
        {
            if (LionCommanderPlugin.ShouldLogProductionDiagnostic("producer-missing:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] production provider {providerId} has no producer data");
            }

            return;
        }

        LogProductionProviderInventory(__instance);

        string battleSlotId = producer.BattleSlotId.ToString();
        bool lionSelected = LionCommanderPlugin.SelectedSlots.IsLionSelected(battleSlotId);
        if (!lionSelected)
        {
            if (LionCommanderPlugin.ShouldLogProductionDiagnostic("selection-missing:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] production hook skipped provider {providerId} (owner battle slot {battleSlotId}); selected setup slots: {string.Join(", ", LionCommanderPlugin.SelectedSlots.SelectedSlots)}");
            }

            return;
        }

        if (!__instance.TryGetProductionOptionModelId(__0, definition.Identifier, out var optionId))
        {
            if (!TryCreateProductionOption(__instance, __0, producer, definition, __1, out optionId))
            {
                return;
            }
        }

        var option = __instance.GetProductionOption(optionId);
        bool isLionModel = option != null && option.Identifier == definition.Identifier;
        if (!isLionModel || !option.IsLimitedUnit)
        {
            if (LionCommanderPlugin.ShouldLogMissingProductionModel("invalid:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] Lion production option for provider {providerId} is incomplete or not limited; leaving its build list unchanged");
            }

            return;
        }

        bool shouldUnhide = LionProductionOptionVisibility.ShouldUnhide(
            lionSelected: lionSelected,
            productionModelExists: true,
            isLimitedUnit: option.IsLimitedUnit,
            isHidden: option.Status == ProductionOptionModel.ProductionOptionStatus.Hidden);
        if (shouldUnhide)
        {
            __instance.SetProductionOptionStatus(
                definition.Identifier,
                producer.BattleSlotId,
                ProductionOptionModel.ProductionOptionStatus.Visible,
                option.LockedReason);
        }

        bool isAvailable = shouldUnhide
            || option.Status == ProductionOptionModel.ProductionOptionStatus.Visible;
        if (isAvailable)
        {
            if (__1 != null && !__1.Contains(optionId))
            {
                __1.Add(optionId);
            }

            LionCommanderPlugin.RememberLionProductionOption(
                producer.EntityId,
                battleSlotId,
                optionId);
        }

        if (LionCommanderPlugin.ShouldLogProductionDiagnostic("result-list:" + providerId))
        {
            var returnedOptions = new System.Collections.Generic.List<string>();
            if (__1 != null)
            {
                foreach (var returnedOptionId in __1)
                {
                    if (returnedOptions.Count == 20)
                    {
                        break;
                    }

                    var returnedOption = __instance.GetProductionOption(returnedOptionId);
                    returnedOptions.Add(
                        returnedOption == null
                            ? $"{returnedOptionId}=<missing model>"
                            : $"{returnedOptionId}='{returnedOption.Identifier}'");
                }
            }

            LionCommanderPlugin.Logger.LogInfo(
                $"[lion-cmdr] returned production list for provider {providerId}: " +
                $"count={(__1 == null ? -1 : __1.Count)}, containsLion={(__1 != null && __1.Contains(optionId))}, " +
                $"options=[{string.Join("; ", returnedOptions)}]");
        }

        if (LionCommanderPlugin.ShouldLogEnabledProductionProvider(__0.ToString()))
        {
            if (shouldUnhide)
            {
                LionCommanderPlugin.Logger.LogInfo(
                    $"[lion-cmdr] enabled Lion commander production for provider {__0}");
            }
            else if (option.Status == ProductionOptionModel.ProductionOptionStatus.Locked)
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] Lion commander production for provider {__0} is locked by game rules");
            }
            else
            {
                LionCommanderPlugin.Logger.LogInfo(
                    $"[lion-cmdr] Lion commander production is already visible for provider {__0}");
            }
        }
    }

    private static void LogProductionProviderInventory(ProductionSystem productionSystem)
    {
        if (!LionCommanderPlugin.ShouldLogProductionDiagnostic("provider-inventory"))
        {
            return;
        }

        var providerDetails = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        var productionProviderMap = productionSystem._entityIdToProducerId;
        if (productionProviderMap != null)
        {
            foreach (var entry in productionProviderMap)
            {
                var producer = productionSystem.GetProductionProvider(entry.Value);
                string ownerSlot = producer == null ? "unknown" : producer.BattleSlotId.ToString();
                providerDetails.Add($"entity={entry.Key},provider={entry.Value},ownerSlot={ownerSlot}");
            }
        }

        var spaceMarineOptions = new System.Collections.Generic.List<string>();
        var optionPool = productionSystem._productionOptions;
        if (optionPool != null)
        {
            foreach (var model in optionPool)
            {
                if (model == null || !LionCommanderPlugin.IsSpaceMarineUnitIdentifier(model.Identifier))
                {
                    continue;
                }

                var producer = productionSystem.GetProductionProvider(model.ProductionProviderId);
                string ownerSlot = producer == null ? "unknown" : producer.BattleSlotId.ToString();
                if (spaceMarineOptions.Count < 40)
                {
                    spaceMarineOptions.Add(
                        $"provider={model.ProductionProviderId},ownerSlot={ownerSlot},identifier='{model.Identifier}',status={model.Status}");
                }
            }
        }

        LionCommanderPlugin.Logger.LogInfo(
            $"[lion-cmdr] production provider inventory: {string.Join("; ", providerDetails)}");
        LionCommanderPlugin.Logger.LogInfo(
            $"[lion-cmdr] Space Marine production models: {(spaceMarineOptions.Count == 0 ? "none" : string.Join("; ", spaceMarineOptions))}");
    }

    private static bool TryCreateProductionOption(
        ProductionSystem productionSystem,
        ProductionProviderId providerId,
        Producer producer,
        LionDefinition definition,
        List<ProductionOptionId> availableOptions,
        out ProductionOptionId registeredOptionId)
    {
        registeredOptionId = ProductionOptionId.Invalid;
        if (availableOptions == null)
        {
            if (LionCommanderPlugin.ShouldLogMissingProductionModel("available-options:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] production option list is unavailable for provider {providerId}");
            }

            return false;
        }

        var optionPool = productionSystem._productionOptions;
        if (optionPool == null)
        {
            if (LionCommanderPlugin.ShouldLogMissingProductionModel("pool:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] production option pool is unavailable for provider {providerId}");
            }

            return false;
        }

        var models = new System.Collections.Generic.List<ProductionOptionModel>();
        var candidates = new System.Collections.Generic.List<LionProductionOptionTemplateCandidate>();
        var optionDiagnostics = new System.Collections.Generic.List<string>();
        int availableOptionCount = 0;
        foreach (var availableOptionId in availableOptions)
        {
            availableOptionCount++;
            var model = productionSystem.GetProductionOption(availableOptionId);
            if (model == null)
            {
                if (optionDiagnostics.Count < 20)
                {
                    optionDiagnostics.Add($"{availableOptionId}=<missing model>");
                }

                continue;
            }

            models.Add(model);
            if (optionDiagnostics.Count < 20)
            {
                optionDiagnostics.Add(
                    $"{availableOptionId}='{model.Identifier}' provider={model.ProductionProviderId} " +
                    $"spaceMarine={LionCommanderPlugin.IsSpaceMarineUnitIdentifier(model.Identifier)} " +
                    $"status={model.Status} limited={model.IsLimitedUnit} building={model.SpawnsBuildingInsteadOfUnit}");
            }

            candidates.Add(new LionProductionOptionTemplateCandidate(
                providerId.ToString(),
                model.Identifier,
                LionCommanderPlugin.IsSpaceMarineUnitIdentifier(model.Identifier),
                model.IsLimitedUnit,
                model.SpawnsBuildingInsteadOfUnit,
                model.Status == ProductionOptionModel.ProductionOptionStatus.Visible));
        }

        string providerKey = providerId.ToString();
        if (!LionProductionOptionTemplateSelector.TrySelectUniqueVisibleUnitTemplate(
                candidates,
                providerKey,
                definition.Identifier,
                out var templateIdentifier))
        {
            if (LionCommanderPlugin.ShouldLogMissingProductionModel("template:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] no unique visible unit template for Lion production on provider {providerKey}; " +
                    $"available options={availableOptionCount} [{string.Join("; ", optionDiagnostics)}]; leaving its build list unchanged");
            }

            return false;
        }

        ProductionOptionModel template = null;
        foreach (var model in models)
        {
            if (model.Identifier == templateIdentifier)
            {
                template = model;
                break;
            }
        }

        if (template == null || template.BuildCosts == null)
        {
            if (LionCommanderPlugin.ShouldLogMissingProductionModel("template-data:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] production template '{templateIdentifier}' is incomplete for provider {providerKey}");
            }

            return false;
        }

        var buildCosts = new List<ResourceCost>();
        foreach (var cost in template.BuildCosts)
        {
            buildCosts.Add(cost);
        }

        var newOptionId = optionPool.Get(out var lionOption);
        if (lionOption == null)
        {
            optionPool.Release(newOptionId);
            if (LionCommanderPlugin.ShouldLogMissingProductionModel("allocation:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] could not allocate a Lion production model for provider {providerKey}");
            }

            return false;
        }

        productionSystem.SetupProductionOption(
            lionOption,
            providerId,
            template.ConditionsModelId,
            definition.Identifier,
            template.BuildTime,
            buildCosts,
            template.UnitBuiltEffects,
            template.UnitRefundsCostOnDeath,
            isLimitedUnit: true,
            spawnsBuildingInsteadOfUnit: false,
            status: ProductionOptionModel.ProductionOptionStatus.Visible,
            lockReason: template.LockedReason);

        if (!productionSystem.TryGetProductionOptionModelId(providerId, definition.Identifier, out registeredOptionId)
            || registeredOptionId != newOptionId)
        {
            optionPool.Release(newOptionId);
            registeredOptionId = ProductionOptionId.Invalid;
            if (LionCommanderPlugin.ShouldLogMissingProductionModel("registration:" + providerId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] Lion production model was not registered for provider {providerKey}");
            }

            return false;
        }

        productionSystem.SetProductionOptionStatus(
            definition.Identifier,
            producer.BattleSlotId,
            ProductionOptionModel.ProductionOptionStatus.Visible,
            template.LockedReason);
        LionCommanderPlugin.Logger.LogInfo(
            $"[lion-cmdr] created Lion production option {newOptionId} for provider {providerKey} using template '{templateIdentifier}'");
        return true;
    }
}

[HarmonyPatch]
public class Patch_EnsureLionProductionOptionActor
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte> refreshingEntities =
        new();

    internal static void Postfix(ProductionModuleViewModel __instance)
    {
        if (__instance == null)
        {
            return;
        }

        int entityId = __instance._currentlySelectedStructureEntityId;
        if (!LionCommanderPlugin.TryGetLionProductionOption(
                entityId,
                out var optionId,
                out var battleSlotId)
            || refreshingEntities.ContainsKey(entityId))
        {
            return;
        }

        bool lionSelected = LionCommanderPlugin.SelectedSlots.IsLionSelected(battleSlotId);
        if (!lionSelected)
        {
            return;
        }

        var producerActor = __instance._producerActor;
        var optionActors = producerActor?._productionOptionIdToActorId;
        if (producerActor == null || optionActors == null)
        {
            if (LionCommanderPlugin.ShouldLogProductionDiagnostic("ui-actor-pool:" + entityId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] cannot add Lion to production UI for entity {entityId}: producer actor pool is unavailable");
            }

            return;
        }

        if (HasLionProductionUnit(__instance, optionId))
        {
            if (LionCommanderPlugin.ShouldLogProductionDiagnostic("ui-actor-visible:" + entityId))
            {
                LionCommanderPlugin.Logger.LogInfo(
                    $"[lion-cmdr] Lion production option {optionId} is present in the UI for entity {entityId}");
            }

            return;
        }

        if (!refreshingEntities.TryAdd(entityId, 0))
        {
            return;
        }

        try
        {
            if (LionProductionOptionActorRegistration.ShouldCreate(
                    __instance._currentlySelectedStructureEntityId,
                    entityId,
                    lionSelected,
                    actorAlreadyExists: optionActors.ContainsKey(optionId)))
            {
                producerActor.CreateOptionActor(optionId, entityId);
                producerActor.SyncWithSimulation();
            }

            if (!optionActors.ContainsKey(optionId))
            {
                if (LionCommanderPlugin.ShouldLogProductionDiagnostic("ui-actor-create-failed:" + entityId))
                {
                    LionCommanderPlugin.Logger.LogWarning(
                        $"[lion-cmdr] producer actor did not register Lion production option {optionId} for entity {entityId}");
                }

                return;
            }

            __instance.RefreshProductionOptions();
            string fallbackFailureReason = null;
            bool addedToUi = HasLionProductionUnit(__instance, optionId)
                || TryAddLionProductionUnit(
                    __instance,
                    producerActor,
                    optionActors,
                    optionId,
                    entityId,
                    out fallbackFailureReason);
            string diagnosticKey = addedToUi
                ? "ui-actor-visible:" + entityId
                : "ui-actor-not-visible:" + entityId;
            if (LionCommanderPlugin.ShouldLogProductionDiagnostic(diagnosticKey))
            {
                if (addedToUi)
                {
                    LionCommanderPlugin.Logger.LogInfo(
                        $"[lion-cmdr] Lion production option {optionId} is present in the UI for entity {entityId}");
                }
                else
                {
                    LionCommanderPlugin.Logger.LogWarning(
                        $"[lion-cmdr] producer actor registered Lion option {optionId}, but the UI list for entity {entityId} still omits it; fallback tile was not added: {fallbackFailureReason}");
                }
            }
        }
        catch (System.Exception exception)
        {
            if (LionCommanderPlugin.ShouldLogProductionDiagnostic("ui-actor-exception:" + entityId))
            {
                LionCommanderPlugin.Logger.LogWarning(
                    $"[lion-cmdr] failed to expose Lion production option {optionId} in the UI for entity {entityId}: {exception}");
            }
        }
        finally
        {
            refreshingEntities.TryRemove(entityId, out _);
        }
    }

    private static bool HasLionProductionUnit(
        ProductionModuleViewModel module,
        ProductionOptionId optionId)
    {
        var productionUnits = module.ProductionUnits;
        var definition = LionCommanderPlugin.CurrentDefinition;
        if (productionUnits == null)
        {
            return false;
        }

        for (int index = 0; index < productionUnits.Count; index++)
        {
            var productionUnit = productionUnits[index];
            if (productionUnit is not ProductionUnitsViewModel unit)
            {
                continue;
            }

            if (definition != null && unit._identifier == definition.Identifier)
            {
                return true;
            }

            if (unit.ProductionOptionActor != null
                && unit.ProductionOptionActor.ProductionOptionModelId == optionId)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryAddLionProductionUnit(
        ProductionModuleViewModel module,
        ProducerActor producerActor,
        Il2CppSystem.Collections.Generic.Dictionary<ProductionOptionId, ProductionOptionActorId> optionActors,
        ProductionOptionId optionId,
        int entityId,
        out string failureReason)
    {
        failureReason = null;
        var productionUnits = module.ProductionUnits;
        if (productionUnits == null)
        {
            failureReason = "production-unit collection is unavailable";
            return false;
        }

        if (!optionActors.TryGetValue(optionId, out var actorId))
        {
            failureReason = "production option has no registered actor";
            return false;
        }

        var optionActor = producerActor.ProductionOptions[actorId];
        if (optionActor == null)
        {
            failureReason = "registered production option actor is unavailable";
            return false;
        }

        var definition = LionCommanderPlugin.CurrentDefinition;
        var lionUnitData = LionCommanderPlugin.CurrentLionUnitData;
        var lionUiEntityData = LionCommanderPlugin.CurrentLionUiEntityData;
        if (definition == null || lionUnitData == null || lionUiEntityData == null)
        {
            failureReason = "resolved Lion unit or UI metadata is unavailable";
            return false;
        }

        var tooltip = module._tooltip;
        var inputLayer = module._inputLayer;
        if (tooltip == null || inputLayer == null)
        {
            failureReason = "production module tooltip or input layer is unavailable";
            return false;
        }

        System.Action<ProductionOptionId> managedProduceUnitCallback = module.ProduceUnit;
        var produceUnitCallback =
            Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ProductionOptionId>>(
                managedProduceUnitCallback);
        if (produceUnitCallback == null)
        {
            failureReason = "production module callback could not be converted to an IL2CPP delegate";
            return false;
        }

        var lionProductionUnit = new ProductionUnitsViewModel(
            tooltip,
            optionActor,
            produceUnitCallback,
            entityId,
            string.Empty,
            inputLayer,
            module);
        lionProductionUnit._identifier = definition.Identifier;
        lionProductionUnit._entityData = lionUiEntityData;
        lionProductionUnit._productionMenuVisible = true;
        lionProductionUnit._validUnit = true;
        productionUnits.Add(lionProductionUnit);
        if (!HasLionProductionUnit(module, optionId))
        {
            failureReason = "added tile did not retain the Lion production option actor";
            return false;
        }

        return true;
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