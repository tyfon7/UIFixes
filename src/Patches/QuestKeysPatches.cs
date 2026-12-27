using System;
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

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new BigButtonPatch(),
            new DebounceStatusNotifyPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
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

            if (ItemUiContext.Instance != null)
            {
                RecentQuestStatuses[quest.Template.Id] = quest.QuestStatus;

                Action removeQuest = () => RecentQuestStatuses.Remove(quest.Template.Id);
                ItemUiContext.Instance.WaitSeconds(1, removeQuest);
            }

            return true;
        }
    }

    private class ButtonListener : MonoBehaviour
    {
        public DefaultUIButton Button { get; set; }

        public ButtonListener(IntPtr pointer) : base(pointer) { }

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