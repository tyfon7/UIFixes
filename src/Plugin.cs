using System.Linq;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine.EventSystems;

namespace UIFixes;

internal static class PluginInfo
{
    public const string PLUGIN_NAME = "UI Fixes (SPT 5.0)";
    public const string PLUGIN_VERSION = "6.0.5";
}

[BepInPlugin("com.tyfon.uifixes", PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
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

        Settings.Init(Config);

        R.Init();

        // Must exist before the first multi-drop. AddComponent on first drop used to register
        // the type too late, so LateUpdate never ran and InPatch stayed true.
        if (!ClassInjector.IsTypeRegisteredInIl2Cpp<TaskSerializerBase>())
        {
            ClassInjector.RegisterTypeInIl2Cpp<TaskSerializerBase>();
        }

        // Fika.Core is not in this install; skip Fika settings sync so the plugin compiles without Fika.
        if (FikaPresent())
        {
            Logger.LogWarning("Fika is present but UIFixes Fika sync was not compiled into this SPT 5.0 port.");
        }

        EnablePatch(NetworkTransactionWatcher.Enable);
        EnablePatch(ConfirmDialogKeysPatches.Enable);
        EnablePatch(MailPatches.Enable);
        EnablePatch(FixTooltipPatches.Enable);
        EnablePatch(QuickAccessPanelPatches.Enable);
        EnablePatch(FocusFleaOfferNumberPatches.Enable);
        EnablePatch(HideoutSearchPatches.Enable);
        EnablePatch(HideoutLevelPatches.Enable);
        EnablePatch(InspectWindowResizePatches.Enable);
        EnablePatch(InspectWindowStatsPatches.Enable);
        EnablePatch(() => new RemoveDoorActionsPatch().Enable());
        EnablePatch(ScrollPatches.Enable);
        EnablePatch(StackFirItemsPatches.Enable);
        EnablePatch(SwapPatches.Enable);
        EnablePatch(SyncScrollPositionPatches.Enable);
        EnablePatch(() => new TransferConfirmPatch().Enable());
        EnablePatch(PlayerModelViewPatches.Enable);
        EnablePatch(WeaponPresetConfirmPatches.Enable);
        EnablePatch(WeaponZoomPatches.Enable);
        EnablePatch(WeaponPanPatches.Enable);
        EnablePatch(WeaponPreviewPatches.Enable);
        EnablePatch(() => new MoveTaskbarPatch().Enable());
        EnablePatch(FixFleaPatches.Enable);
        EnablePatch(FleaPrevSearchPatches.Enable);
        EnablePatch(KeepOfferWindowOpenPatches.Enable);
        EnablePatch(AddOfferClickablePricesPatches.Enable);
        EnablePatch(() => new AssortUnlocksPatch().Enable());
        EnablePatch(() => new AutofillQuestItemsPatch().Enable());
        EnablePatch(ContextMenuPatches.Enable);
        EnablePatch(TradingAutoSwitchPatches.Enable);
        EnablePatch(AddOfferRememberAutoselectPatches.Enable);
        EnablePatch(KeepMessagesOpenPatches.Enable);
        EnablePatch(TradeQuantityPatches.Enable);
        EnablePatch(RememberRepairerPatches.Enable);
        EnablePatch(() => new GridWindowButtonsPatch().Enable());
        EnablePatch(MagPresetsPatches.Enable);
        EnablePatch(WindowPatches.Enable);
        EnablePatch(ContextMenuShortcutPatches.Enable);
        EnablePatch(OpenSortingTablePatches.Enable);
        EnablePatch(LoadAmmoInRaidPatches.Enable);
        EnablePatch(MultiSelectPatches.Enable);
        EnablePatch(LoadMultipleMagazinesPatches.Enable);
        EnablePatch(UnloadAmmoPatches.Enable);
        EnablePatch(FixTraderControllerPatches.Enable);
        EnablePatch(() => new PutToolsBackPatch().Enable());
        EnablePatch(RebindConsumablesPatches.Enable);
        EnablePatch(AimToggleHoldPatches.Enable);
        EnablePatch(ReorderGridsPatches.Enable);
        EnablePatch(GPCoinPatches.Enable);
        EnablePatch(FleaSlotSearchPatches.Enable);
        EnablePatch(FilterOutOfStockPatches.Enable);
        EnablePatch(SortPatches.Enable);
        EnablePatch(ReloadInPlacePatches.Enable);
        EnablePatch(BarterOfferPatches.Enable);
        EnablePatch(CursorPatches.Enable);
        EnablePatch(LimitDragPatches.Enable);
        EnablePatch(HideoutCameraPatches.Enable);
        EnablePatch(WeaponModdingPatches.Enable);
        EnablePatch(TagPatches.Enable);
        EnablePatch(TacticalBindsPatches.Enable);
        EnablePatch(() => new OperationQueuePatch().Enable());
        EnablePatch(SliderPatches.Enable);
        EnablePatch(DropdownPatches.Enable);
        EnablePatch(() => new FixPlayerInspectPatch().Enable());
        EnablePatch(QuestKeysPatches.Enable);
        EnablePatch(() => new ModifyUnsearchedContainerPatch().Enable());
        EnablePatch(RemoveAdsPatches.Enable);
        EnablePatch(BTRPaymentPatches.Enable);
        EnablePatch(TradingHighlightPatches.Enable);
        EnablePatch(TraderAvatarPatches.Enable);
        EnablePatch(FilterStockPresetsPatches.Enable);
        EnablePatch(WishlistPatches.Enable);
        EnablePatch(InternalMagPatches.Enable);
        EnablePatch(BarrelOnlyPatches.Enable);
        EnablePatch(RevolverPatches.Enable);
        EnablePatch(TextboxPatches.Enable);
        EnablePatch(VariableScopeFixPatches.Enable);
        EnablePatch(() => new TransferMergePatch().Enable());
        EnablePatch(GridHighlightPatches.Enable);
        EnablePatch(QueueInputPatches.Enable);
        EnablePatch(() => new CompassGogglesPatch().Enable());
        EnablePatch(() => new FixGridPrepareItemsPatch().Enable());
        EnablePatch(() => new FixTraderFiltersPatch().Enable());
        EnablePatch(QuickMovePreviewPatches.Enable);
        EnablePatch(() => new RotateKeybindPatch().Enable());
        EnablePatch(() => new HideInviteUIPatch().Enable());
        EnablePatch(ServicesPatches.Enable);

        CheckForOldInterop();
        ModulePatch.Summarise("UI Fixes");
        Logger.LogInfo("UI Fixes 6.0.5 loaded (SPT 5.0 / IL2CPP)");
    }

    private static void EnablePatch(Action enable)
    {
        try
        {
            enable();
        }
        catch (Exception exception)
        {
            Instance.Logger.LogError($"Failed to enable patch group: {exception}");
        }
    }

    internal static void TryEnable(ModulePatch patch)
    {
        try
        {
            patch.Enable();
        }
        catch (Exception exception)
        {
            Instance.Logger.LogError($"Failed to enable patch {patch.GetType().Name}: {exception}");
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
    private static readonly System.Version MinimumFikaVersion = new("1.1.3");

    public static bool FikaPresent()
    {
        if (!IsFikaPresent.HasValue)
        {
            if (IL2CPPChainloader.Instance.Plugins.TryGetValue("com.fika.core", out BepInEx.PluginInfo pluginInfo))
            {
                if (System.Version.TryParse(pluginInfo.Metadata.Version.ToString(), out var fikaVersion) && fikaVersion < MinimumFikaVersion)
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
