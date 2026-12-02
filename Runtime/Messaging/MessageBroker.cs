#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Juahn.V2.Services
{
    /// <inheritdoc cref="IMessageBroker{T}" />
    public sealed class MessageBroker<T> : IMessageBroker<T> where T : IMessage
    {
        private const int MaxPublishDepth = 10;

        // The table keeps the bound delegate alive only as long as its owner is reachable.
        private ConditionalWeakTable<object, Action<T>> _actions = new ConditionalWeakTable<object, Action<T>>();
        private readonly List<WeakReference<object>> _owners = new List<WeakReference<object>>();

        private int _publishDepth;
        private bool _isPublishing;

        /// <inheritdoc />
        public void Publish(T message)
        {
            if (_publishDepth >= MaxPublishDepth)
            {
                LogDepthExceeded(nameof(Publish));
                return;
            }

            if (_publishDepth == 0) _owners.RemoveAll(owner => !owner.TryGetTarget(out _));
            bool wasPublishing = _isPublishing;
            _publishDepth++;
            _isPublishing = true;
            try
            {
                foreach (var owner in _owners)
                {
                    if (owner.TryGetTarget(out var target) && _actions.TryGetValue(target, out var action))
                        action(message);
                }
            }
            finally
            {
                _isPublishing = wasPublishing;
                _publishDepth--;
            }
        }

        /// <inheritdoc />
        public void PublishSafe(T message)
        {
            if (_publishDepth >= MaxPublishDepth)
            {
                LogDepthExceeded(nameof(PublishSafe));
                return;
            }

            if (_publishDepth == 0) _owners.RemoveAll(owner => !owner.TryGetTarget(out _));
            if (_owners.Count == 0) return;

            var snapshot = new List<Action<T>>(_owners.Count);
            foreach (var owner in _owners)
            {
                if (owner.TryGetTarget(out var target) && _actions.TryGetValue(target, out var action))
                    snapshot.Add(action);
            }

            _publishDepth++;
            try
            {
                foreach (var action in snapshot) action(message);
            }
            finally
            {
                _publishDepth--;
            }
        }

        /// <inheritdoc />
        public void Subscribe(Action<T> action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action), $"Cannot subscribe a null action to {typeof(T).Name}.");
            }

            var subscriber = action.Target;

            if (subscriber == null)
            {
                throw new ArgumentException(
                    $"Subscribing a static function to {typeof(T).Name} is not supported. " +
                    "Subscribe an instance method so the broker can track its owner.");
            }

            if (_isPublishing)
            {
                throw new InvalidOperationException(
                    $"Cannot subscribe to {typeof(T).Name} while it is being published. " +
                    $"Use {nameof(PublishSafe)} instead of {nameof(Publish)} when subscribers change during publishing.");
            }

            if (!_actions.Remove(subscriber)) _owners.Add(new WeakReference<object>(subscriber));
            _actions.Add(subscriber, action);
        }

        /// <inheritdoc />
        public void Unsubscribe(object? subscriber = null)
        {
            if (_isPublishing)
            {
                throw new InvalidOperationException(
                    $"Cannot unsubscribe from {typeof(T).Name} while it is being published. " +
                    $"Use {nameof(PublishSafe)} instead of {nameof(Publish)} when subscribers change during publishing.");
            }

            if (subscriber == null)
            {
                _owners.Clear();
                _actions = new ConditionalWeakTable<object, Action<T>>();
            }
            else if (_actions.Remove(subscriber))
            {
                _owners.RemoveAll(owner => !owner.TryGetTarget(out var target) || ReferenceEquals(target, subscriber));
            }
        }

        private static void LogDepthExceeded(string method)
        {
            Debug.LogError(
                $"[MessageBroker] {method} depth exceeded ({MaxPublishDepth}): {typeof(T).Name} " +
                "- circular message chain detected. Breaking recursion.");
        }
    }
}
