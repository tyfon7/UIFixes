using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.Injection;

namespace UIFixes;

public class OpenInteractions : BaseEmptyContextInteractions
{
    private readonly ItemContext _itemContext;

    public OpenInteractions(IntPtr pointer) : base(pointer)
    {
    }

    public OpenInteractions(ItemContext itemContext, ItemUiContext itemUiContext)
        : base(ClassInjector.DerivedConstructorPointer<OpenInteractions>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<BaseEmptyContextInteractions>(this, itemUiContext);
        _itemContext = itemContext;
        base.AddDynamicInteraction("UIFixesOpenAll", "All", Il2.Act(OpenAll), null, null, null);
    }

    public override bool HasIcons
    {
        get { return false; }
    }

    public override bool HasInteractions => true;

    private void OpenAll()
    {
        if (_itemContext == null || _itemContext.Item is not CompoundItem)
        {
            return;
        }

        var taskSerializer = UIContext.gameObject.AddComponent<TaskSerializerBase>();
        taskSerializer.Initialize(GetNestedContainers(_itemContext), containerContext =>
        {
            if (containerContext != null)
            {
                UIContext.OpenItem(containerContext.Item as CompoundItem, containerContext);
            }

            return Task.CompletedTask;
        });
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
