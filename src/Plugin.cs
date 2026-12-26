using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine.EventSystems;

namespace UIFixes;

[BepInPlugin("com.tyfon.uifixes", "Tyfon.UIFixes", "7.0.0")]
// [BepInDependency("com.fika.core", BepInDependency.DependencyFlags.SoftDependency)]
// [BepInDependency("xyz.pit.fireteam", BepInDependency.DependencyFlags.SoftDependency)]
// [BepInDependency("com.lacyway.mc", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.bepis.bepinex.configurationmanager", BepInDependency.DependencyFlags.HardDependency)]
public class Plugin : BasePlugin
{
    public static Plugin Instance { get; private set; }

    public List<ModulePatch> Patches = [];

    public override void Load()
    {
        Instance = this;

        // TODO: needed this for some logging, check if I still need it later
        AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(LogUnhandled);
        TaskScheduler.UnobservedTaskException += new EventHandler<UnobservedTaskExceptionEventArgs>(LogUnobserved);

        Il2CppInjection.RegisterAll(typeof(Plugin).Assembly, Log);

        Settings.Init(Config);

        // if (FikaPresent())
        // {
        //     Fika.Sync.Init();
        // }

        Patches.AddRange(AddOfferClickablePricesPatches.Enable());
        Patches.AddRange(AFKPatches.Enable());
        Patches.AddRange(ConfirmationPatches.Enable());
        Patches.AddRange(ConfirmDialogKeysPatches.Enable());
        Patches.AddRange(CursorPatches.Enable());
        Patches.AddRange(FocusFleaOfferNumberPatches.Enable());
        Patches.AddRange(HideoutCameraPatches.Enable());
        Patches.AddRange(HideoutSearchPatches.Enable());
        Patches.AddRange(InspectWindowStatsPatches.Enable());
        Patches.AddRange(ScrollPatches.Enable());
        Patches.AddRange(SwapPatches.Enable());
        Patches.AddRange(FixGridPatches.Enable());

        // MultiSelectPatches.Enable(); // TODO: Has issues
        // NetworkTransactionWatcher.Enable(); // TODO: Hopefully I don't need this

        // MailPatches.Enable(); // TODO: Replace transpile patches with something

        Patches.AddRange(QuickAccessPanelPatches.Enable());

        //Patches.AddRange(HideoutLevelPatches.Enable()); // TODO: What was this for?

        Patches.AddRange(InspectWindowResizePatches.Enable());

        // Patches.AddRange(StackFirItemsPatches.Enable()); // TODO: Remove? Money/ammo isn't FIR anymore
        // Patches.AddRange(SyncScrollPositionPatches.Enable()); // Not working

        Patches.AddRange(PlayerModelViewPatches.Enable());
        Patches.AddRange(WeaponZoomPatches.Enable());
        Patches.AddRange(WeaponPanPatches.Enable());
        Patches.AddRange(WeaponPreviewPatches.Enable());
        Patches.AddRange(TaskbarPatches.Enable());
        Patches.AddRange(FixFleaPatches.Enable());
        Patches.AddRange(FleaPrevSearchPatches.Enable());
        Patches.AddRange(KeepOfferWindowOpenPatches.Enable());
        Patches.AddRange(AssortUnlocksPatches.Enable());
        Patches.AddRange(AutofillPatches.Enable());
        Patches.AddRange(ContextMenuPatches.Enable());
        Patches.AddRange(FleaSlotSearchPatches.Enable());
        Patches.AddRange(TradingAutoSwitchPatches.Enable());
        Patches.AddRange(AddOfferRememberAutoselectPatches.Enable());
        Patches.AddRange(KeepMessagesOpenPatches.Enable());
        Patches.AddRange(TradeQuantityPatches.Enable());
        Patches.AddRange(RememberRepairerPatches.Enable());
        Patches.AddRange(GridWindowButtonsPatches.Enable());
        Patches.AddRange(MagPresetsPatches.Enable());
        Patches.AddRange(WindowPatches.Enable());
        Patches.AddRange(ContextMenuShortcutPatches.Enable());
        Patches.AddRange(OpenSortingTablePatches.Enable());
        Patches.AddRange(LoadAmmoInRaidPatches.Enable());

        // Patches.AddRange(LoadMultipleMagazinesPatches.Enable()); // TODO: With multiselect

        Patches.AddRange(UnloadAmmoPatches.Enable());

        // Patches.AddRange(FixTraderControllerPatches.Enable()); // Is this still needed? Not sure how to do it if so

        // Patches.AddRange(PutToolsBackPatches.Enable()); // Not working

        Patches.AddRange(RebindConsumablesPatches.Enable());
        Patches.AddRange(AimToggleHoldPatches.Enable());
        Patches.AddRange(TacticalBindsPatches.Enable());

        /* Disabled for 5.0

        // Patches.AddRange(ReorderGridsPatches.Enable()); // I want to reimplement this anyway
        Patches.AddRange(GPCoinPatches.Enable());
        Patches.AddRange(FilterOutOfStockPatches.Enable());
        Patches.AddRange(SortPatches.Enable());
        Patches.AddRange(ReloadInPlacePatches.Enable());
        Patches.AddRange(BarterOfferPatches.Enable());
        Patches.AddRange(LimitDragPatches.Enable());
        Patches.AddRange(WeaponModdingPatches.Enable());
        Patches.AddRange(TagPatches.Enable());
        Patches.AddRange(new OperationQueuePatch().Enable());
        Patches.AddRange(SliderPatches.Enable());
        Patches.AddRange(DropdownPatches.Enable());
        Patches.AddRange(new FixPlayerInspectPatch().Enable());
        Patches.AddRange(QuestKeysPatches.Enable());
        Patches.AddRange(new ModifyUnsearchedContainerPatch().Enable());
        Patches.AddRange(RemoveAdsPatches.Enable());
        Patches.AddRange(BTRPaymentPatches.Enable());
        Patches.AddRange(TradingHighlightPatches.Enable());
        Patches.AddRange(TraderAvatarPatches.Enable());
        Patches.AddRange(FilterStockPresetsPatches.Enable());
        Patches.AddRange(WishlistPatches.Enable());
        Patches.AddRange(StashSearchPatches.Enable());
        Patches.AddRange(InternalMagPatches.Enable());
        Patches.AddRange(BarrelOnlyPatches.Enable());
        Patches.AddRange(RevolverPatches.Enable());
        Patches.AddRange(TextboxPatches.Enable());
        Patches.AddRange(VariableScopeFixPatches.Enable());
        Patches.AddRange(new TransferMergePatch().Enable());
        Patches.AddRange(GridHighlightPatches.Enable());
        Patches.AddRange(QueueInputPatches.Enable());
        Patches.AddRange(new CompassGogglesPatch().Enable());
        Patches.AddRange(new FixTraderFiltersPatch().Enable());
        Patches.AddRange(QuickMovePreviewPatches.Enable());
        Patches.AddRange(new RotateKeybindPatch().Enable());
        Patches.AddRange(new HideInviteUIPatch().Enable());
        Patches.AddRange(ServicesPatches.Enable());
        */

        CheckForOldInterop();
    }

