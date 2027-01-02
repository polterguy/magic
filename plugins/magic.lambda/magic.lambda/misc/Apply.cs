/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Collections.Generic;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.lambda.misc
{
    /// <summary>
    /// [apply] slot allowing you to use a lambda as a template for braiding together
    /// with variables of your own choosing.
    /// </summary>
    [Slot(
        Name = "apply",
        Description = "Stamps a template lambda with values from child argument nodes, producing one fully-substituted output per [.dp]",
        ValueKind = "template,lambda-tree",
        ValueDescription = "Expression selecting the template node or nodes to transform",
        ValueRequired = true,
        ValueMode = SlotValueMode.Expression,
        ReturnsMode = SlotReturnsMode.Lambda,
        ReturnsKind = "applied-template,lambda-object,lambda-tree",
        ReturnsDescription = "Resolves to the transformed template nodes after applying the supplied arguments",
        SignatureType = typeof(global::magic.lambda.signatures.ApplySignature))]
    public class Apply : ISlot
    {
        /// <summary>
        /// Implementation of signal
        /// </summary>
        /// <param name="signaler">Signaler used to signal</param>
        /// <param name="input">Parameters passed from signaler</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var args = input.Children.ToList();
            input.Clear();
            foreach (var idxDest in input.Evaluate())
            {
                var destination = idxDest.Clone();
                Transform(signaler, args, destination.Children);

                // Returning transformed template to caller.
                input.MoveChildrenFrom(destination);
            }
            input.Value = null;
        }

        #region [ -- Private helper methods -- ]

        /*
         * Maximum template nesting Transform will descend into. A substituted argument can itself contain
         * the same {placeholder}, which Transform then expands again - without a bound this recurses until
         * the stack overflows, which cannot be caught and terminates the whole process. The limit is far
         * above any realistic template, so it only ever stops a self-referential one.
         */
        const int MaxDepth = 1024;

        /*
         * Actual implementation that applies lambda object to destination.
         */
        static void Transform(ISignaler signaler, IEnumerable<Node> args, IEnumerable<Node> templateNodes, int depth = 0)
        {
            if (depth > MaxDepth)
                throw new HyperlambdaException($"[apply] template is nested too deeply, maximum is {MaxDepth}");
            foreach (var idx in templateNodes)
            {
                signaler.ThrowIfCancelled(); // There might be many arguments to search through for every node.

                if (idx.Value is string strValue &&
                    strValue.StartsWith('{') &&
                    strValue.EndsWith('}'))
                {
                    // Template variable, finding relevant node from args and applying
                    var templateName = strValue.Substring(1, strValue.Length - 2);
                    var argNode = args.FirstOrDefault(x => x.Name == templateName);
                    if (argNode == null)
                        throw new HyperlambdaException($"[template] file expected argument named [{templateName}] which was not given");

                    idx.Value = argNode.Value;
                    idx.AddRange(argNode.Children.Select(x => x.Clone()));
                }
                if (idx.Name.StartsWith('{') &&
                    idx.Name.EndsWith('}'))
                {
                    var templateName = idx.Name.Substring(1, idx.Name.Length - 2);
                    var argNode = args.FirstOrDefault(x => x.Name == templateName);
                    if (argNode == null)
                        throw new HyperlambdaException($"[template] file expected argument named [{templateName}] which was not given");

                    idx.Name = argNode.Get<string>();
                    idx.AddRange(argNode.Children.Select(x => x.Clone()));
                }

                // Recursively invoking self
                Transform(signaler, args, idx.Children, depth + 1);
            }
        }

        #endregion
    }
}
