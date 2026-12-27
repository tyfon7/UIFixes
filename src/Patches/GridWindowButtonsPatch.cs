using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public class GridWindowButtonsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        var methods = AccessTools.GetDeclaredMethods(typeof(GridWindow));
        foreach (var method in methods)
        {
            if (method.Name != nameof(GridWindow.Show))
            {
                continue;
            }

            var parameters = method.GetParameters();
            if (parameters.Length == 5 && parameters[0].ParameterType == typeof(CompoundItem))
            {
                return method;
            }
        }

        return AccessTools.DeclaredMethod(typeof(GridWindow), nameof(GridWindow.Show));
    }

    [PatchPostfix]
    public static void Postfix(GridWindow __instance)
    {
        var wrappedInstance = __instance.R();
        var item = __instance._item;
        if (Settings.AddContainerButtons.Value && item != null && item.TotalGridWidth > 3)
        {
            Transform closeButton = __instance.transform.Find("Caption Panel/Close Button");
            Image sortBackground = __instance.transform.Find("Caption Panel/Sort Button")?.GetComponent<Image>();

            Button leftButton = CreateButton(closeButton, sortBackground.sprite, EItemAttributeId.RecoilBack);
            leftButton.onClick.AddListener(() => SnapLeft(__instance));
            wrappedInstance.UI.AddDisposable(Il2.Act(() => leftButton.onClick.RemoveAllListeners()));

            Button rightButton = CreateButton(closeButton, sortBackground.sprite, EItemAttributeId.RecoilBack);
            rightButton.transform.Find("X").Rotate(0f, 180f, 0f);
            rightButton.onClick.AddListener(() => SnapRight(__instance));
            wrappedInstance.UI.AddDisposable(Il2.Act(() => rightButton.onClick.RemoveAllListeners()));

            closeButton.SetAsLastSibling();
        }

        LeftRightKeybind leftRightKeybind = __instance.GetOrAddComponent<LeftRightKeybind>();
        leftRightKeybind.Init(__instance);
    }

    private static Button CreateButton(Transform template, Sprite backgroundSprite, EItemAttributeId attributeIcon)
    {
        Transform transform = UnityEngine.Object.Instantiate(template, template.parent, false);

        Image background = transform.GetComponent<Image>();
        background.sprite = backgroundSprite;

        Image icon = transform.Find("X").GetComponent<Image>();
        icon.sprite = Il2.AttrIcon(attributeIcon);
        icon.overrideSprite = null;
        icon.SetNativeSize();

        Button button = transform.GetComponent<Button>();
        button.navigation = new Navigation() { mode = Navigation.Mode.None };

        return button;
    }

    public class LeftRightKeybind : MonoBehaviour
    {
        public LeftRightKeybind(IntPtr ptr) : base(ptr) { }

        private GridWindow _window;

        public void Init(GridWindow window)
        {
            _window = window;
        }

        public void Update()
        {
            if (Plugin.TextboxActive())
            {
                return;
            }

            bool isTopWindow = _window.transform.GetSiblingIndex() == _window.transform.parent.childCount - 1;
            if (Settings.SnapLeftKeybind.Value.IsDown() && isTopWindow)
            {
                SnapLeft(_window);
            }

            if (Settings.SnapRightKeybind.Value.IsDown() && isTopWindow)
            {
                SnapRight(_window);
            }
        }
    }

    private static void SnapLeft(GridWindow window)
    {
        RectTransform inspectRect = (RectTransform)window.transform;
        inspectRect.anchoredPosition = new Vector2((float)Screen.width / 4f / inspectRect.lossyScale.x, inspectRect.anchoredPosition.y);
    }

    private static void SnapRight(GridWindow window)
    {
        RectTransform inspectRect = (RectTransform)window.transform;
        inspectRect.anchoredPosition = new Vector2((float)Screen.width * 3f / 4f / inspectRect.lossyScale.x, inspectRect.anchoredPosition.y);
    }
}
