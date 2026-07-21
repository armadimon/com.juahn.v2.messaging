# Juahn V2 - Messaging

Typed publish/subscribe message broker for JuahnFrameworkV2. Provides a decoupled communication channel where publishers and subscribers never reference each other directly. One broker instance handles one message type, so there is no runtime type lookup and no boxing of the message.

Namespace: `Juahn.V2.Services`
Unity: `6000.0`

## Install

Add via Unity Package Manager using the git URL:

```
https://github.com/armadimon/com.juahn.v2.messaging.git
```

Or add to `Packages/manifest.json`:

```json
"com.juahn.v2.messaging": "https://github.com/armadimon/com.juahn.v2.messaging.git"
```

## Services

| Service | Description | Docs |
| --- | --- | --- |
| Message Broker | `IMessage` marker, `IMessageBroker<T>` contract, and `MessageBroker<T>` implementation with `Publish`/`PublishSafe`, weak-reference subscriber cleanup, and a circular-publish depth guard. | [Documentation~/MessageBroker.md](Documentation~/MessageBroker.md) |

## Dependencies

Standalone. This package has no dependencies (`"dependencies": {}` in `package.json`).

## How it composes in JuahnFrameworkV2

Messaging is fully independent of the DI and Timing packages — it can be used on its own. In a typical JuahnFrameworkV2 setup it is composed through DI:

- In an `IServiceInstaller` (from `com.juahn.v2.di`), construct a `MessageBroker<T>` per message type and bind it: `registry.Bind<IMessageBroker<PlayerDied>>(new MessageBroker<PlayerDied>())`.
- Resolve `IMessageBroker<T>` wherever you publish or subscribe.

This keeps gameplay systems decoupled: a system publishes a message without knowing who listens, and the DI container owns the broker's lifetime.
