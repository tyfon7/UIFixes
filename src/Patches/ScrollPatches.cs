using System;
using System.Reflection;
using EFT.Hideout;
using EFT.Quests;
using EFT.UI;
using EFT.UI.Chat;
using EFT.UI.Ragfair;
using EFT.UI.Utilities.LightScroller;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIFixes;

public static class ScrollPatches
{
    public static void Enable()
    {
        Plugin.TryEnable(new EnhanceStashScrollingPatch());
        Plugin.TryEnable(new EnchanceTraderStashScrollingPatch());
        Plugin.TryEnable(new EnhanceFleaScrollingPatch());
        Plugin.TryEnable(new EnhanceMailScrollingPatch());

        Plugin.TryEnable(new MouseScrollingSpeedPatch());
        Plugin.TryEnable(new LightScrollerSpeedPatch());

        Plugin.TryEnable(new EnhanceHideoutScrollingPatch());
        Plugin.TryEnable(new EnhanceTaskListScrollingPatch());
        Plugin.TryEnable(new OpenLastTaskPatch());
    }

    private static bool HandleInput(ScrollRect scrollRect)
    {
        if (Plugin.TextboxActive())
        {
            return false;
        }

        if (scrollRect != null)
        {
            if (Settings.UseHomeEnd.Value)
            {
                if (Input.GetKeyDown(KeyCode.Home))
                {
                    scrollRect.verticalNormalizedPosition = 1f;
                    return true;
                }
                if (Input.GetKeyDown(KeyCode.End))
                {
                    scrollRect.verticalNormalizedPosition = 0f;
                    return true;
                }
            }

            if (Settings.RebindPageUpDown.Value)
            {
                if (Input.GetKeyDown(KeyCode.PageUp))
                {
                    Rect contentRect = scrollRect.content.rect;
                    Rect viewRect = scrollRect.RectTransform().rect;
                    float pageSize = viewRect.height / contentRect.height;

                    scrollRect.verticalNormalizedPosition = Math.Min(1f, scrollRect.verticalNormalizedPosition + pageSize);
                    return true;
                }

                if (Input.GetKeyDown(KeyCode.PageDown))
                {
                    Rect contentRect = scrollRect.content.rect;
                    Rect viewRect = scrollRect.RectTransform().rect;
                    float pageSize = viewRect.height / contentRect.height;

                    scrollRect.verticalNormalizedPosition = Math.Max(0f, scrollRect.verticalNormalizedPosition - pageSize);
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HandleInput(LightScroller lightScroller)
    {
        if (lightScroller != null)
        {
            if (Settings.UseHomeEnd.Value)
            {
                if (Input.GetKeyDown(KeyCode.Home))
                {
                    lightScroller.SetScrollPosition(lightScroller._order == LightScroller.EScrollOrder.Straight ? 0f : 1f);
                    return true;
                }
                if (Input.GetKeyDown(KeyCode.End))
                {
                    lightScroller.SetScrollPosition(lightScroller._order == LightScroller.EScrollOrder.Straight ? 1f : 0f);
                    return true;
                }
            }

            if (Settings.RebindPageUpDown.Value)
            {
                if (Input.GetKeyDown(KeyCode.PageUp))
                {
                    var eventData = new PointerEventData(EventSystem.current)
                    {
                        scrollDelta = new Vector2(0f, 25f)
                    };
                    lightScroller.OnScroll(eventData);
                    return true;
                }
                if (Input.GetKeyDown(KeyCode.PageDown))
                {
                    var eventData = new PointerEventData(EventSystem.current)
                    {
                        scrollDelta = new Vector2(0f, -25f)
                    };
                    lightScroller.OnScroll(eventData);
                    return true;
                }
            }
        }

        return false;
    }

    public class KeyScrollListener : MonoBehaviour
    {
        public KeyScrollListener(IntPtr ptr) : base(ptr) { }

        private ScrollRect _scrollRect;

        public UnityEvent OnKeyScroll;

        public void Awake()
        {
            _scrollRect = GetComponent<ScrollRect>();
            OnKeyScroll = new();
        }

        public void Update()
        {
            if (HandleInput(_scrollRect))
            {
                OnKeyScroll?.Invoke();
            }
        }
    }

    public class KeyScroller : MonoBehaviour
    {
        public KeyScroller(IntPtr ptr) : base(ptr) { }

        ScrollRect _scrollRect;

        public void Init(ScrollRect scrollRect)
        {
            _scrollRect = scrollRect;
        }

        public void Update()
        {
            HandleInput(_scrollRect);
        }
    }

    public class LightKeyScroller : MonoBehaviour
    {
        public LightKeyScroller(IntPtr ptr) : base(ptr) { }

        LightScroller _scroller;

        public void Init(LightScroller scroller)
        {
            _scroller = scroller;
        }

        public void Update()
        {
            HandleInput(_scroller);
        }
    }

    // 1.3.5 SimpleStashPanel has no Update/LateUpdate — attach a listener on Show instead of transpiling PageUp/PageDown out of Update.
    public class EnhanceStashScrollingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SimpleStashPanel), nameof(SimpleStashPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix(SimpleStashPanel __instance)
        {
            if (__instance._itemUiContext?.ContextType == EItemUiContextType.TraderScreen)
            {
                return;
            }

            var scroll = __instance._stashScroll ?? __instance.GetComponentInChildren<ScrollRect>();
            if (scroll != null)
            {
                scroll.GetOrAddComponent<KeyScrollListener>();
            }
        }
    }

    public class EnchanceTraderStashScrollingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.Show));
        }

