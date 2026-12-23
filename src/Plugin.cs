using System;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine.EventSystems;

namespace UIFixes;

[BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
[BepInDependency("com.sptushonka.core")]
[BepInDependency("com.fika.core", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("xyz.pit.fireteam", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.lacyway.mc", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.bepis.bepinex.configurationmanager", BepInDependency.DependencyFlags.HardDependency)]
public class Plugin : BasePlugin
{
    public static Plugin Instance;

    public ManualLogSource Logger => Log;

    public override void Load()
    {
        Instance = this;

        Il2CppInjection.RegisterAll(typeof(Plugin).Assembly, Log);

        Settings.Init(Config);

        R.Init();

        if (FikaPresent())
        {
            Fika.Sync.Init();
        }

        EnableGroup("NetworkTransactionWatcher", NetworkTransactionWatcher.Enable);
        EnableGroup("ConfirmDialogKeysPatches", ConfirmDialogKeysPatches.Enable);
        EnableGroup("MailPatches", MailPatches.Enable);
        EnableGroup("FixTooltipPatches", FixTooltipPatches.Enable);
        EnableGroup("QuickAccessPanelPatches", QuickAccessPanelPatches.Enable);
        EnableGroup("FocusFleaOfferNumberPatches", FocusFleaOfferNumberPatches.Enable);
        EnableGroup("HideoutSearchPatches", HideoutSearchPatches.Enable);
        EnableGroup("HideoutLevelPatches", HideoutLevelPatches.Enable);
        EnableGroup("InspectWindowResizePatches", InspectWindowResizePatches.Enable);
        EnableGroup("InspectWindowStatsPatches", InspectWindowStatsPatches.Enable);
        EnableGroup("RemoveDoorActionsPatch", () => new RemoveDoorActionsPatch().Enable());
        EnableGroup("ScrollPatches", ScrollPatches.Enable);
        EnableGroup("StackFirItemsPatches", StackFirItemsPatches.Enable);
        EnableGroup("SwapPatches", SwapPatches.Enable);
        EnableGroup("SyncScrollPositionPatches", SyncScrollPositionPatches.Enable);
        EnableGroup("TransferConfirmPatches", TransferConfirmPatches.Enable);
        EnableGroup("PlayerModelViewPatches", PlayerModelViewPatches.Enable);
        EnableGroup("WeaponPresetConfirmPatches", WeaponPresetConfirmPatches.Enable);
        EnableGroup("WeaponZoomPatches", WeaponZoomPatches.Enable);
        EnableGroup("WeaponPanPatches", WeaponPanPatches.Enable);
        EnableGroup("WeaponPreviewPatches", WeaponPreviewPatches.Enable);
        EnableGroup("MoveTaskbarPatch", () => new MoveTaskbarPatch().Enable());
        EnableGroup("FixFleaPatches", FixFleaPatches.Enable);
        EnableGroup("FleaPrevSearchPatches", FleaPrevSearchPatches.Enable);
        EnableGroup("KeepOfferWindowOpenPatches", KeepOfferWindowOpenPatches.Enable);
        EnableGroup("AddOfferClickablePricesPatches", AddOfferClickablePricesPatches.Enable);
        EnableGroup("AssortUnlocksPatch", () => new AssortUnlocksPatch().Enable());
        EnableGroup("AutofillQuestItemsPatch", () => new AutofillQuestItemsPatch().Enable());
        EnableGroup("ContextMenuPatches", ContextMenuPatches.Enable);
        EnableGroup("TradingAutoSwitchPatches", TradingAutoSwitchPatches.Enable);
        EnableGroup("AddOfferRememberAutoselectPatches", AddOfferRememberAutoselectPatches.Enable);
        EnableGroup("KeepMessagesOpenPatches", KeepMessagesOpenPatches.Enable);
        EnableGroup("TradeQuantityPatches", TradeQuantityPatches.Enable);
        EnableGroup("RememberRepairerPatches", RememberRepairerPatches.Enable);
        EnableGroup("GridWindowButtonsPatch", () => new GridWindowButtonsPatch().Enable());
        EnableGroup("MagPresetsPatches", MagPresetsPatches.Enable);
        EnableGroup("WindowPatches", WindowPatches.Enable);
        EnableGroup("ContextMenuShortcutPatches", ContextMenuShortcutPatches.Enable);
        EnableGroup("OpenSortingTablePatches", OpenSortingTablePatches.Enable);
        EnableGroup("LoadAmmoInRaidPatches", LoadAmmoInRaidPatches.Enable);
        EnableGroup("MultiSelectPatches", MultiSelectPatches.Enable);
        EnableGroup("LoadMultipleMagazinesPatches", LoadMultipleMagazinesPatches.Enable);
        EnableGroup("UnloadAmmoPatches", UnloadAmmoPatches.Enable);
        EnableGroup("FixTraderControllerPatches", FixTraderControllerPatches.Enable);
        EnableGroup("PutToolsBackPatch", () => new PutToolsBackPatch().Enable());
        EnableGroup("RebindConsumablesPatches", RebindConsumablesPatches.Enable);
        EnableGroup("AimToggleHoldPatches", AimToggleHoldPatches.Enable);
        EnableGroup("ReorderGridsPatches", ReorderGridsPatches.Enable);
        EnableGroup("GPCoinPatches", GPCoinPatches.Enable);
        EnableGroup("FleaSlotSearchPatches", FleaSlotSearchPatches.Enable);
        EnableGroup("FilterOutOfStockPatches", FilterOutOfStockPatches.Enable);
        EnableGroup("SortPatches", SortPatches.Enable);
        EnableGroup("ReloadInPlacePatches", ReloadInPlacePatches.Enable);
        EnableGroup("BarterOfferPatches", BarterOfferPatches.Enable);
        EnableGroup("CursorPatches", CursorPatches.Enable);
        EnableGroup("LimitDragPatches", LimitDragPatches.Enable);
        EnableGroup("HideoutCameraPatches", HideoutCameraPatches.Enable);
        EnableGroup("WeaponModdingPatches", WeaponModdingPatches.Enable);
        EnableGroup("TagPatches", TagPatches.Enable);
        EnableGroup("TacticalBindsPatches", TacticalBindsPatches.Enable);
        EnableGroup("OperationQueuePatch", () => new OperationQueuePatch().Enable());
        EnableGroup("SliderPatches", SliderPatches.Enable);
        EnableGroup("DropdownPatches", DropdownPatches.Enable);
        EnableGroup("FixPlayerInspectPatch", () => new FixPlayerInspectPatch().Enable());
        EnableGroup("QuestKeysPatches", QuestKeysPatches.Enable);
        EnableGroup("ModifyUnsearchedContainerPatch", () => new ModifyUnsearchedContainerPatch().Enable());
        EnableGroup("RemoveAdsPatches", RemoveAdsPatches.Enable);
        EnableGroup("BTRPaymentPatches", BTRPaymentPatches.Enable);
        EnableGroup("TradingHighlightPatches", TradingHighlightPatches.Enable);
        EnableGroup("TraderAvatarPatches", TraderAvatarPatches.Enable);
        EnableGroup("FilterStockPresetsPatches", FilterStockPresetsPatches.Enable);
        EnableGroup("WishlistPatches", WishlistPatches.Enable);
        EnableGroup("StashSearchPatches", StashSearchPatches.Enable);
        EnableGroup("InternalMagPatches", InternalMagPatches.Enable);
        EnableGroup("BarrelOnlyPatches", BarrelOnlyPatches.Enable);
        EnableGroup("RevolverPatches", RevolverPatches.Enable);
        EnableGroup("TextboxPatches", TextboxPatches.Enable);
        EnableGroup("VariableScopeFixPatches", VariableScopeFixPatches.Enable);
        EnableGroup("TransferMergePatch", () => new TransferMergePatch().Enable());
        EnableGroup("GridHighlightPatches", GridHighlightPatches.Enable);
        EnableGroup("QueueInputPatches", QueueInputPatches.Enable);
        EnableGroup("CompassGogglesPatch", () => new CompassGogglesPatch().Enable());
        EnableGroup("FixGridPrepareItemsPatch", () => new FixGridPrepareItemsPatch().Enable());
        EnableGroup("FixTraderFiltersPatch", () => new FixTraderFiltersPatch().Enable());
        EnableGroup("QuickMovePreviewPatches", QuickMovePreviewPatches.Enable);
        EnableGroup("RotateKeybindPatch", () => new RotateKeybindPatch().Enable());
        EnableGroup("HideInviteUIPatch", () => new HideInviteUIPatch().Enable());
        EnableGroup("ServicesPatches", ServicesPatches.Enable);

        CheckForOldInterop();
        ModulePatch.Summarise("UI Fixes");
        if (_enableFailures == 0)
        {
            Logger.LogInfo("UI Fixes loaded for SPT 5.0");
        }
        else
        {
            Logger.LogError($"UI Fixes loaded with {_enableFailures} patch group failure(s)");
        }
    }

    private int _enableFailures;

    private void EnableGroup(string name, Action enable)
    {
        try
        {
            enable();
        }
        catch (Exception ex)
        {
            _enableFailures++;
            Logger.LogError($"UI Fixes failed to enable {name}: {ex}");
        }
    }

    public static bool InRaid()
    {
        var instance = Singleton<AbstractGame>.Instance;
        return instance != null && instance.InRaid;
    }

    public static bool TextboxActive()
    {
        return EventSystem.current?.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.activeInHierarchy &&
            EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null;
    }

    private void CheckForOldInterop()
    {
        var pluginsWithOldDependency = IL2CPPChainloader.Instance.Plugins.Values.Where(p => p.Dependencies.Any(d => d.DependencyGUID == "Tyfon.UIFixes"));
        if (pluginsWithOldDependency.Any())
        {
            var names = string.Join(",", [.. pluginsWithOldDependency.Select(p => p.Metadata.Name)]);
            Logger.LogWarning($"The following client mods depend on an old version of UI Fixes, and need to update their dependency GUID to 'com.tyfon.uifixes': {names}");
        }
    }

    private static bool? IsFikaPresent;
    private static readonly System.Version MinimumFikaVersion = new("3.0.0");

    public static bool FikaPresent()
    {
        if (!IsFikaPresent.HasValue)
        {
            if (IL2CPPChainloader.Instance.Plugins.TryGetValue("com.fika.core", out BepInEx.PluginInfo pluginInfo))
            {
                if (pluginInfo.Metadata.Version.CompareTo(MinimumFikaVersion) < 0)
                {
                    Instance.Logger.LogError($"Unsupported Fika version! {MinimumFikaVersion} or newer is required");
                }

                IsFikaPresent = true;
            }
            else
            {
                IsFikaPresent = false;
            }
        }

        return IsFikaPresent.Value;
    }

    private static bool? IsMergeConsumablesPresent;

    public static bool MergeConsumablesPresent()
    {
        if (!IsMergeConsumablesPresent.HasValue)
        {
            IsMergeConsumablesPresent = IL2CPPChainloader.Instance.Plugins.ContainsKey("com.lacyway.mc");
        }

        return IsMergeConsumablesPresent.Value;
    }

    private static bool? IsPITFireteamPresent;

    public static bool PITFireteamPresent()
    {
        if (!IsPITFireteamPresent.HasValue)
        {
            IsPITFireteamPresent = IL2CPPChainloader.Instance.Plugins.ContainsKey("xyz.pit.fireteam");
        }

        return IsPITFireteamPresent.Value;
    }
}
