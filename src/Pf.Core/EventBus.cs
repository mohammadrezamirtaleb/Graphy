using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Pf.Core;

public interface IEvent
{
    DateTime Timestamp { get; }
}

public interface IEventBus
{
    IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : IEvent;
    void Publish<TEvent>(TEvent evt) where TEvent : IEvent;
}

public class EventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<Delegate>> _subscriptions = new();
    private readonly object _lock = new();

    public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : IEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (_lock)
        {
            var list = _subscriptions.GetOrAdd(typeof(TEvent), _ => []);
            list.Add(handler);
        }

        return new Unsubscriber(() =>
        {
            lock (_lock)
            {
                if (_subscriptions.TryGetValue(typeof(TEvent), out var list))
                {
                    list.Remove(handler);
                }
            }
        });
    }

    public void Publish<TEvent>(TEvent evt) where TEvent : IEvent
    {
        ArgumentNullException.ThrowIfNull(evt);

        Delegate[] handlers;
        lock (_lock)
        {
            if (!_subscriptions.TryGetValue(typeof(TEvent), out var list) || list.Count == 0)
            {
                return;
            }
            handlers = [.. list];
        }

        foreach (var handler in handlers)
        {
            if (handler is Action<TEvent> action)
            {
                action(evt);
            }
        }
    }

    private sealed class Unsubscriber(Action unsubscribeAction) : IDisposable
    {
        private Action? _action = unsubscribeAction;

        public void Dispose()
        {
            var action = System.Threading.Interlocked.Exchange(ref _action, null);
            action?.Invoke();
        }
    }
}
