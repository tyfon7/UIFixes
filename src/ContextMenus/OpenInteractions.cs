using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.Injection;

namespace UIFixes;

public class OpenInteractions : ContextInteractions<EItemInfoButton>
{
    public OpenInteractions(System.IntPtr pointer) : base(pointer)
    {
    }

    public OpenInteractions(ItemContext itemContext, ItemUiContext itemUiContext)
        : base(ClassInjector.DerivedConstructorPointer<OpenInteractions>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<ContextInteractions<EItemInfoButton>>(this, itemUiContext);
        _itemContext = itemContext;
        base.AddDynamicInteraction("UIFixesOpenAll", "All".Localized(), (Il2CppSystem.Action)(() => OpenAll()), null, null, null);
    }

    private readonly ItemContext _itemContext;

    public override Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton> AllInteractions
    {
        get { return new Il2CppSystem.Collections.Generic.List<EItemInfoButton>(); }
    }

    public override void ExecuteInteractionInternal(EItemInfoButton interaction)
    {
        OpenAll();
    }

    private void OpenAll()
    {
        if (_itemContext == null || _itemContext.Item is not CompoundItem compoundItem)
        {
            return;
        }

        var taskSerializer = UIContext.gameObject.AddComponent<NestedContainerTaskSerializer>();
        taskSerializer.Initialize(GetNestedContainers(_itemContext), containerContext =>
        {
            if (containerContext != null)
            {
                UIContext.OpenItem(containerContext.Item as CompoundItem, containerContext);
            }

            return Task.CompletedTask;
        });
    }

    public override bool IsActive(EItemInfoButton button)
    {
        return false;
    }

    public override IResult IsInteractive(EItemInfoButton button)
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

public class NestedContainerTaskSerializer : TaskSerializerBase
{
    public NestedContainerTaskSerializer(System.IntPtr pointer) : base(pointer) { }

    public Task Initialize(IEnumerable<ItemContext> items, Func<ItemContext, object> func, Func<ItemContext, bool> canContinue = null)
    {
        return StartSerial(items, func, canContinue);
    }

    public void LateUpdate() => Tick();
    public void OnDisable() => Cancel();
}