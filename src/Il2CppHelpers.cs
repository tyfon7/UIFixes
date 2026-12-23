using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace UIFixes;

public static class Il2CppHelpers
{
    public static bool Same(object left, object right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        if (left is Il2CppObjectBase leftObj && right is Il2CppObjectBase rightObj)
        {
            return leftObj.Pointer == rightObj.Pointer;
        }

        return ReferenceEquals(left, right);
    }

    public static GridItemAddress AsGridAddress(ItemAddress address)
    {
        return address == null ? null : address.TryCast<GridItemAddress>();
    }

    public static bool SameLocation(LocationInGrid left, LocationInGrid right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return left.x == right.x && left.y == right.y && left.r == right.r;
    }

    public static float CellSize
    {
        get
        {
            int cellSize = GridView.CELL_SIZE;
            return cellSize > 0 ? cellSize : 63f;
        }
    }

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

    public static List<T> ToManagedList<T>(this IEnumerable<T> source)
    {
        var list = new List<T>();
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

    public static List<T> ToManagedList<T>(this Il2CppSystem.Collections.Generic.IEnumerable<T> source)
    {
        var list = new List<T>();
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

    public static List<T> GetAllAssembledItemsManaged<T>(this Item item) where T : Item
    {
        var assembled = new Il2CppSystem.Collections.Generic.List<T>();
        item.GetAllAssembledItems(assembled);
        return assembled.ToManagedList();
    }

    public static TEnum ToManagedEnum<TEnum>(this Il2CppSystem.Enum value) where TEnum : struct, Enum
    {
        if (value == null)
        {
            return default;
        }

        if (int.TryParse(value.ToString(), out int numeric))
        {
            return (TEnum)Enum.ToObject(typeof(TEnum), numeric);
        }

        return Enum.TryParse(value.ToString(), out TEnum parsed) ? parsed : default;
    }

    public static Il2CppSystem.Enum ToIl2CppEnum<TEnum>(this TEnum value) where TEnum : struct, Enum
    {
        return value.BoxIl2Cpp().Cast<Il2CppSystem.Enum>();
    }

    public static Il2CppSystem.Threading.Tasks.Task ToIl2CppTask(this Task task)
    {
        return task.ToIl2Cpp();
    }

    public static Il2CppSystem.Threading.Tasks.Task<T> ToIl2CppTask<T>(this Task<T> task)
    {
        return task.ToIl2Cpp();
    }

    public static void ConstructDerived<TDerived, TBase>(this TDerived instance, params object[] arguments)
        where TDerived : Il2CppObjectBase
        where TBase : Il2CppObjectBase
    {
        ClassInjector.DerivedConstructorBody(instance);
        ClassInjector.InvokeBaseConstructor<TBase>(instance, arguments);
    }

    public static void AddDisposable(this UIElement ui, Action action)
    {
        ui.AddDisposable((Il2CppSystem.Action)action);
    }

    public static void AddManagedDisposable(this UIParent ui, Action action)
    {
        ui.AddDisposable((Il2CppSystem.Action)action);
    }

    public static void AddManagedDisposable(this CompositeDisposable ui, Action action)
    {
        ui.AddDisposable((Il2CppSystem.Action)action);
    }

    public static T GetOrAddComponent<T>(this Component component) where T : Component
    {
        return component.gameObject.GetOrAddComponent<T>();
    }

    public static T GetOrAddComponent<T>(this GameObject gameObject) where T : Component
    {
        if (gameObject.TryGetComponent(out T existing) && existing != null)
        {
            return existing;
        }

        return gameObject.AddComponent<T>();
    }

    public static Il2CppReferenceArray<T> ToIl2CppReferenceArray<T>(this IEnumerable<T> source) where T : Il2CppSystem.Object
    {
        return new Il2CppReferenceArray<T>(source?.ToArray() ?? []);
    }

    public static Il2CppReferenceArray<Il2CppSystem.Type> ComponentTypes(params System.Type[] types)
    {
        var il2cppTypes = new Il2CppSystem.Type[types.Length];
        for (int i = 0; i < types.Length; i++)
        {
            il2cppTypes[i] = Il2CppSystem.Type.GetType(types[i].AssemblyQualifiedName);
        }

        return new Il2CppReferenceArray<Il2CppSystem.Type>(il2cppTypes);
    }

    public static async Task<TResult> UnwrapTask<TResult>(object value)
    {
        switch (value)
        {
            case null:
                return default;
            case Task<TResult> typed:
                return await typed;
            case Task task:
                await task;
                return default;
            case Il2CppSystem.Threading.Tasks.Task<TResult> il2CppTyped:
                return await il2CppTyped.AsManaged();
            case Il2CppSystem.Threading.Tasks.Task il2Cpp:
                await il2Cpp.AsManaged();
                return default;
            case TResult result:
                return result;
            default:
                return default;
        }
    }

    public static void HandleExceptions(this Task task)
    {
        task.ContinueWith(t =>
        {
            if (t.Exception != null)
            {
                Plugin.Instance.Logger.LogError(t.Exception);
            }
        }, TaskContinuationOptions.OnlyOnFaulted);
    }

    public static void WaitSeconds(this MonoBehaviour behaviour, float seconds, Action action)
    {
        behaviour.StartCoroutine(WaitSecondsRoutine(seconds, action));
    }

    public static void WaitOneFrame(this MonoBehaviour behaviour, Action action)
    {
        behaviour.StartCoroutine(WaitOneFrameRoutine(action));
    }

    private static IEnumerator WaitSecondsRoutine(float seconds, Action action)
    {
        yield return new WaitForSeconds(seconds);
        action?.Invoke();
    }

    private static IEnumerator WaitOneFrameRoutine(Action action)
    {
        yield return null;
        action?.Invoke();
    }
}
