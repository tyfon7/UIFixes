using System.Reflection;
using System.Threading.Tasks;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class TransferConfirmPatches
{
    public static void Enable()
    {
        new TransferConfirmClosePatch().Enable();
    }
}

// TryCloseScreen is inlined into CloseScreenInterruption, so skip confirmation on the live close path
public class TransferConfirmClosePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(TransferItemsScreen.TransferItemsScreenController), nameof(TransferItemsScreen.TransferItemsScreenController.CloseScreenInterruption));
    }

    [PatchPrefix]
    public static bool Prefix(TransferItemsScreen.TransferItemsScreenController __instance, ref Il2CppSystem.Threading.Tasks.Task<bool> __result)
    {
        if (Settings.ShowTransferConfirmations.Value == TransferConfirmationOption.Always)
        {
            return true;
        }

        __result = CloseWithoutConfirm(__instance).ToIl2CppTask();
        return false;
    }

    private static async Task<bool> CloseWithoutConfirm(TransferItemsScreen.TransferItemsScreenController controller)
    {
        var screen = controller.Screen;
        if (screen != null)
        {
            if (screen._isReceivingItems != null && screen._isReceivingItems.Value)
            {
                return false;
            }

            if (screen._stashPanel != null && !await screen._stashPanel.TryClose().AsManaged())
            {
                return false;
            }
        }

        // Returning true lets the screen manager finish the close. Do not call CloseScreen()
        // or CloseScreenInterruption() here; those re-enter this patch.
        return true;
    }
}
