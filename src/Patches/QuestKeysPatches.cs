using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class QuestKeysPatches
{
    public static bool QuestMessageVisible = false;

    public static void Enable()
    {
        new BigButtonPatch().Enable();
        new DebounceStatusNotifyPatch().Enable();
    }

    // Hook up listener to Accept/Complete button
    public class BigButtonPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(QuestView), nameof(QuestView.Awake));
        }

        [PatchPostfix]
        public static void Postfix(QuestView __instance)
        {
            var listener = __instance._button.GetOrAddComponent<ButtonListener>();
            listener.Button = __instance._button;
        }
    }

    public class DebounceStatusNotifyPatch : ModulePatch
    {
        private static readonly Dictionary<MongoID, EQuestStatus> RecentQuestStatuses = [];

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(QuestControllerClient), nameof(QuestControllerClient.TryNotifyConditionalStatusChanged));
        }

        [PatchPrefix]
        public static bool Prefix(Quest quest)
        {
            if (RecentQuestStatuses.TryGetValue(quest.Template.Id, out EQuestStatus status) && status == quest.QuestStatus)
            {
                return false;
            }

            // Trader avatar icons are cached until quest status actually changes.
            TraderAvatarPatches.NotifyQuestStatusChanged();

            if (ItemUiContext.Instance != null)
            {
                RecentQuestStatuses[quest.Template.Id] = quest.QuestStatus;
                ItemUiContext.Instance.WaitSeconds(1, () => RecentQuestStatuses.Remove(quest.Template.Id));
            }

            return true;
        }
    }

    private class ButtonListener : MonoBehaviour
    {
        public ButtonListener(System.IntPtr pointer) : base(pointer)
        {
        }
        public DefaultUIButton Button { get; set; }

        public void Update()
        {
            bool questDialogVisible = ItemUiContext.Instance._delayTypeWindow.gameObject.activeSelf;
            if (!questDialogVisible && Button.Interactable && Input.GetKeyDown(KeyCode.Return))
            {
                Button.OnClick.Invoke();
            }
        }
    }

}