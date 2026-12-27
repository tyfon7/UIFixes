using System;
using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class SliderPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new IntSliderPatch(),
            new StepSliderPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    // Change slider values with mouse-wheel
    public class IntSliderPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(IntSlider), nameof(IntSlider.Awake));
        }

        [PatchPostfix]
        public static void Postfix(IntSlider __instance)
        {
            __instance._slider.GetOrAddComponent<SliderMouseListener>().Init(__instance._slider);
        }
    }

    // Change slider values with mouse-wheel
    public class StepSliderPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(StepSlider), nameof(StepSlider.Awake));
        }

        [PatchPostfix]
        public static void Postfix(StepSlider __instance)
        {
            __instance._slider.GetOrAddComponent<SliderMouseListener>().Init(__instance._slider);
        }
    }

    public class SliderMouseListener : MonoBehaviour
    {
        private Slider _slider;

        public SliderMouseListener(IntPtr pointer) : base(pointer) { }

        public void Init(Slider slider)
        {
            _slider = slider;
        }

        public void Update()
        {
            if (_slider == null)
            {
                return;
            }

            if (Input.mouseScrollDelta.y > float.Epsilon)
            {
                _slider.value = Mathf.Min(_slider.value + 1, _slider.maxValue);

            }
            else if (Input.mouseScrollDelta.y < -float.Epsilon)
            {
                _slider.value = Mathf.Max(_slider.value - 1, _slider.minValue);
            }
        }
    }
}