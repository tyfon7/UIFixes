using System.Reflection;
using EFT;
using EFT.UI;
using EFT.UI.Chat;
using EFT.UI.Screens;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class KeepMessagesOpenPatches
{
    private static bool ReopenMessages = false;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new SniffChatPanelClosePatch(),
            new ReopenMessagesPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class SniffChatPanelClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ChatScreen), nameof(ChatScreen.ProcessRewards));
        }

        [PatchPostfix]
        public static void Postfix()
        {
            if (Settings.KeepMessagesOpen.Value)
            {
                ReopenMessages = true;
            }
        }
    }

    public class ReopenMessagesPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MainMenuShowOperation), nameof(MainMenuShowOperation.ScreenChangeHandler));
        }

        [PatchPostfix]
        public static void Postfix(MainMenuShowOperation __instance, EEftScreenType eftScreenType)
        {
            if (Settings.KeepMessagesOpen.Value && eftScreenType != EEftScreenType.TransferItems && ReopenMessages)
            {
                ReopenMessages = false;
                __instance.ShowScreen(EMenuType.Chat, true);
            }
        }
    }
}