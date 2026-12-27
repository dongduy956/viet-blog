using System.Collections.Concurrent;
using System.Threading.Tasks.Dataflow;
using Microsoft.Extensions.Logging;

namespace Contracts.Persistence;

public abstract class ConcurencyProcess<T> where T : notnull
{
    private readonly BufferBlock<T> _queue;
    private readonly SemaphoreSlim _semaphoreSlim;
    protected readonly ILogger _logger;
    private readonly ConcurrentDictionary<T, byte> _items = new();
    private readonly ConcurrentDictionary<T, Task> _running = new();

    protected ConcurencyProcess(int concurrent, ILogger logger)
    {
        _logger = logger;
        _queue = new BufferBlock<T>(
            new DataflowBlockOptions() { BoundedCapacity = concurrent * 2 }
        );

        _semaphoreSlim = new SemaphoreSlim(concurrent, concurrent);
    }

    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        var processTask = ProcessTask(cancellationToken);
        var queueTask = QueueTask(cancellationToken);

        await Task.WhenAll(queueTask, processTask);
    }

    private async Task QueueTask(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var messages = await PrefetchMessageAsync(_items.Keys, cancellationToken);

                    if (!messages.Any())
                        await Task.Delay(5000, cancellationToken);

                    foreach (var message in messages)
                    {
                        if (!_items.TryAdd(message, 0))
                            continue;

                        try
                        {
                            await _queue.SendAsync(message, cancellationToken);
                        }
                        catch
                        {
                            _items.TryRemove(message, out _);
                            throw;
                        }
                    }
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    _logger.LogError(ex, ex.Message);
                }
            }
        }
        catch (Exception ex)
        {
            if (!cancellationToken.IsCancellationRequested)
                _logger.LogError(ex, ex.Message);
        }
    }

    private async Task ProcessTask(CancellationToken cancellationToken)
    {
        try
        {
            while (await _queue.OutputAvailableAsync(cancellationToken))
            {
                await _semaphoreSlim.WaitAsync(cancellationToken);
                T item;
                try
                {
                    item = await _queue.ReceiveAsync(cancellationToken);
                }
                catch
                {
                    _semaphoreSlim.Release();
                    throw;
                }

                var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _running[item] = completion.Task;
                _ = ObserveAsync(item, completion, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            if (!cancellationToken.IsCancellationRequested)
                _logger.LogError(ex, ex.Message);
        }
        finally
        {
            await Task.WhenAll(_running.Values);
        }
    }

    private async Task ObserveAsync(
        T item,
        TaskCompletionSource completion,
        CancellationToken cancellationToken)
    {
        try
        {
            await ReceiveMessageAsync(item, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, exception.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        finally
        {
            _items.TryRemove(item, out _);
            _semaphoreSlim.Release();
            _running.TryRemove(item, out _);
            completion.TrySetResult();
        }
    }

    protected abstract Task ReceiveMessageAsync(T message, CancellationToken cancellationToken);
    protected abstract Task<IEnumerable<T>> PrefetchMessageAsync(
        IEnumerable<T> excluded,
        CancellationToken cancellationToken
    );
}
