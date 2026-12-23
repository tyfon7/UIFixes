using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace UIFixes;

// IL2CPP cannot inject generic MonoBehaviours. Concrete serializers inherit this
// non-generic base and forward Unity messages so the state machine actually runs.
public class TaskSerializerBase : MonoBehaviour
{
    public TaskSerializerBase(System.IntPtr pointer) : base(pointer)
    {
    }

    protected static int GlobalDepth = 0;

    private int _depth;
    private Func<object, Task<object>> _func;
    private Func<object, object, bool> _canContinue;
    private IEnumerator _enumerator;
    private Task<object> _currentTask;
    private System.Threading.Tasks.TaskCompletionSource _totalTask;
    private bool _retryScheduled;

    protected Task StartSerial<T, TaskT>(IEnumerable<T> items, Func<T, object> func, Func<T, TaskT, bool> canContinue = null)
    {
        _enumerator = items.GetEnumerator();
        _func = async item => await Il2CppHelpers.UnwrapTask<TaskT>(func((T)item));
        _canContinue = canContinue == null ? null : (item, result) => canContinue((T)item, (TaskT)result);

        _currentTask = null;
        _totalTask = new System.Threading.Tasks.TaskCompletionSource();

        ++GlobalDepth;
        _depth = GlobalDepth;

        Tick();

        return _totalTask.Task;
    }

    // LateUpdate is not reliable on every injected serializer. Advance from the task itself,
    // then wait a frame so the inventory view can catch up the way the old LateUpdate pump did.
    private async void AdvanceWhenComplete(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception ex)
        {
            Plugin.Instance?.Logger.LogError(ex);
        }

        if (_totalTask == null || _totalTask.Task.IsCompleted)
        {
            return;
        }

        await Task.Yield();
        Tick();
    }

    protected Task StartSerial<T>(IEnumerable<T> items, Action<T> action, Func<T, bool> canContinue = null)
    {
        Task<bool> Func(T t)
        {
            action(t);
            return Task.FromResult(true);
        }

        return StartSerial<T, bool>(items, Func, canContinue != null ? (x, _) => canContinue(x) : null);
    }

    protected Task StartSerial<T>(IEnumerable<T> items, Func<T, object> func, Func<T, bool> canContinue = null)
    {
        async Task<bool> Wrapper(T t)
        {
            try
            {
                await Il2CppHelpers.UnwrapTask<bool>(func(t));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        return StartSerial<T, bool>(items, Wrapper, canContinue != null ? (x, _) => canContinue(x) : null);
    }

    public void Cancel()
    {
        if (_totalTask != null && !_totalTask.Task.IsCompleted)
        {
            _totalTask.TrySetCanceled();
            Complete();
        }
    }

    protected void Tick()
    {
        if (_totalTask == null || _totalTask.Task.IsCompleted)
        {
            return;
        }

        // There is a child task serializer running
        if (GlobalDepth > _depth)
        {
            RetrySoon();
            return;
        }

        if (_currentTask != null)
        {
            if (_currentTask.IsCanceled)
            {
                Complete();
                return;
            }

            if (!_currentTask.IsCompleted)
            {
                return;
            }

            if (_canContinue != null && !_canContinue(_enumerator.Current, _currentTask.Result))
            {
                RetrySoon();
                return;
            }
        }

        if (_enumerator.MoveNext())
        {
            _currentTask = _func(_enumerator.Current);
            AdvanceWhenComplete(_currentTask);
        }
        else
        {
            Complete();
        }
    }

    private async void RetrySoon()
    {
        if (_retryScheduled)
        {
            return;
        }

        _retryScheduled = true;
        await Task.Yield();
        _retryScheduled = false;
        Tick();
    }

    private void Complete()
    {
        _totalTask.TrySetResult();
        --GlobalDepth;
        _func = null;
        Destroy(this);
    }
}
