using System;
using System.Threading;
using NUnit.Framework;

namespace Juahn.V2.Services.Tests
{
    public sealed class MessageBrokerTests
    {
        private struct Signal : IMessage { }

        private sealed class Listener
        {
            public int Calls;
            public Action During;
            public void Receive(Signal signal) { Calls++; During?.Invoke(); }
            public void Replacement(Signal signal) { Calls += 10; }
        }

        [Test]
        public void RegistrationKeepsCallbackUsableOnlyWhileItsOwnerIsReachable()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Assert.Ignore("The GC isolation test uses a separate managed thread.");
#endif
            var broker = new MessageBroker<Signal>();
            var live = new Listener();
            WeakReference ephemeral = null;
            var worker = new Thread(() =>
            {
                var listener = new Listener();
                broker.Subscribe(listener.Receive);
                ephemeral = new WeakReference(listener);
            });
            worker.Start();
            worker.Join();
            broker.Subscribe(live.Receive);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.That(ephemeral.IsAlive, Is.False);
            broker.Publish(default);
            Assert.That(live.Calls, Is.EqualTo(1));
            GC.KeepAlive(live);
        }

        [Test]
        public void SafePublishUsesOriginalHandlersEvenWhenReplacedOrCleared()
        {
            var broker = new MessageBroker<Signal>();
            var first = new Listener();
            var second = new Listener();
            first.During = () => { broker.Unsubscribe(); broker.Subscribe(second.Replacement); };
            broker.Subscribe(first.Receive);
            broker.Subscribe(second.Receive);
            broker.PublishSafe(default);
            Assert.That(second.Calls, Is.EqualTo(1));
            broker.Publish(default);
            Assert.That(second.Calls, Is.EqualTo(11));
            broker.Subscribe(second.Receive);
            broker.Publish(default);
            Assert.That(second.Calls, Is.EqualTo(12));
            broker.Unsubscribe(second);
            broker.Publish(default);
            Assert.That(second.Calls, Is.EqualTo(12));
            GC.KeepAlive(first);
        }

        [Test]
        public void NestedLivePublishRestoresTheOuterSafeMutationPolicy()
        {
            var broker = new MessageBroker<Signal>();
            var listener = new Listener();
            listener.During = () =>
            {
                listener.During = () => Assert.Throws<InvalidOperationException>(() => broker.Unsubscribe());
                broker.Publish(default);
                broker.Unsubscribe(listener);
            };
            broker.Subscribe(listener.Receive);
            broker.PublishSafe(default);
            broker.Publish(default);
            Assert.That(listener.Calls, Is.EqualTo(2));
        }
    }
}
