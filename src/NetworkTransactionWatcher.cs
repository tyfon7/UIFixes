using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using EFT.InventoryLogic;
using HarmonyLib;
using Il2CppInterop.Runtime;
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
        Plugin.TryEnable(new NetworkTransactionPatch());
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
        callback = DelegateSupport.ConvertDelegate<Callback>(new Action<IResult>(Callback));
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

    public class NetworkTransactionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemController), nameof(ItemController.RunNetworkTransaction));
        }

        [PatchPrefix]
        [HarmonyPriority(Priority.First)]
        public static void Prefix(ref Callback callback)
        {
            while (Watchers.Count > 0)
            {
                Watchers.Pop().Watch(ref callback);
            }
        }
    }
}