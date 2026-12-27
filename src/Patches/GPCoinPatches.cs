using System.Globalization;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class GPCoinPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new MoneyPanelPatch(),
            new MoneyPanelTMPTextPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class MoneyPanelPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DisplayMoneyPanel), nameof(DisplayMoneyPanel.Show));
        }

        [PatchPrefix]
        public static bool Prefix(DisplayMoneyPanel __instance, Il2CppCollections.IEnumerable<Item> inventoryItems)
        {
            if (!Settings.ShowGPCurrency.Value)
            {
                return true;
            }

            __instance.ShowGameObject();

            Transform gpCoinsTransform = __instance.transform.Find("GPCoins");
            if (gpCoinsTransform == null)
            {
                Transform dollars = __instance._dollars.transform.parent;
                gpCoinsTransform = UnityEngine.Object.Instantiate(dollars, __instance.transform, false);
                gpCoinsTransform.name = "GPCoins";

                Image icon = (gpCoinsTransform.Find("Image") ?? gpCoinsTransform.Find("DollarsImage")).GetComponent<Image>();
                icon.name = "GPImage";
                icon.sprite = EFTHardSettings.Instance.StaticIcons.GetSmallCurrencySign(CurrencyUtil.GetCurrencyId(ECurrencyType.GP));

                LayoutElement imageLayout = icon.GetComponent<LayoutElement>();
                imageLayout.preferredHeight = -1f;
                imageLayout.preferredWidth = -1f;

                Transform label = gpCoinsTransform.Find("Label") ?? gpCoinsTransform.Find("DollarsText");
                label.name = "GPLabel";

                Settings.ShowGPCurrency.Subscribe(enabled =>
                {
                    if (!enabled && gpCoinsTransform != null)
                    {
                        UnityEngine.Object.Destroy(gpCoinsTransform.gameObject);
                    }
                });
            }

            TextMeshProUGUI gpLabel = gpCoinsTransform.Find("GPLabel").GetComponent<TextMeshProUGUI>();

            var sums = InventoryExtension.GetMoneySums(inventoryItems);

            NumberFormatInfo numberFormatInfo = new() { NumberGroupSeparator = " " };

            __instance._roubles.text = sums[ECurrencyType.RUB].ToString("N0", numberFormatInfo);
            __instance._euros.text = sums[ECurrencyType.EUR].ToString("N0", numberFormatInfo);
            __instance._dollars.text = sums[ECurrencyType.USD].ToString("N0", numberFormatInfo);
            gpLabel.text = sums[ECurrencyType.GP].ToString("N0", numberFormatInfo);

            return false;
        }
    }

    public class MoneyPanelTMPTextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DisplayMoneyPanelTMPText), nameof(DisplayMoneyPanelTMPText.Show));
        }

        [PatchPrefix]
        public static bool Prefix(DisplayMoneyPanelTMPText __instance, Il2CppCollections.IEnumerable<Item> inventoryItems)
        {
            if (!Settings.ShowGPCurrency.Value)
            {
                return true;
            }

            __instance.ShowGameObject();

            Transform gpCoinsTransform = __instance.transform.Find("GP");
            if (gpCoinsTransform == null)
            {
                Transform dollars = __instance.transform.Find("USD");
                gpCoinsTransform = UnityEngine.Object.Instantiate(dollars, __instance.transform, false);
                gpCoinsTransform.name = "GP";

                Settings.ShowGPCurrency.Subscribe(enabled =>
                {
                    if (!enabled && gpCoinsTransform != null)
                    {
                        UnityEngine.Object.Destroy(gpCoinsTransform.gameObject);
                    }
                });
            }

            TextMeshProUGUI gpCoins = gpCoinsTransform.GetComponent<TextMeshProUGUI>();

            var sums = InventoryExtension.GetMoneySums(inventoryItems);

            NumberFormatInfo numberFormatInfo = new() { NumberGroupSeparator = " " };

            __instance._roubles.text = CurrencyUtil.GetCurrencyChar(ECurrencyType.RUB) + " " + sums[ECurrencyType.RUB].ToString("N0", numberFormatInfo);
            __instance._euros.text = CurrencyUtil.GetCurrencyChar(ECurrencyType.EUR) + " " + sums[ECurrencyType.EUR].ToString("N0", numberFormatInfo);
            __instance._dollars.text = CurrencyUtil.GetCurrencyChar(ECurrencyType.USD) + " " + sums[ECurrencyType.USD].ToString("N0", numberFormatInfo);
            gpCoins.text = "GP " + sums[ECurrencyType.GP].ToString("N0", numberFormatInfo);

            return false;
        }
    }
}