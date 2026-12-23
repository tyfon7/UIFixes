using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

// A watcher simply watches for the next ItemController.RunNetworkTransaction and resolves its task when 
// that method completes by calling its callback.
// This class also manages the watchers, ensuring they are called in reverse order (LIFO).
// To use simply call NetworkTransactionWatch.WatchNext()
public class NetworkTransactionWatcher : IDisposable
{
    private static readonly Stack<NetworkTransactionWatcher> Watchers = [];

    public static void Enable()
    {
        new TryRunNetworkTransactionWatcherPatch().Enable();
        new GridViewNetworkTransactionPatch().Enable();
        new SlotViewAcceptItemWatcherPatch().Enable();
    }

    public static NetworkTransactionWatcher WatchNext()
    {
        var watcher = new NetworkTransactionWatcher();
        Watchers.Push(watcher);
        return watcher;
    }

    private Callback _innerCallback;
    private bool _started;
    private bool _disposed;
    private readonly System.Threading.Tasks.TaskCompletionSource _source = new();

    public System.Threading.Tasks.Task Task => _source.Task;

    protected void Watch(ref Callback callback)
    {
        _innerCallback = callback;
        callback = (Callback)(Action<IResult>)Callback;
        _started = true;
    }

    public bool Started()
    {
        return _started;
    }

    public void Dispose()
    {
        if (_disposed || _started || Watchers.Count == 0)
        {
            return;
        }

        if (Watchers.Peek() != this)
        {
            throw new InvalidOperationException("NetworkTransactionWatcher disposed out of order");
        }

        Watchers.Pop();
        _disposed = true;
        _source.TrySetCanceled();
    }

    private void Callback(IResult result)
    {
        try
        {
            _innerCallback?.Invoke(result);
        }
        catch
        {
            _source.TrySetCanceled();
            throw;
        }

        _source.TrySetResult();
    }

    internal void CompleteFromTask()
    {
        _started = true;
        _source.TrySetResult();
    }

    public static async void CompleteUnstartedWhen(Il2CppSystem.Threading.Tasks.Task task)
    {
        var pending = new List<NetworkTransactionWatcher>();
        while (Watchers.Count > 0 && !Watchers.Peek().Started())
        {
            pending.Add(Watchers.Pop());
        }

        if (pending.Count == 0)
        {
            return;
        }

        try
        {
            if (task != null)
            {
                await task.AsManaged();
            }
        }
        finally
        {
            foreach (var watcher in pending)
            {
                watcher.CompleteFromTask();
            }
        }
    }

    // RunNetworkTransaction is inlined into GridView, so watch the task-returning caller instead
    public class TryRunNetworkTransactionWatcherPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemController), nameof(ItemController.TryRunNetworkTransaction));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            CompleteUnstartedWhen(__result);
        }
    }

    // IL2CPP inlines ItemController.RunNetworkTransaction into this GridView helper
    public class GridViewNetworkTransactionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.Method_Private_Task_IOperationResult_0));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task __result)
        {
            CompleteUnstartedWhen(__result);
        }
    }

    // SlotView.AcceptItem inlines TryRunNetworkTransaction, so watchers never see RunNetworkTransaction
    public class SlotViewAcceptItemWatcherPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SlotView), nameof(SlotView.AcceptItem));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task __result)
        {
            CompleteUnstartedWhen(__result);
        }
    }
}