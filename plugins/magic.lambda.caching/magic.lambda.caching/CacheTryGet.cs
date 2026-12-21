/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Threading.Tasks;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.caching.contracts;

namespace magic.lambda.caching
{
    /// <summary>
    /// [cache.try-get] slot for checking if an item exists in the cache, and if so,
    /// returning it as is - If item doesn't exists, the slot will invoke your [.lambda]
    /// callback, to create item, store item into cache, and return the item to the caller.
    /// </summary>
    [Slot(
        Name = "cache.try-get",
        Whitelistable = false,
        Description = "Returns a cached value by key if it exists, or creates a new cached item and returning it",
        ValueKind = "cache-key",
        ValueDescription = "Cache key to retrieve",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "cache-value,text",
        ReturnsDescription = "Resolves to the cached value, or the newly created value when the key is missing",
        SignatureType = typeof(global::magic.lambda.caching.signatures.CacheTryGetSignature))]
    public class CacheTryGet : ISlotAsync
    {
        readonly IMagicCache _cache;

        /// <summary>
        /// Creates an instance of your type.
        /// </summary>
        /// <param name="cache">Actual implementation.</param>
        public CacheTryGet(IMagicCache cache)
        {
            _cache = cache;
        }

        /// <summary>
        /// Slot implementation.
        /// </summary>
        /// <param name="signaler">Signaler that raised the signal.</param>
        /// <param name="input">Arguments to slot.</param>
        public async Task SignalAsync(ISignaler signaler, Node input)
        {
            var args = GetArgs(input);

            input.Value = await _cache.GetOrCreateAsync(args.Key, async () =>
            {
                var result = new Node();
                await signaler.ScopeAsync("slots.result", result, async () =>
                {
                    await signaler.SignalAsync("eval", args.Lambda.Clone(), skipWhitelist: true);
                });
                return (result.GetEx<string>(), args.UtcExpires);
            });
            input.Clear();
        }

        #region [ -- Private helper methods -- ]

        /*
         * Returns arguments specified to invocation.
         */
        static (string Key, Node Lambda, DateTime UtcExpires) GetArgs(Node input)
        {
            var key = input.GetEx<string>() ?? throw new HyperlambdaException("[cache.try-get] must be given a key");

            var expiration = input
                .Children
                .FirstOrDefault(x => x.Name == "expiration")?.GetEx<long>() ?? 5;

            var lambda = input
                .Children
                .FirstOrDefault(x => x.Name == ".lambda") ?? 
                throw new HyperlambdaException("[cache.try-get] must have a [.lambda]");

            return (key, lambda, DateTime.UtcNow.AddSeconds(expiration));
        }

        #endregion
    }
}