        [PatchPostfix]
        public static void Postfix(TraderDealScreen __instance)
        {
            if (__instance._traderScroll != null)
            {
                __instance._traderScroll.GetOrAddComponent<KeyScrollListener>();
            }

            if (__instance._stashScroll != null)
            {
                __instance._stashScroll.GetOrAddComponent<KeyScrollListener>();
            }
        }
    }

    public class EnhanceFleaScrollingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(OfferViewList), nameof(OfferViewList.Show));
        }

        [PatchPostfix]
        public static void Postfix(OfferViewList __instance)
        {
            if (__instance._scroller != null)
            {
                __instance._scroller.GetOrAddComponent<LightKeyScroller>().Init(__instance._scroller);
            }
        }
    }

    public class EnhanceHideoutScrollingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AreaScreenSubstrate), nameof(AreaScreenSubstrate.Awake));
        }

        [PatchPostfix]
        public static void Postfix(AreaScreenSubstrate __instance)
        {
            ScrollRect scrollRect = __instance.transform.Find("Content/CurrentLevel/CurrentContainer/Scrollview")?.GetComponent<ScrollRect>();
            if (scrollRect == null)
            {
                return;
            }

            scrollRect.GetOrAddComponent<KeyScrollListener>();
        }
    }

    public class EnhanceMailScrollingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MessagesContainer), nameof(MessagesContainer.Show));
        }

        [PatchPostfix]
        public static void Postfix(MessagesContainer __instance)
        {
            if (__instance._scroller != null)
            {
                __instance._scroller.GetOrAddComponent<LightKeyScroller>().Init(__instance._scroller);
            }
        }
    }

    public class MouseScrollingSpeedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ScrollRectNoDrag), nameof(ScrollRectNoDrag.OnScroll));
        }

        [PatchPrefix]
        public static void Prefix(PointerEventData data)
        {
            int multi = Settings.UseRaidMouseScrollMulti.Value && Plugin.InRaid() ? Settings.MouseScrollMultiInRaid.Value : Settings.MouseScrollMulti.Value;
            data.scrollDelta *= multi;
        }
    }

    public class LightScrollerSpeedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(LightScroller), nameof(LightScroller.Scroll));
        }

        [PatchPrefix]
        public static void Prefix(ref float deltaPixels)
        {
            int multi = Settings.UseRaidMouseScrollMulti.Value && Plugin.InRaid() ? Settings.MouseScrollMultiInRaid.Value : Settings.MouseScrollMulti.Value;
            deltaPixels *= multi;
        }
    }

    public class EnhanceTaskListScrollingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(TasksPanel), nameof(TasksPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix(TasksPanel __instance)
        {
            var keyScroller = __instance._scrollRect.GetOrAddComponent<KeyScroller>();
            keyScroller.Init(__instance._scrollRect);
        }
    }

    public class OpenLastTaskPatch : ModulePatch
    {
        private static string LastQuestId = null;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(NotesTask), nameof(NotesTask.Show));
        }

        [PatchPostfix]
        public static void Postfix(NotesTask __instance, Quest quest)
        {
            void OnTaskSelected(bool open)
            {
                LastQuestId = open ? quest.Id : null;
            }

            Toggle toggle = __instance.GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(OnTaskSelected);
            __instance.R().UI.AddDisposable(Il2.Act(() => toggle.onValueChanged.RemoveListener(OnTaskSelected)));

            if (quest.Id == LastQuestId)
            {
                toggle.isOn = true;
            }
        }
    }
}
