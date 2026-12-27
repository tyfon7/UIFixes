using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ChatShared;
using EFT;
using EFT.UI;
using EFT.UI.Chat;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class MailPatches
{
    public static void Enable()
    {
        // Send read requests to the server
        Plugin.TryEnable(new ActuallyReadMessagesPatch());
        Plugin.TryEnable(new ReadMessagesTimerPatch());

        // Show the new message icons for messages with attachments
        Plugin.TryEnable(new AttachmentsAreNewPatch());
        Plugin.TryEnable(new MenuAttachmentsAreNewPatch());
        Plugin.TryEnable(new DialogueViewAttachmentsAreNewPatch());

        // Handle transfer items screen
        Plugin.TryEnable(new UpdateCountsAfterTransferPatch());

        // Block the places that clear AttachmentsNew
        Plugin.TryEnable(new DialogueViewSelectedPatch()); // Upon selecting a dialog
        Plugin.TryEnable(new SkipZeroNewAttachmentsPatch());
        Plugin.TryEnable(new MenuTaskBarPatch()); // Also upon selecting a dialog
        Plugin.TryEnable(new SocialNetworkDisplayPatch()); // Upon receiving a message via socket

        // Best effort to handle expired attachments
        Plugin.TryEnable(new InvokeAttachmentsChangedPatch());
        Plugin.TryEnable(new HandleExpiredMessagesPatch());
    }

    public class ActuallyReadMessagesPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ChatScreen), nameof(ChatScreen.DialogueSelected));
        }

        // Must be prefix because it fires events whose handlers will set Dialog.New to 0
        [PatchPrefix]
        public static void Prefix(ChatScreen __instance, UpdatableChatDialogue dialogue)
        {
            if (dialogue != null)
            {
                dialogue.New = 0;
            }

            if (__instance._social?.SelectedDialogue != null)
            {
                __instance._social.AddDialogueToReadQueue(__instance._social.SelectedDialogue);
            }
        }
    }

    public class ReadMessagesTimerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ChatScreen), nameof(ChatScreen.Update));
        }

        [PatchPrefix]
        public static void Prefix(ChatScreen __instance)
        {
            var dateTime = __instance._lastResponse.AddSeconds(Settings.MailReadQueueTime.Value);
            if (DateTimeExtensions.UtcNow.Ticks > dateTime.Ticks)
            {
                __instance._lastResponse = default;
            }
        }
    }

    public class AttachmentsAreNewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SocialNetwork), nameof(SocialNetwork.DisplayMessage), [typeof(DialogueChatMessage), typeof(UpdatableChatDialogue)]);
        }

        [PatchPrefix]
        public static void Prefix(DialogueChatMessage message, UpdatableChatDialogue dialogue)
        {
            // Normally it won't increment new if it has rewards
            if (message.HasRewards)
            {
                dialogue.New++;
            }
        }
    }

    public class MenuAttachmentsAreNewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MenuTaskBar), nameof(MenuTaskBar.LastMessageUpdatedHandler));
        }

        [PatchPostfix]
        public static void Postfix(MenuTaskBar __instance, Il2CppSystem.Collections.Generic.KeyValuePair<UpdatableChatDialogue, DialogueChatMessage> pair)
        {
            if (!__instance._social.CanReadDialogue(pair.Key))
            {
                return;
            }

            // Normally it won't increment new if it has rewards
            if (pair.Value.HasRewards)
            {
                __instance.NewMessagesCount++;
            }
        }
    }

    public class DialogueViewAttachmentsAreNewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DialogueView), nameof(DialogueView.UpdateLastMessage));
        }

        [PatchPrefix]
        public static void Prefix(DialogueView __instance, DialogueChatMessage message)
        {
            if (__instance._selected)
            {
                return;
            }

            // Normally it won't increment new if it has rewards
            if (message.HasRewards)
            {
                __instance.NewMessagesCount = __instance._dialogue.New;
            }
        }
    }

    public class UpdateCountsAfterTransferPatch : ModulePatch
    {
        private static FieldInfo DialogueViewDialogueField;

        protected override MethodBase GetTargetMethod()
        {
            DialogueViewDialogueField = AccessTools.Field(typeof(DialogueView), "_dialogue");
            return AccessTools.DeclaredMethod(typeof(TransferItemsScreen), nameof(TransferItemsScreen.Close));
        }

        [PatchPostfix]
        public static async void Postfix(TransferItemsScreen __instance)
        {
            if (__instance._messages == null || !__instance._messages.Any())
            {
                return;
            }

            var dialogue = GetDialogFromMessage(__instance._messages.First(), __instance._itemUiContext.Session.SocialNetwork);
            if (dialogue == null)
            {
                return;
            }

            // Need to flush any moves
            await Il2.Managed(__instance._itemUiContext.ClientSession.FlushOperationQueue());

            // count messages that no longer have rewards
            var claimed = __instance._messages.Count(m => !m.DisplayRewardStatus);

            // Update dialog
            dialogue.AttachmentsNew -= claimed;
            if (dialogue.AttachmentsNew <= 0)
            {
                dialogue.HasMessagesWithRewards = false;
            }

            dialogue.OnDialogueAttachmentsChanged.Invoke();

            // If the chat screen is already open, I have to use UI to reach into it to update the attachment count
            var dialoguesContainer = MonoBehaviourSingleton<CommonUI>.Instance.ChatScreen.transform.Find("DialoguesPart").GetComponent<DialoguesContainer>();
            var dialogueViews = dialoguesContainer.GetComponentsInChildren<DialogueView>();
            var dialogueView = dialogueViews?.FirstOrDefault(dv => DialogueViewDialogueField.GetValue(dv) == dialogue);
            if (dialogueView != null)
            {
                dialogueView.NewAttachmentsMessagesCount = dialogue.AttachmentsNew;
            }

            // update menu
            MonoBehaviourSingleton<PreloaderUI>.Instance.MenuTaskBar.SetNewMessagesCount();
        }

        private static UpdatableChatDialogue GetDialogFromMessage(DialogueChatMessage message, SocialNetwork socialNetwork)
        {
            string dialogueId;
            if (message.Member != null)
            {
                dialogueId = message.Member.Id;
            }
            else if (message.Type == EMessageType.SystemMessage)
            {
                dialogueId = socialNetwork.SystemMember.Id;
            }
            else
            {
                Plugin.Instance.Logger.LogError("UIFixes: Can't find dialogue ID from message");
                return null;
            }

            return socialNetwork.Dialogues.FirstOrDefault(d => d._id == dialogueId);
        }
    }

    // Block places that try to clear AttachmentsNew
    public class MenuTaskBarPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MenuTaskBar), nameof(MenuTaskBar.SetNewMessagesCount));
        }

        [PatchPrefix]
        public static void Prefix(MenuTaskBar __instance)
        {
            // DialogueSelectedHandler is inlined into SetNewMessagesCount in 1.3.5.
            // Zeroing New without clearing attachment badges is done in ChatScreen.DialogueSelected.
        }
    }

    public class DialogueViewSelectedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DialogueView), nameof(DialogueView.SelectView));
        }

        internal static bool SelectingView;

        [PatchPrefix]
        public static void Prefix()
        {
            SelectingView = true;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            SelectingView = false;
        }
    }

    public class SkipZeroNewAttachmentsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.PropertySetter(typeof(DialogueView), nameof(DialogueView.NewAttachmentsMessagesCount));
        }

        [PatchPrefix]
        public static bool Prefix(int value)
        {
            return value != 0 || !DialogueViewSelectedPatch.SelectingView;
        }
    }

    public class SocialNetworkDisplayPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SocialNetwork), nameof(SocialNetwork.DisplayMessage), [typeof(DialogueChatMessage), typeof(UpdatableChatDialogue)]);
        }

        [PatchPrefix]
        public static void Prefix(UpdatableChatDialogue dialogue, ref int __state)
        {
            __state = dialogue != null ? dialogue.AttachmentsNew : 0;
        }

        [PatchPostfix]
        public static void Postfix(DialogueChatMessage message, UpdatableChatDialogue dialogue, int __state)
        {
            if (dialogue == null)
            {
                return;
            }

            if (message.HasRewards)
            {
                dialogue.HasMessagesWithRewards = true;
            }

            if (__state > 0 && dialogue.AttachmentsNew == 0)
            {
                dialogue.AttachmentsNew = __state;
            }
        }
    }

    // Normally this event is invoked when HasMessagesWithRewards changes - but it should be invoked on first load, because 
    // even if the value is the same, it's going from unloaded default value (false) to real value
    public class InvokeAttachmentsChangedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(UpdatableChatDialogue), nameof(UpdatableChatDialogue.UpdateDialogMessages));
        }

        [PatchPrefix]
        public static void Prefix(UpdatableChatDialogue __instance, ref bool __state)
        {
            __state = __instance.MessagesLoaded;
        }

        [PatchPostfix]
        public static void Postfix(UpdatableChatDialogue __instance, bool __state)
        {
            if (!__state && __instance.MessagesLoaded) // if this is first load and it was successful
            {
                __instance.OnDialogueAttachmentsChanged.Invoke();
            }
        }
    }

    public class HandleExpiredMessagesPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DialogueView), nameof(DialogueView.Show));
        }

        // AttachmentsNew is only sent in intial load all dialogs request, and may included expired messages
        // HasMessagesWithRewards is sent when fetching specific dialog and is accurate due to server cleanup
        // Problem here is I only decrement AttachmentsNew when you transfer items
        // When you load a dialog it doesn't update AttachmentsNew, and with pagination I can't tell if there are more messages that have attachments
        // Can handle the 0 attachments case because HasMessagesWithRewards will be false, so in that case can set AttachmentsNew to 0
        // Leaves problematic case of HasMessagesWithRewards = true, but some have expired since the server cleaned up, so count will be off
        [PatchPostfix]
        public static void Postfix(DialogueView __instance)
        {
            __instance.R().UI.AddDisposable(__instance._dialogue.OnDialogueAttachmentsChanged.Bind(Il2.Act(() =>
            {
                if (__instance._dialogue.MessagesLoaded && !__instance._dialogue.HasMessagesWithRewards && __instance._dialogue.AttachmentsNew > 0)
                {
                    __instance._dialogue.AttachmentsNew = 0;
                    __instance.NewAttachmentsMessagesCount = 0;
                    MonoBehaviourSingleton<PreloaderUI>.Instance.MenuTaskBar.SetNewMessagesCount();
                }
            })));
        }
    }
}