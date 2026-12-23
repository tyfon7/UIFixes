using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class AFKPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new KillAFKTimerStartPatch(),
            new KillAFKTimerStopPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class KillAFKTimerStartPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AFKMonitor), nameof(AFKMonitor.Start));
        }

        [PatchPrefix]
        public static bool Prefix()
        {
            return false; // nope
        }
    }

    // To avoid errors from the fact that it never actually started
    public class KillAFKTimerStopPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AFKMonitor), nameof(AFKMonitor.Stop));
        }

        [PatchPrefix]
        public static bool Prefix()
        {
            return false; // nope
        }
    }
}