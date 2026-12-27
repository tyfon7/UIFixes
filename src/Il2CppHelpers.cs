using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace UIFixes;

internal static class Il2CppLinq
{
    public static Il2CppSystem.Collections.Generic.List<T> ToIl2CppList<T>(this IEnumerable<T> source)
    {
        var list = new Il2CppSystem.Collections.Generic.List<T>();
        if (source == null)
        {
            return list;
        }

        foreach (var item in source)
        {
            list.Add(item);
        }

        return list;
    }

    public static Il2CppSystem.Collections.Generic.List<T> ToIl2CppList<T>(this Il2CppSystem.Collections.Generic.IEnumerable<T> source)
    {
        var list = new Il2CppSystem.Collections.Generic.List<T>();
        if (source == null)
        {
            return list;
        }

        foreach (var item in source)
        {
            list.Add(item);
        }

        return list;
    }
}

internal static class Il2
{
    public static Il2CppReferenceArray<T> Arr<T>(params T[] items) where T : Il2CppObjectBase
    {
        return new Il2CppReferenceArray<T>(items);
    }

    public static Il2CppSystem.Collections.Generic.List<T> List<T>(params T[] items)
    {
        var list = new Il2CppSystem.Collections.Generic.List<T>();
        foreach (var item in items)
        {
            list.Add(item);
        }

        return list;
    }

    public static Il2CppSystem.Action Act(Action action)
    {
        return action;
    }

    public static Il2CppSystem.Action<T> Act<T>(Action<T> action)
    {
        return action;
    }

    public static Il2CppSystem.Action<T1, T2> Act<T1, T2>(Action<T1, T2> action)
    {
        return action;
    }

    public static Il2CppSystem.Func<T> Fn<T>(Func<T> func)
    {
        return func;
    }

    public static Il2CppSystem.Func<T, TResult> Fn<T, TResult>(Func<T, TResult> func)
    {
        return func;
    }

    public static async System.Threading.Tasks.Task Managed(Il2CppSystem.Threading.Tasks.Task task)
    {
        if (task != null)
        {
            await task;
        }
    }

    public static async System.Threading.Tasks.Task<T> Managed<T>(Il2CppSystem.Threading.Tasks.Task<T> task)
    {
        if (task == null)
        {
            return default;
        }

        return await task;
    }

    public static Il2CppSystem.Enum AttrId(EFT.InventoryLogic.EItemAttributeId id)
    {
        return (Il2CppSystem.Enum)Il2CppSystem.Enum.ToObject(Il2CppType.Of<EFT.InventoryLogic.EItemAttributeId>(), (int)id);
    }

    public static UnityEngine.Sprite AttrIcon(EFT.InventoryLogic.EItemAttributeId id)
    {
        return EFTHardSettings.Instance.StaticIcons.ItemAttributeSprites[id];
    }

    public static bool IsType(Il2CppSystem.Type il2CppType, System.Type managedType)
    {
        if (il2CppType == null || managedType == null)
        {
            return false;
        }

        return il2CppType.FullName == managedType.FullName;
    }
}
