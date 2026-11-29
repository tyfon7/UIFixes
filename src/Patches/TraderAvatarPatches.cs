using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using SPT.Reflection.Patching;
using SPT.Reflection.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class TraderAvatarPatches
{
    public static void Enable()
    {
        new CreateIconsPatch().Enable();
        new ShowIconsPatch().Enable();
        new QuestListItemPatch().Enable();
        new HandoverPatch().Enable();
    }

    public static void NotifyQuestStatusChanged()
    {
        HandInIndex.InvalidateIcons();
    }

    public class CreateIconsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderAvatar), nameof(TraderAvatar.Show));
        }

        [PatchPrefix]
        public static void Prefix(TraderAvatar __instance)
        {
            Transform operationalQuests = __instance.transform.Find("QuestsIcons/AvailableOperationsQuests");
            if (operationalQuests == null && Settings.DailyQuestIcon.Value)
            {
                var clone = UnityEngine.Object.Instantiate(__instance._availableToStartQuestsIcon, __instance._availableToStartQuestsIcon.transform.parent, false);
                clone.name = "AvailableOperationsQuests";
                clone.transform.SetSiblingIndex(__instance._availableToStartQuestsIcon.transform.GetSiblingIndex() + 1);

                var image = clone.GetComponent<Image>();
                image.sprite = EFTHardSettings.Instance.StaticIcons.QuestIconTypeSprites[EQuestIconType.Daily];
                image.color = new Color(0.55f, 1f, 0.2f, 1f);
                image.rectTransform.sizeDelta = new Vector2(20f, 20f);

                var group = clone.GetComponentInParent<VerticalLayoutGroup>();
                group.childAlignment = TextAnchor.UpperCenter;
                group.spacing = -5f;
                var groupRect = group.RectTransform();
                groupRect.anchorMin = new Vector2(1f, 1f);
                groupRect.localPosition = new Vector3(groupRect.localPosition.x - 15f, groupRect.localPosition.y, groupRect.localPosition.z);
            }

            Transform handInQuests = __instance.transform.Find("QuestsIcons/AvailableHandInQuests");
            if (handInQuests == null && Settings.HandOverQuestItemsIcon.Value)
            {
                var clone = UnityEngine.Object.Instantiate(__instance._availableToFinishQuestsIcon, __instance._availableToFinishQuestsIcon.transform.parent, false);
                clone.name = "AvailableHandInQuests";
                clone.transform.SetSiblingIndex(__instance._availableToFinishQuestsIcon.transform.GetSiblingIndex());

                var image = clone.GetComponent<Image>();
                image.sprite = EFTHardSettings.Instance.StaticIcons.QuestIconTypeSprites[EQuestIconType.PickUp];
                image.color = Color.cyan;
                image.rectTransform.sizeDelta = new Vector2(22f, 22f);
            }
        }
    }

    public class ShowIconsPatch : ModulePatch
    {
        private struct IconCache
        {
            public int Generation;
            public bool ShowDaily;
        }

        // UpdateConditionalStatus runs for every trader every frame (~70 calls). The icon result only
        // changes when inventory or quest status changes, so each avatar recomputes once per change.
        private static readonly Dictionary<int, IconCache> Applied = [];

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderAvatar), nameof(TraderAvatar.UpdateConditionalStatus));
        }

        [PatchPostfix]
        public static void Postfix(
            TraderAvatar __instance,
            Profile.TraderInfo ____traderInfo,
            QuestController ____questController)
        {
            bool dailyIcon = Settings.DailyQuestIcon.Value;
            bool handInIcon = Settings.HandOverQuestItemsIcon.Value;
            if (!dailyIcon && !handInIcon)
            {
                return;
            }

            int generation = (HandInIndex.IconGeneration * 4) + (dailyIcon ? 1 : 0) + (handInIcon ? 2 : 0);
            int avatarId = __instance.GetInstanceID();
            if (Applied.TryGetValue(avatarId, out IconCache cached) && cached.Generation == generation)
            {
                // Vanilla turns the normal "available" icon back on every refresh.
                if (cached.ShowDaily)
                {
                    __instance._availableToStartQuestsIcon.SetActive(false);
                }

                return;
            }

            var traderQuests = ____questController.Quests.GetQuests(____traderInfo.Id);

            // Differentiate between daily and non-daily quests available for start.
            // The daily icon only shows when every startable quest is a daily.
            bool showDailyIcon = false;
            if (dailyIcon)
            {
                bool anyStartable = false;
                bool anyNonDaily = false;
                foreach (Quest quest in traderQuests)
                {
                    if (quest.QuestStatus != EQuestStatus.AvailableForStart)
                    {
                        continue;
                    }

                    anyStartable = true;
                    if (quest is not DailyQuest)
                    {
                        anyNonDaily = true;
                        break;
                    }
                }

                if (anyStartable && !anyNonDaily)
                {
                    __instance._availableToStartQuestsIcon.SetActive(false);
                    showDailyIcon = true;
                }
            }

            Transform operationalQuestsIcon = __instance.transform.Find("QuestsIcons/AvailableOperationsQuests");
            if (operationalQuestsIcon != null)
            {
                operationalQuestsIcon.gameObject.SetActive(showDailyIcon);
            }

            // Show quests that have turn-ins available. Every trader avatar refreshes together,
            // so the stash is indexed once and reused for the rest of the burst.
            bool handInsAvailable = false;
            if (handInIcon)
            {
                HandInIndex.Ensure(____questController.InventoryController);
                handInsAvailable = QuestHandInAvailable(traderQuests, ____questController.InventoryController.Inventory);
            }

            Transform handInQuestsIcon = __instance.transform.Find("QuestsIcons/AvailableHandInQuests");
            if (handInQuestsIcon != null)
            {
                handInQuestsIcon.gameObject.SetActive(handInsAvailable);
            }

            Applied[avatarId] = new IconCache { Generation = generation, ShowDaily = showDailyIcon };
        }
    }

    public class QuestListItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(QuestListItem), nameof(QuestListItem.UpdateView));
        }

        [PatchPostfix]
        public static void Postfix(QuestListItem __instance, Image ____lockedIcon)
        {
            Inventory inventory = PatchConstants.BackEndSession?.Profile?.Inventory;
            if (inventory == null)
            {
                return;
            }

            if (Settings.QuestHandOverQuestItemsIcon.Value && inventory.Stash.Owner is InventoryController controller)
            {
                HandInIndex.Ensure(controller);
            }

            var iconTransform = ____lockedIcon.transform.parent.Find("AvailableHandInIcon");
            if (Settings.QuestHandOverQuestItemsIcon.Value &&
                __instance.Quest.QuestStatus == EQuestStatus.Started &&
                QuestHandInAvailable([__instance.Quest], inventory))
            {
                if (iconTransform == null)
                {
                    var handInIcon = UnityEngine.Object.Instantiate(____lockedIcon, ____lockedIcon.transform.parent, false);
                    handInIcon.name = "AvailableHandInIcon";

                    var image = handInIcon.GetComponent<Image>();
                    image.sprite = EFTHardSettings.Instance.StaticIcons.QuestIconTypeSprites[EQuestIconType.PickUp];
                    image.color = Color.cyan;
                    //image.rectTransform.sizeDelta = new Vector2(22f, 22f);

                    iconTransform = handInIcon.transform;
                }

                iconTransform.gameObject.SetActive(true);
            }
            else if (iconTransform != null)
            {
                iconTransform.gameObject.SetActive(false);
            }
        }
    }

    public class HandoverPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(QuestControllerClientBackend), nameof(QuestControllerClientBackend.HandoverItem));
        }

        [PatchPostfix]
        public static async void Postfix(Quest quest, Task<IResult> __result)
        {
            var result = await __result;

            // Partial handovers do not change quest status, but the icons still need a refresh.
            // The removed item was already applied to the cache by the inventory event.
            if (result.Succeed)
            {
                quest.CallOnStatusChangedEvent(quest, false);
            }
        }
    }

    /// <summary>
    /// Counts of item templates the player is holding. Built once, then each add or remove adjusts the
    /// item from that event. A turn-in does not walk the stash again.
    /// </summary>
    private static class HandInIndex
    {
        private static InventoryController _controller;
        private static bool _valid;

        public static int IconGeneration { get; private set; }

        private static readonly Dictionary<MongoID, int> Templates = [];
        private static readonly Dictionary<MongoID, int> FirTemplates = [];
        private static readonly Dictionary<MongoID, int> Stacks = [];
        private static readonly Dictionary<ECurrencyType, int> Money = [];
        private static readonly Dictionary<Condition, bool> DeepResults = [];

        public static void Ensure(InventoryController controller)
        {
            if (controller == null)
            {
                return;
            }

            if (_controller != controller)
            {
                Unbind();
                _controller = controller;
                _controller.AddItemEvent += OnItemAdded;
                _controller.RemoveItemEvent += OnItemRemoved;
                _controller.RefreshItemEvent += OnItemRefreshed;
                _controller.OnProfileUpdate += OnProfileUpdated;
                _valid = false;
            }

            if (_valid)
            {
                return;
            }

            Templates.Clear();
            FirTemplates.Clear();
            Stacks.Clear();
            Money.Clear();
            DeepResults.Clear();

            foreach (Item item in controller.Inventory.GetPlayerItems(EPlayerItems.NonQuestItemsExceptHideoutStashes))
            {
                TrackAdd(item);
            }

            _valid = true;
            IconGeneration++;
        }

        public static void InvalidateIcons()
        {
            IconGeneration++;
        }

        public static bool HasTemplate(MongoID templateId, bool foundInRaid)
        {
            Dictionary<MongoID, int> counts = foundInRaid ? FirTemplates : Templates;
            return counts.TryGetValue(templateId, out int count) && count > 0;
        }

        public static bool HasCurrency(ECurrencyType currency)
        {
            return Money.TryGetValue(currency, out int amount) && amount > 0;
        }

        public static bool Deep(Condition condition, Func<bool> evaluate)
        {
            if (DeepResults.TryGetValue(condition, out bool available))
            {
                return available;
            }

            available = evaluate();
            DeepResults[condition] = available;
            return available;
        }

        private static void OnItemAdded(AddItemEventArgs eventArgs)
        {
            if (_valid && eventArgs.Status == CommandStatus.Succeed && TrackAdd(eventArgs.Item))
            {
                Changed();
            }
        }

        private static void OnItemRemoved(RemoveItemEventArgs eventArgs)
        {
            if (_valid && eventArgs.Status == CommandStatus.Succeed && TrackRemove(eventArgs.Item))
            {
                Changed();
            }
        }

        // Partial sales and payouts that merge into an existing stack change StackObjectsCount
        // without adding or removing the item.
        private static void OnItemRefreshed(RefreshItemEventArgs eventArgs)
        {
            if (_valid && TrackRefresh(eventArgs.Item))
            {
                Changed();
            }
        }

        // Raid loot, flea payouts, and quest rewards applied by the server land as a profile update.
        // Drop the index and let the next icon refresh read the inventory once.
        private static void OnProfileUpdated()
        {
            if (!_valid)
            {
                return;
            }

            _valid = false;
            IconGeneration++;
        }

        private static void Changed()
        {
            DeepResults.Clear();
            IconGeneration++;
        }

        private static int StackCount(Item item)
        {
            return item.StackObjectsCount > 0 ? item.StackObjectsCount : 1;
        }

        private static bool TrackAdd(Item item)
        {
            if (item == null)
            {
                return false;
            }

            int stack = StackCount(item);
            if (Stacks.TryGetValue(item.Id, out int known))
            {
                if (stack == known)
                {
                    return false;
                }

                Stacks[item.Id] = stack;
                ApplyDelta(item, stack - known);
                return true;
            }

            Stacks[item.Id] = stack;
            ApplyDelta(item, stack);
            return true;
        }

        private static bool TrackRemove(Item item)
        {
            if (item == null)
            {
                return false;
            }

            int stack = Stacks.TryGetValue(item.Id, out int known) ? known : StackCount(item);
            Stacks.Remove(item.Id);
            ApplyDelta(item, -stack);
            return true;
        }

        private static bool TrackRefresh(Item item)
        {
            if (item == null)
            {
                return false;
            }

            if (!Stacks.ContainsKey(item.Id))
            {
                return TrackAdd(item);
            }

            int stack = StackCount(item);
            int known = Stacks[item.Id];
            if (stack == known)
            {
                return false;
            }

            Stacks[item.Id] = stack;
            ApplyDelta(item, stack - known);
            return true;
        }

        private static void ApplyDelta(Item item, int delta)
        {
            if (delta == 0)
            {
                return;
            }

            AddCount(Templates, item.TemplateId, delta);
            if (item.SpawnedInSession)
            {
                AddCount(FirTemplates, item.TemplateId, delta);
            }

            // Custom currencies are MoneyTemplate but are not in the game's currency table.
            // GetCurrencyTypeById throws for those, and that exception was aborting the trader screen.
            if (Singleton<ItemFactory>.Instance.ItemTemplates.TryGetValue(item.TemplateId, out ItemTemplate template) &&
                template is MoneyTemplate &&
                TryGetCurrency(item.TemplateId, out ECurrencyType currency))
            {
                Money.TryGetValue(currency, out int amount);
                int updated = amount + delta;
                if (updated > 0)
                {
                    Money[currency] = updated;
                }
                else
                {
                    Money.Remove(currency);
                }
            }
        }

        public static bool TryGetCurrency(MongoID templateId, out ECurrencyType currency)
        {
            try
            {
                currency = CurrencyUtil.GetCurrencyTypeById(templateId);
                return true;
            }
            catch (KeyNotFoundException)
            {
                currency = default;
                return false;
            }
        }

        private static void AddCount(Dictionary<MongoID, int> counts, MongoID templateId, int delta)
        {
            counts.TryGetValue(templateId, out int count);
            int updated = count + delta;
            if (updated > 0)
            {
                counts[templateId] = updated;
            }
            else
            {
                counts.Remove(templateId);
            }
        }

        private static void Unbind()
        {
            if (_controller == null)
            {
                return;
            }

            _controller.AddItemEvent -= OnItemAdded;
            _controller.RemoveItemEvent -= OnItemRemoved;
            _controller.RefreshItemEvent -= OnItemRefreshed;
            _controller.OnProfileUpdate -= OnProfileUpdated;
            _controller = null;
            _valid = false;
        }
    }

    private static bool QuestHandInAvailable(IEnumerable<Quest> quests, Inventory inventory)
    {
        foreach (Quest quest in quests)
        {
            if (quest.QuestStatus != EQuestStatus.Started)
            {
                continue;
            }

            if (!quest.Conditions.TryGetValue(EQuestStatus.AvailableForFinish, out var finishConditions))
            {
                continue;
            }

            var childConditions = ConditionalObjectivesView<QuestObjectiveView>.GetChildConditions(finishConditions);
            foreach (Condition condition in finishConditions)
            {
                if (childConditions.Contains(condition) || !quest.CheckVisibilityStatus(condition) || quest.IsConditionDone(condition))
                {
                    continue;
                }

                if (ConditionHandInAvailable(condition, inventory))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ConditionHandInAvailable(Condition condition, Inventory inventory)
    {
        if (condition is ConditionHandoverItem conditionHandoverItem)
        {
            if (conditionHandoverItem.target == null || conditionHandoverItem.target.Length == 0 || string.IsNullOrEmpty(conditionHandoverItem.target[0]))
            {
                return false;
            }

            if (!Singleton<ItemFactory>.Instance.ItemTemplates.TryGetValue(conditionHandoverItem.target[0], out var template))
            {
                return false;
            }

            if (template is MoneyTemplate)
            {
                return HandInIndex.TryGetCurrency(conditionHandoverItem.target[0], out ECurrencyType currencyTypeById) &&
                    HandInIndex.HasCurrency(currencyTypeById);
            }

            // Dogtag level and durability filters cannot be answered from a template set.
            float dogtagLevel = conditionHandoverItem.dogtagLevel;
            float minDurability = conditionHandoverItem.minDurability;
            float maxDurability = conditionHandoverItem.maxDurability;
            if (dogtagLevel > 0f || minDurability > 0f || (maxDurability > 0f && maxDurability < 100f))
            {
                return HandInIndex.Deep(condition, () => QuestController.GetItemsForCondition(inventory, conditionHandoverItem).Any());
            }

            bool foundInRaid = conditionHandoverItem.onlyFoundInRaid;
            foreach (string target in conditionHandoverItem.target)
            {
                if (!string.IsNullOrEmpty(target) && HandInIndex.HasTemplate(target, foundInRaid))
                {
                    return true;
                }
            }

            return false;
        }

        if (condition is ConditionWeaponAssembly conditionWeaponAssembly)
        {
            return HandInIndex.Deep(condition, () =>
            {
                int count = Inventory.GetWeaponAssembly(inventory.GetPlayerItems(EPlayerItems.NonQuestItemsExceptHideoutStashes), conditionWeaponAssembly).Count;
                return count >= conditionWeaponAssembly.value;
            });
        }

        return false;
    }
}