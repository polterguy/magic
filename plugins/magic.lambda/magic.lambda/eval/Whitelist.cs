/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.lambda.eval
{
    /// <summary>
    /// [whitelist] slot, allowing you to create sub-vocabulary of legal slots.
    /// </summary>
    [Slot(
        Name = "whitelist",
        Description = "Evaluates a lambda with a restricted whitelist of allowed slots",
        ReturnsMode = SlotReturnsMode.Both,
        ReturnsKind = "lambda-result",
        ReturnsDescription = "Resolves to the evaluated lambda's value result and any returned child nodes",
        ProvidesScope = "whitelist",
        ClonesLambda = true,
        SignatureType = typeof(global::magic.lambda.signatures.WhitelistSignature))]
    public class Whitelist : ISlotAsync
    {
        readonly ISignalsProvider _signals;

        /// <summary>
        /// Constructs a new instance of your type.
        /// </summary>
        /// <param name="signals">Provider telling which slots declare that they can never be whitelisted.</param>
        public Whitelist(ISignalsProvider signals)
        {
            _signals = signals;
        }

        /// <summary>
        /// Async implementation of signal
        /// </summary>
        /// <param name="signaler">Signaler used to signal</param>
        /// <param name="input">Parameters passed from signaler</param>
        public async Task SignalAsync(ISignaler signaler, Node input)
        {
            /*
             * A nested declaration would REPLACE the vocabulary in scope rather than narrow it,
             * since Peek returns the innermost stack object - which would allow sandboxed code to
             * simply declare itself a wider vocabulary. Hence there can only ever be one.
             *
             * Notice, a dynamic slot's body runs with the whitelist masked by [signal], so a slot
             * authored OUTSIDE the sandbox can still declare its own.
             */
            if (signaler.Peek<List<Node>>("whitelist") != null)
                throw new HyperlambdaException("You cannot declare a [whitelist] inside another [whitelist]");

            /*
             * A slot declaring it can never be whitelisted is refused here, when the vocabulary is
             * created, which is the only place a vocabulary is ever created.
             */
            var whitelist = GetWhitelist(input);
            var forbidden = whitelist.Vocabulary.FirstOrDefault(x => !_signals.IsWhitelistable(x.Name));
            if (forbidden != null)
                throw new HyperlambdaException($"[{forbidden.Name}] can never be used inside a [whitelist]");

            /*
             * A slot declaring that its argument is its security boundary is refused when it is named without
             * a pin, since an entry without a value grants the slot for every argument, and so is a value of
             * nothing but wildcards.
             */
            var unpinned = whitelist.Vocabulary.FirstOrDefault(x => _signals.RequiresPin(x.Name) && !IsPinned(x));
            if (unpinned != null)
                throw new HyperlambdaException($"[{unpinned.Name}] must be pinned to a value inside a [whitelist]");

            // Making sure one single expression cannot run past the time limit. Lasts until this method returns.
            Expression.StopWhen(signaler.GetCancellationToken());

            var result = new Node();
            await signaler.ScopeAsync("slots.result", result, async () =>
            {
                await signaler.ScopeAsync("whitelist", whitelist.Vocabulary, async () =>
                {
                    await signaler.SignalAsync("eval", whitelist.Lambda.Clone(), skipWhitelist: true);
                });
                Neutralize(result);
                input.Clear();
                input.Value = result.Value;
                input.MoveChildrenFrom(result);
            });
        }

        #region [ -- Private helper methods -- ]

        /*
         * Turns every expression sandboxed code returns into its text, including those inside of nodes that are values.
         *
         * The code outside of the sandbox evaluates what it is given, from wherever it puts it, so an expression that
         * is returned as such would read nodes the sandboxed code itself was never able to reach.
         */
        static void Neutralize(Node result)
        {
            // Iterative, and visiting nodes once, since a node can be its own value.
            var visited = new HashSet<Node>();
            var pending = new Stack<Node>();
            pending.Push(result);
            while (pending.TryPop(out var idx))
            {
                if (!visited.Add(idx))
                    continue;
                if (idx.Value is Expression ex)
                    idx.Value = ex.Value;
                else if (idx.Value is Node node)
                    pending.Push(node);
                foreach (var idxChild in idx.Children)
                {
                    pending.Push(idxChild);
                }
            }
        }

        /*
         * Returns true if the vocabulary entry carries a value that is more than wildcards.
         */
        static bool IsPinned(Node entry)
        {
            var pin = entry.Get<string>()?.Trim('*', ' ', '\t', '\r', '\n');
            return !string.IsNullOrEmpty(pin);
        }

        /*
         * Helper method to retrieve [whitelist] arguments.
         */
        static (List<Node> Vocabulary, Node Lambda) GetWhitelist(Node input)
        {
            var vocabulary = input
                .Children
                .FirstOrDefault(x => x.Name == "vocabulary")?
                .Children
                .ToList() ??
                    throw new HyperlambdaException("No [vocabulary] provided to [whitelist]");

            var lambda = input.Children.FirstOrDefault(x => x.Name == ".lambda") ??
                throw new HyperlambdaException("No [.lambda] provided to [whitelist]");

            return (vocabulary, lambda);
        }

        #endregion
    }
}