    public override bool Unload()
    {
        foreach (var patch in Patches)
        {
            patch.Disable();
        }

        Patches.Clear();

        return base.Unload();
    }
    public static bool InRaid()
    {
        var instance = Singleton<AbstractGame>.Instance;
        return instance != null && instance.InRaid;
    }

    public static TMP_InputField ActiveTextbox()
    {
        return EventSystem.current?.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.activeInHierarchy ?
                EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>()
                : null;
    }

    public static bool TextboxActive()
    {
        return ActiveTextbox() != null;
    }

    private void CheckForOldInterop()
    {
        var pluginsWithOldDependency = IL2CPPChainloader.Instance.Plugins.Values.Where(p => p.Dependencies.Any(d => d.DependencyGUID == "Tyfon.UIFixes"));
        if (pluginsWithOldDependency.Any())
        {
            var names = string.Join(",", [.. pluginsWithOldDependency.Select(p => p.Metadata.Name)]);
            Log.LogWarning($"The following client mods depend on an old version of UI Fixes, and need to update their dependency GUID to 'com.tyfon.uifixes': {names}");
        }
    }

    private static bool? IsFikaPresent;
    private static readonly SemanticVersioning.Version MinimumFikaVersion = new("3.0.0");

    public static bool FikaPresent()
    {
        if (!IsFikaPresent.HasValue)
        {
            if (IL2CPPChainloader.Instance.Plugins.TryGetValue("com.fika.core", out PluginInfo pluginInfo))
            {
                if (pluginInfo.Metadata.Version < MinimumFikaVersion)
                {
                    Instance.Log.LogError($"Unsupported Fika version! {MinimumFikaVersion} or newer is required");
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

    private static void LogUnhandled(object sender, UnhandledExceptionEventArgs args)
    {
        Instance.Log.LogFatal($"Unhandled exception on a background thread: {args.ExceptionObject}");
    }

    private static void LogUnobserved(object sender, UnobservedTaskExceptionEventArgs args)
    {
        Instance.Log.LogError($"Unobserved task exception: {args.Exception}");
    }
}