using System.Collections.Concurrent;
using System.Diagnostics;

namespace Beehive.Framework.Runtime;

public class GameDispatcher
{
    private readonly ConcurrentQueue<DispatchWorkItem> _queue = [];
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly Lock _submissionLock = new();
    private bool _completed;
    
    /// <summary>
    /// Queues an action for the game loop without waiting for it to run.
    /// </summary>
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        
        if (!TryEnqueue(new DispatchWorkItem { Callback = action }))
            throw new InvalidOperationException("The dispatcher has completed.");
    }

    /// <summary>
    /// Runs the action immediately on the dispatcher's thread or queues it and returns a task that tracks completion.
    /// </summary>
    public Task InvokeAsync(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        
        // The calling thread is the same as the thread that created it.
        if (_threadId == Environment.CurrentManagedThreadId)
        {
            // At this point, execution is synchronous and will never occur concurrently with the `Complete` method.
            // ReSharper disable once InconsistentlySynchronizedField
            if (_completed)
                return Task.FromException(new InvalidOperationException("The dispatcher has completed."));
            
            try
            {
                action();
                return Task.CompletedTask;
            }
            catch (Exception e)
            {
                return Task.FromException(e);
            }
        }
        
        var completionSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workItem = new DispatchWorkItem { Callback = action, Completion = completionSource };
        
        if (!TryEnqueue(workItem))
            completionSource.TrySetException(new InvalidOperationException("The dispatcher has completed."));
        
        return completionSource.Task;
    }

    internal void ExecutePending(int maxWorkItems = 100)
    {
        // Bound the work per iteration so callbacks that queue more work cannot starve game updates.
        while (maxWorkItems > 0 && _queue.TryDequeue(out var workItem))
        {
            try
            {
                workItem.Callback();
                workItem.Completion?.TrySetResult();
            }
            catch (Exception e)
            {
                workItem.Completion?.TrySetException(e);
                
                // TODO: ReportUnhandledException(exception);
                Debugger.Break();
            }
            
            maxWorkItems--;
        }
    }

    internal void Complete()
    {
        lock (_submissionLock)
        {
            if (_completed) return;
            _completed = true;
        }

        while (_queue.TryDequeue(out var workItem))
        {
            workItem.Completion?.TrySetCanceled();
        }
    }
    
    private bool TryEnqueue(DispatchWorkItem item)
    {
        lock (_submissionLock)
        {
            if (_completed) return false;

            _queue.Enqueue(item);
            return true;
        }
    }
    
    private sealed class DispatchWorkItem
    {
        public required Action Callback { get; init; }

        public TaskCompletionSource? Completion { get; init; }
    }
}
