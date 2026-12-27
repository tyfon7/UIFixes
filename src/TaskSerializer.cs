using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace UIFixes;

public class TaskSerializerBase : MonoBehaviour
{
    public TaskSerializerBase(IntPtr ptr) : base(ptr) { }

    protected static int GlobalDepth = 0;

    private int _depth;
    private IEnumerator _enumerator;
    private Func<object, System.Threading.Tasks.Task<object>> _func;
    private Func<object, object, bool> _canContinue;
    private System.Threading.Tasks.Task<object> _currentTask;
    private System.Threading.Tasks.TaskCompletionSource _totalTask;

    public System.Threading.Tasks.Task Initialize<T, TaskT>(IEnumerable<T> items, Func<T, System.Threading.Tasks.Task<TaskT>> func, Func<T, TaskT, bool> canContinue = null)
    {
        return InitializeCore(
            items.GetEnumerator(),
            async item =>
            {
                TaskT result = await func((T)item);
                return (object)result;
            },
            canContinue == null ? null : (item, result) => canContinue((T)item, (TaskT)result));
    }

    public System.Threading.Tasks.Task Initialize<T>(IEnumerable<T> items, Action<T> action, Func<T, bool> canContinue = null)
    {
        return InitializeCore(
            items.GetEnumerator(),
            item =>
            {
                action((T)item);
                return System.Threading.Tasks.Task.FromResult<object>(true);
            },
            canContinue == null ? null : (item, _) => canContinue((T)item));
    }

    public System.Threading.Tasks.Task Initialize<T>(IEnumerable<T> items, Func<T, System.Threading.Tasks.Task> func, Func<T, bool> canContinue = null)
    {
        return InitializeCore(
            items.GetEnumerator(),
            async item =>
            {
                try
                {
                    await func((T)item);
                    return true;
                }
                catch (Exception ex)
                {
                    Plugin.Instance?.Logger.LogError($"TaskSerializer item failed: {ex}");
                    return false;
                }
            },
            canContinue == null ? null : (item, _) => canContinue((T)item));
    }

    private System.Threading.Tasks.Task InitializeCore(IEnumerator enumerator, Func<object, System.Threading.Tasks.Task<object>> func, Func<object, object, bool> canContinue)
    {
        // Snapshot now: SortedItemContexts is lazy LINQ. After the first AcceptItem,
        // SelectedItems mutates and a live enumerator would skip or throw.
        var snapshot = new List<object>();
        while (enumerator.MoveNext())
        {
            snapshot.Add(enumerator.Current);
        }

        _enumerator = snapshot.GetEnumerator();
        _func = func;
        _canContinue = canContinue;
        _currentTask = null;
        _totalTask = new System.Threading.Tasks.TaskCompletionSource();

        ++GlobalDepth;
        _depth = GlobalDepth;

        LateUpdate();

        return _totalTask.Task;
    }

    public void Cancel()
    {
        if (_totalTask != null && !_totalTask.Task.IsCompleted)
        {
            _totalTask.TrySetCanceled();
            Complete();
        }
    }

    public void OnDisable()
    {
        Cancel();
    }

    public void LateUpdate()
    {
        if (_totalTask == null || _totalTask.Task.IsCompleted)
        {
            return;
        }

        if (GlobalDepth > _depth)
        {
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
                return;
            }
        }

        if (_enumerator.MoveNext())
        {
            _currentTask = _func(_enumerator.Current);
        }
        else
        {
            Complete();
        }
    }

    private void Complete()
    {
        _totalTask.TrySetResult();
        --GlobalDepth;
        _func = null;
        Destroy(this);
    }
}
