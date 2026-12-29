using System;
using System.Linq;
using System.Reflection;
using BepInEx.Unity.IL2CPP;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

// Season Backport ships its own multi-select and an AcceptItem no-op for dropping onto a parent container.
// Those patches cancel later items in a UIFixes multi-select drag while still playing the place sound.
public static class SeasonBackportCompatPatches
{
    public const string PluginGuid = "com.sptushonka.seasonbackport.client";

    private static readonly Harmony Harmony = new("com.tyfon.uifixes.seasonbackport");
    private static bool retried;

    public static ModulePatch[] Enable()
    {
        if (!IsPresent())
        {
            return [];
        }

        Apply();

        ModulePatch[] patches = [
            new RetryUnpatchPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public static bool IsPresent()
    {
        return IL2CPPChainloader.Instance.Plugins.ContainsKey(PluginGuid);
    }

    public static void Apply()
    {
        int removed = 0;

        foreach (MethodBase method in HarmonyLib.Harmony.GetAllPatchedMethods().ToArray())
        {
            Patches patchInfo = HarmonyLib.Harmony.GetPatchInfo(method);
            if (patchInfo == null)
            {
                continue;
            }

            foreach (Patch patch in patchInfo.Prefixes
                .Concat(patchInfo.Postfixes)
                .Concat(patchInfo.Transpilers)
                .Concat(patchInfo.Finalizers))
            {
                if (!ShouldOverride(patch))
                {
                    continue;
                }

                Harmony.Unpatch(method, patch.PatchMethod);
                removed++;
            }
        }

        if (removed > 0)
        {
            Plugin.Instance.Log.LogInfo($"Overrode {removed} Season Backport inventory patches so UIFixes multi-select can run");
        }
    }

    private static bool ShouldOverride(Patch patch)
    {
        string fullName = patch.PatchMethod?.DeclaringType?.FullName;
        if (string.IsNullOrEmpty(fullName))
        {
            return false;
        }

        // Dropping onto a parent container is treated as a no-op, which breaks later multi-select items
        // after UIFixes retargets them at Grid.ParentItem.
        if (fullName.Contains("OwnContainerDropPatch", StringComparison.Ordinal))
        {
            return true;
        }

        if (fullName.Contains("SeasonBackport.MultiSelect", StringComparison.Ordinal))
        {
            return true;
        }

        // Season Backport injects its multi-select types into EFT.UI
        return fullName.StartsWith("EFT.UI.MultiSelect", StringComparison.Ordinal) ||
            fullName.StartsWith("EFT.UI.ItemMultiSelect", StringComparison.Ordinal);
    }

    public class RetryUnpatchPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.Update));
        }

        [PatchPostfix]
        public static void Postfix()
        {
            if (retried || !IsPresent())
            {
                return;
            }

            retried = true;
            Apply();
        }
    }
}
