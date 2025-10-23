
using System;
using System.Collections.Generic;

namespace consumer.SharedKernel.Domain.Events
{
    public static class DomainEventDispatcher
    {
        private static readonly List<Action<object>> _handlers = new();
        private static readonly HashSet<Type> _registeredTypes = new();
        public static void RegisterHandler<T>(Action<T> handler)
        {
            var type = typeof(T);
            if (_registeredTypes.Contains(type)) 
                return;

            _handlers.Add(e => {
                if (e is T typedEvent)
                    handler(typedEvent);
            });
        }

        public static void Dispatch(object domainEvent)
        {
            foreach (var handler in _handlers)
            {
                handler(domainEvent);
            }
        }
    }
}
