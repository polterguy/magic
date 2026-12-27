/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.signals.services
{
    /// <summary>
    /// Default implementation service class for the ISignaler contract/interface.
    /// </summary>
    public class Signaler : ISignaler
    {
        readonly IServiceProvider _provider;
        readonly ISignalsProvider _signals;
        readonly List<(string Name, object Value)> _stack = [];

        /*
         * The values in [_stack] by name, in the same order, making Peek independent of how deep the stack is.
         * Always pushed and popped together with [_stack], and never removing a name once seen.
         */
        readonly Dictionary<string, Stack<object>> _byName = [];

        /// <summary>
        /// Creates a new instance of the default ISignaler service class.
        /// </summary>
        /// <param name="provider">Service provider to use for retrieving services.</param>
        /// <param name="signals">Implementation class to use for retrieving
        /// types from their string representations.</param>
        public Signaler(IServiceProvider provider, ISignalsProvider signals)
        {
            _provider = provider;
            _signals = signals;
        }

        #region [ -- Interface implementation -- ]

        /// <summary>
        /// Invokes the slot with the specified name,
        /// passing in the node itself as arguments to the slot.
        /// </summary>
        /// <param name="name">Name of slot to invoke.</param>
        /// <param name="input">Arguments being passed in to slot.</param>
        /// <param name="functor">Optional function that will be executed after slot has been invoked.</param>
        public void Signal(string name, Node input, Action functor = null, bool skipWhitelist = false)
        {
            // Retrieves service for slot.
            var (slot, slotAsync) = GetService(name, input, skipWhitelist);

            // Invoking slot while prioritizing synchronized implementation.
            if (slot != null)
                slot.Signal(this, input);
            else if (slotAsync != null)
                SignalBlocking(slotAsync, input);
            else
                throw new HyperlambdaException($"[{name}] type does not implement ISlot or ISlotAsync interface");

            // Invoking callback if caller provided a callback to be executed after invocation of slot is done.
            functor?.Invoke();
        }

        /// <summary>
        /// Invokes the slot with the specified name,
        /// passing in the node itself as arguments to the slot.
        /// Notice, the ISlotAsync interface must have been implemented on your type
        /// to signal it using the async Signal method.
        /// </summary>
        /// <param name="name">Name of slot to invoke.</param>
        /// <param name="input">Arguments being passed in to slot.</param>
        /// <returns>An awaitable task.</returns>
        /// <param name="functor">Optional function that will be executed after slot has been invoked.</param>
        public async Task SignalAsync(string name, Node input, Action functor = null, bool skipWhitelist = false)
        {
            // Retrieves service for slot.
            var (slot, slotAsync) = GetService(name, input, skipWhitelist);

            // Invoking slot while prioritizing async implementation.
            if (slotAsync != null)
                await slotAsync.SignalAsync(this, input);
            else if (slot != null)
                slot.Signal(this, input);
            else
                throw new HyperlambdaException($"[{name}] type does not implement ISlot or ISlotAsync interface");

            // Invoking callback if caller provided a callback to be executed after invocation of slot is done.
            functor?.Invoke();
        }

        /// <summary>
        /// Pushes the specified object unto the stack with the given key name,
        /// for then to evaluate the given functor. Useful for evaluating some piece of code
        /// making sure the evaluation has access to some stack object during its evaluation process.
        /// </summary>
        /// <param name="name">Name to push value unto the stack as.</param>
        /// <param name="value">Actual object to push unto the stack. Notice, object will be automatically disposed at
        /// the end of the scope if the object implements IDisposable.</param>
        /// <param name="functor">Callback evaluated while stack object is on the stack.</param>
        public void Scope(string name, object value, Action functor)
        {
            Push(name, value);
            try
            {
                functor();
            }
            finally
            {
                if (Pop() is IDisposable disp)
                    disp.Dispose();
            }
        }

        /// <summary>
        /// Pushes the specified object unto the stack with the given key name,
        /// for then to evaluate the given functor. Useful for evaluating some
        /// piece of code making sure the evaluation has access to some stack
        /// object during its evaluation process.
        /// </summary>
        /// <param name="name">Name to push value unto the stack as.</param>
        /// <param name="value">Actual object to push unto the stack. Notice,
        /// object will be automatically disposed at the end of the scope if
        /// the object implements IDisposable.</param>
        /// <param name="functor">Callback evaluated while stack object is on
        /// the stack.</param>
        /// <returns>An awaitable task.</returns>
        public async Task ScopeAsync(string name, object value, Func<Task> functor)
        {
            Push(name, value);
            try
            {
                await functor();
            }
            finally
            {
                if (Pop() is IDisposable disp)
                    disp.Dispose();
            }
        }

        /// <summary>
        /// Pushes all the given stack values unto the stack, in order, and invokes
        /// functor, popping them in reverse order afterwards, disposing those that
        /// implement IDisposable.
        /// </summary>
        /// <param name="scopes">Names and values of the stack objects.</param>
        /// <param name="functor">Callback evaluated while the objects are on the
        /// stack.</param>
        /// <returns>An awaitable task.</returns>
        public async Task ScopeAsync((string Name, object Value)[] scopes, Func<Task> functor)
        {
            foreach (var idx in scopes)
                Push(idx.Name, idx.Value);
            try
            {
                await functor();
            }
            finally
            {
                for (var idx = 0; idx < scopes.Length; idx++)
                {
                    if (Pop() is IDisposable disp)
                        disp.Dispose();
                }
            }
        }

        /// <summary>
        /// Retrieves the last stack object pushed unto the stack with the
        /// specified name.
        /// </summary>
        /// <typeparam name="T">Type to return stack object as. Notice, no
        /// conversion will be attempted. Make sure you use the correct type
        /// when retrieving your stack object.</typeparam>
        /// <param name="name">Name stack object was pushed as.</param>
        /// <returns>The first stack object with the specified name, or null if
        /// none are found.</returns>
        public T Peek<T>(string name) where T : class
        {
            if (_byName.TryGetValue(name, out var values) && values.Count > 0)
                return values.Peek() as T;
            return null;
        }

        #endregion

        #region [ -- private helper methods -- ]

        /*
         * Pushes a value unto the stack.
         */
        void Push(string name, object value)
        {
            _stack.Add((name, value));
            if (!_byName.TryGetValue(name, out var values))
                _byName[name] = values = new Stack<object>();
            values.Push(value);
        }

        /*
         * Pops the last value pushed unto the stack, and returns it.
         */
        object Pop()
        {
            var last = _stack[^1];
            _stack.RemoveAt(_stack.Count - 1);
            _byName[last.Name].Pop();
            return last.Value;
        }

        /*
         * Returns service for specified slot.
         */
        private (ISlot Sync, ISlotAsync Async) GetService(string name, Node input, bool skipWhitelist)
        {
            /*
             * A slot can signal other slots, which can signal others again, so code nested deeply enough would use up
             * the stack. That cannot be caught, but terminates the entire process, so we stop before it happens.
             */
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw new HyperlambdaException($"Execution is nested too deeply to invoke [{name}]");

            /*
             * A whitelist restricts the vocabulary a user's Hyperlambda may reference, and not how
             * slots are implemented - hence slots internally signaling other slots as a part of
             * their own implementation pass skipWhitelist, and are not verified here.
             */
            var whitelist = skipWhitelist ? null : Peek<List<Node>>("whitelist");

            var svc = CreateService(name);

            /*
             * Verifying caller is allowed to invoke slot, asking the slot itself how a vocabulary
             * pin should be compared to the argument it was given, and defaulting to a plain
             * comparison for the slots not caring.
             */
            if (whitelist != null)
                VerifyWhitelisted(whitelist, (object)svc.Sync ?? svc.Async, name, input);

            return svc;
        }

        /*
         * Invokes an async slot from synchronous code, blocking the calling thread until it is done.
         *
         * Notice, no hop to another thread, since ASP.NET Core has no synchronization context to deadlock on, and
         * a hop would hold a second thread for the entire duration of the call.
         */
        private void SignalBlocking(ISlotAsync slot, Node input)
        {
            slot.SignalAsync(this, input).GetAwaiter().GetResult();
        }

        /*
         * Returns the shared instance of a stateless slot, or creates a new instance of any other slot.
         */
        private (ISlot Sync, ISlotAsync Async) CreateService(string name)
        {
            // Slots holding no state are shared, all others are created for each invocation.
            var shared = _signals.GetSharedSlot(name);
            if (shared.Sync != null || shared.Async != null)
                return shared;

            var type = _signals.GetSlot(name) ?? throw new HyperlambdaException($"[{name}] slot does not exist");
            var svc = _provider.GetService(type);
            if (svc != null)
                return (svc as ISlot, svc as ISlotAsync);

            // Dynamically compiled and loaded assemblies cannot be registered in DI container.
            var ctor = type.GetConstructor([]);
            svc = ctor != null ? Activator.CreateInstance(type) : Activator.CreateInstance(type, [_provider]);
            return (svc as ISlot, svc as ISlotAsync);
        }

        private static void VerifyWhitelisted(List<Node> whitelist, object svc, string name, Node input)
        {
            var entries = whitelist.Where(x => x.Name == name).ToList();

            // An entry without a pin grants the slot whatever its argument is, so there is nothing to compare.
            if (entries.Exists(x => x.Value == null))
                return;

            /*
             * Resolving the argument ONCE, and comparing that single value to the pins.
             *
             * Notice, the resolved value replaces an expression, such that the slot acts on exactly the value
             * that was verified. Otherwise the slot resolves the expression a second time, and anything changing
             * the tree in between, such as a slot unwrapping its own children first, could make that second
             * resolution reach a target no pin granted.
             */
            var value = input.GetEx<string>();
            var comparer = (svc as IWhitelistComparer)?.Comparer ?? Wildcard.Matches;
            if (!entries.Exists(x => comparer(x.Get<string>(), value)))
                throw new HyperlambdaException($"Slot [{name}] doesn't exist in current scope, or argument `{value}` not allowed");

            if (input.Value is Expression)
                input.Value = value;
        }

        #endregion
    }
}
