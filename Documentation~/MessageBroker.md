# Message Broker

## Purpose

A strongly typed pub/sub channel. `MessageBroker<T>` dispatches a message of type `T` to all current subscribers, so publishers and subscribers stay decoupled. Because the broker is generic per message type, dispatch avoids runtime type-dictionary lookups and message boxing.

## When to use

- To broadcast an event (e.g. `PlayerDied`, `ScoreChanged`) to any number of listeners without the publisher knowing them.
- When you want one broker per message type rather than a single global event bus keyed by `Type`.
- Use `Publish` for the common case; use `PublishSafe` when a handler may subscribe or unsubscribe during the dispatch (chained publishing).

## Public API

### `IMessage`

Marker interface. Every message type published through a broker must implement it: `public struct PlayerDied : IMessage { }`.

### `IMessageBroker<T> where T : IMessage`

| Member | Description |
| --- | --- |
| `void Publish(T message)` | Dispatches `message` by iterating the live subscriber collection. No-op if there are no subscribers. |
| `void PublishSafe(T message)` | Dispatches over a copied snapshot of subscribers, so handlers may subscribe/unsubscribe mid-dispatch. Guarded by a circular-publish depth limit. |
| `void Subscribe(Action<T> action)` | Registers `action`. The subscriber is `action.Target` (the owning instance); one action per subscriber per broker — re-subscribing replaces the previous action. |
| `void Unsubscribe(object? subscriber = null)` | Removes the action owned by `subscriber`. If `subscriber` is `null`, removes **all** subscribers. |

### `MessageBroker<T>`

`sealed class MessageBroker<T> : IMessageBroker<T>` — the implementation. Internal detail: subscribers are keyed by their owning object and held via a `WeakReference`, and there is a `MaxPublishDepth` of `10`.

## Usage

```csharp
using System;
using Juahn.V2.Services;

public readonly struct ScoreChanged : IMessage
{
    public readonly int Score;
    public ScoreChanged(int score) => Score = score;
}

public sealed class Hud
{
    private readonly IMessageBroker<ScoreChanged> _broker;

    public Hud(IMessageBroker<ScoreChanged> broker)
    {
        _broker = broker;
        _broker.Subscribe(OnScoreChanged); // instance method - Target is `this`
    }

    private void OnScoreChanged(ScoreChanged msg) => Debug.Log($"Score: {msg.Score}");

    public void Teardown() => _broker.Unsubscribe(this); // remove just this subscriber
}

// Publishing side (e.g. the score system):
broker.Publish(new ScoreChanged(100));
```

## Gotchas

- **Only instance methods can subscribe.** `Subscribe` requires `action.Target != null`. Passing a static method (or a lambda that captures nothing / is compiler-cached as static) throws `ArgumentException` ("Subscribing a static function ... is not supported."). Subscribe an instance method so the broker can track the owner.
- **One action per subscriber.** Subscribers are keyed by owning object. A second `Subscribe` from the same instance overwrites the first action rather than adding a second.
- **Weak-reference subscriber lifetime.** The broker does **not** keep subscribers alive — it holds them via `WeakReference`. If a subscriber is garbage-collected without unsubscribing, its entry is silently pruned (dead entries are cleaned up at the start of each outermost `Publish`/`PublishSafe`). Do not rely on the broker to root long-lived objects, and still call `Unsubscribe` deterministically when tearing down (GC timing is nondeterministic, so a stale handler may fire until the next collection).
- **`Publish` forbids subscription changes mid-dispatch.** While `Publish` is running (`_isPublishing`), calling `Subscribe` or `Unsubscribe` throws `InvalidOperationException`. If your handlers must add/remove subscribers during dispatch, use `PublishSafe`, which iterates a snapshot and does not set the publishing lock.
- **Circular-publish guard.** Both publish methods track recursion depth; once it reaches `MaxPublishDepth` (10) the call logs `[MessageBroker] ... depth exceeded ...` and returns without dispatching, breaking runaway recursive publish chains. Design message flows so you do not depend on deep re-entrant publishing.
- **`Unsubscribe(null)` clears everyone.** Calling `Unsubscribe()` with no argument (or `null`) removes all subscribers, not just yours. Pass the owning instance to remove a single subscriber.
- **Dispatch order is unspecified.** Keep a strong reference to the handler owner, including any closure object, for as long as it should receive messages.
