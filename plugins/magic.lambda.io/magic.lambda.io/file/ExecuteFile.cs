/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using magic.node;
using magic.node.contracts;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.io.helpers;
using magic.node.extensions.hyperlambda;

namespace magic.lambda.io.file
{
    /// <summary>
    /// [io.file.execute] slot for executing a Hyperlambda file on your server.
    /// </summary>
    [Slot(
        Name = "io.file.execute",
        PinRequired = true,
        Description = "Loads a Hyperlambda file and evaluates it as if it were inlined; child nodes become its [.arguments]",
        ValueKind = "hyperlambda-file",
        ValueDescription = "File path to execute",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.Both,
        ReturnsKind = "lambda-result",
        ReturnsDescription = "Resolves to the executed file's value result and any returned child nodes",
        SignatureType = typeof(global::magic.lambda.io.signatures.ExecuteFileSignature))]
    [Slot(
        Name = "execute-file",
        PinRequired = true,
        Description = "Loads a Hyperlambda file and evaluates it as if it were inlined; child nodes become its [.arguments]",
        ValueKind = "hyperlambda-file",
        ValueDescription = "File path to execute",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.Both,
        ReturnsKind = "lambda-result",
        ReturnsDescription = "Resolves to the executed file's value result and any returned child nodes",
        SignatureType = typeof(global::magic.lambda.io.signatures.ExecuteFileUnwrapSignature))]
    public class ExecuteFile : ISlotAsync, IWhitelistComparer
    {

        /// <inheritdoc />
        public Func<string, string, bool> Comparer => Utilities.MatchesFile;
        readonly IRootResolver _rootResolver;
        readonly IFileService _service;

        /// <summary>
        /// Constructs a new instance of your type.
        /// </summary>
        /// <param name="rootResolver">Instance used to resolve the root folder of your app.</param>
        /// <param name="service">Underlaying file service implementation.</param>
        public ExecuteFile(IRootResolver rootResolver, IFileService service)
        {
            _rootResolver = rootResolver;
            _service = service;
        }

        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler used to raise the signal.</param>
        /// <param name="input">Arguments to slot.</param>
        /// <returns>An awaitable task.</returns>
        public async Task SignalAsync(ISignaler signaler, Node input)
        {
            // Checking if invocation's name is [execute-file] at which point we forward evaluate all descendant nodes.
            if (input.Name == "execute-file")
                Expression.Unwrap(GetDescendants(input), true);

            // Making sure we're able to handle returned values and nodes from slot implementation.
            var result = new Node();
            await signaler.ScopeAsync("slots.result", result, async () =>
            {
                // Loading file and converting its content to Hyperlambda.
                var filename = input.GetEx<string>();
                var path = _rootResolver.AbsolutePath(filename);
                Utilities.EnsureNotRestricted(signaler, _rootResolver, input.Name, path);
                Utilities.EnsureExecutable(signaler, _rootResolver, input.Name, path);
                var hyperlambda = await _service.LoadAsync(path);

                // Creating and parametrising our lambda object from argument + file's Hyperlambda content.
                var lambda = GetLambda(input, hyperlambda, filename);

                /*
                 * Evaluating lambda of slot, temporarily clearing any existing [whitelist]
                 * declaration and masking any debug recorder while doing so.
                 *
                 * The file being executed is pre-authored, trusted content - a role was only
                 * ever granted permission to invoke it by a pinned path (see IWhitelistComparer
                 * above), inside /modules/ or /etc/ (see Utilities.EnsureExecutable), never handed
                 * a vocabulary of slots to run with, so its own statements
                 * must run fully trusted - the same way a dynamic slot's body already does (see
                 * [signal]/[execute] in magic.lambda.slots/Signal.cs). Without this, a sandboxed
                 * caller could be granted [execute-file] for one specific file and still have
                 * every slot THAT FILE calls internally (e.g. [data.connect]) rejected, because
                 * the ambient whitelist from the caller's own scope would otherwise still apply.
                 *
                 * Notice, this means granting [io.file.execute] for a path trusts EVERYTHING that file
                 * does, e.g. a file calling [data.connect] or [io.file.save] gives its sandboxed caller
                 * that power through the file. The caller cannot add statements to the file, but its
                 * [.arguments] flow into it, so the file's author must validate them before using them
                 * in sensitive slots.
                 *
                 * This file's statements also belong to this file, not whoever invoked us, so a
                 * recording of the caller would otherwise step into them too.
                 */
                await signaler.ScopeAsync("whitelist", null, async () =>
                {
                    await signaler.ScopeAsync(".debug.recorder", null, async () =>
                    {
                        await signaler.SignalAsync("eval", lambda, skipWhitelist: true);
                    });
                });

                // Applying result.
                ApplyResult(input, result);
            });
        }

        #region [ -- Private helper methods -- ]

        /*
         * Returns all descendant nodes for unwrap invocation.
         */
        static IEnumerable<Node> GetDescendants(Node input)
        {
            if (!input.Children.Any())
                yield break;
            foreach (var idx in input.Children)
            {
                yield return idx;
                foreach (var idxInner in GetDescendants(idx))
                {
                    yield return idxInner;
                }
            }
        }

        /*
         * Helper method containing commonalities to retrieve and parametrise lambda object.
         */
        static Node GetLambda(Node input, string hyperlambda, string filename)
        {
            // Parsing specified Hyperlambda, creating our lambda object.
            var lambda = HyperlambdaParser.Parse(hyperlambda);

            /*
             * Preparing arguments, if there are any, making sure we remove
             * any declarative [.arguments] first.
             */
            var old = lambda.Children.FirstOrDefault(x => x.Name == ".arguments");
            if (old != null)
            {
                old.UnTie();
                foreach (var idx in input.Children)
                {
                    var templ = old.Children.FirstOrDefault(x => x.Name == idx.Name);
                    if (templ == null)
                        throw new HyperlambdaException($"Argument '{idx.Name}' is not declared in the Hyperlambda file '{filename}'", true, 400);
                    var tp = templ.Get<string>();
                    if (tp != null && tp != "*")
                        idx.Value = Converter.ToObject(idx.Value, templ.Get<string>());
                }
            }
            lambda.Insert(0, new Node(".arguments", null, input.Children.ToList()));

            // Making sure we declare our [.filename] node in the lambda object.
            lambda.Insert(0, new Node(".filename", filename));

            // Returning lambda object to caller.
            return lambda;
        }

        /*
         * Commonalities to apply result after invocation of [eval].
         */
        static void ApplyResult(Node input, Node result)
        {
            // Clearing Children collection, since it might contain input parameters.
            input.Clear();

            // Making sure we return both value and any children nodes to caller.
            input.Value = result.Value;
            input.MoveChildrenFrom(result);
        }

        #endregion
    }
}
