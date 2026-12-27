using System.Reflection;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class QuickMovePreviewPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new InitPreviewPatch(),
            new KillPreviewPatch()
       ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class InitPreviewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.NewItemView));
        }

        [PatchPostfix]
        public static void Postfix(ItemView __instance)
        {
            var previewer = __instance.GetOrAddComponent<QuickMovePreview>();
            if (previewer != null)
            {
                previewer.Init(__instance.ItemContext, __instance.ItemController, __instance.ItemUiContext);
            }
        }
    }

    public class KillPreviewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.Kill));
        }

        [PatchPostfix]
        public static void Postfix(ItemView __instance)
        {
            var previewer = __instance.GetComponent<QuickMovePreview>();
            if (previewer != null)
            {
                previewer.Kill();
            }
        }
    }
}