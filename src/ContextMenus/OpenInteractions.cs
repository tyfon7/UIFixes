using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.Injection;

namespace UIFixes;

public class OpenInteractions : ContextInteractions<EItemType>
{
    private readonly ItemContext _itemContext;

    public OpenInteractions(IntPtr pointer) : base(pointer) { }

    public OpenInteractions(ItemContext itemContext, ItemUiContext itemUiContext) : base(ClassInjector.DerivedConstructorPointer<OpenInteractions>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<ContextInteractions<EItemType>>(this, itemUiContext);

        _itemContext = itemContext;
    }

    public override void ExecuteInteractionInternal(EItemType interaction)
    {
        if (_itemContext == null || interaction != EItemType.All || _itemContext.Item is not CompoundItem compoundItem)
        {
            return;
        }

        var taskSerializer = new TaskSerializer<ItemContext>(UIContext.gameObject);
        taskSerializer.Initialize(GetNestedContainers(_itemContext), containerContext =>
        {
            if (containerContext != null)
            {
                UIContext.OpenItem(containerContext.Item as CompoundItem, containerContext);
            }

            return Il2CppTasks.Task.CompletedTask;
        });
    }

    public override bool IsActive(EItemType button)
    {
        return button == EItemType.All;
    }

    public override IResult IsInteractive(EItemType button)
    {
        return SuccessfulResult.New;
    }

    public override bool HasIcons
    {
        get { return false; }
    }

    private IEnumerable<ItemContext> GetNestedContainers(ItemContext first)
    {
        var windowRoot = Singleton<PreloaderUI>.Instance;
        CompoundItem parent = first.Item as CompoundItem;

        yield return first;

        while (true)
        {
            var innerContainers = parent.GetFirstLevelItems()
                .Where(i => i != parent)
                .Where(i => i is CompoundItem innerContainer && innerContainer.Grids.Any());
            if (innerContainers.Count() != 1)
            {
                yield break;
            }

            var targetId = innerContainers.First().Id;
            var targetItemView = windowRoot.GetComponentsInChildren<GridItemView>().FirstOrDefault(itemView => itemView.Item.Id == targetId);
            if (targetItemView == null)
            {
                yield return null; // Keeps returning null until the window is open
            }

            parent = targetItemView.Item as CompoundItem;
            yield return targetItemView.ItemContext;
        }
    }
}