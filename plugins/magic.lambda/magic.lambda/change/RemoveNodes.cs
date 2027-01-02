/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.lambda.change
{
    /// <summary>
    /// [remove-nodes] slot allowing you to remove nodes from your lambda graph object.
    /// </summary>
    [Slot(
        Name = "remove-nodes",
        Description = "Removes nodes from the lambda graph",
        ValueKind = "node-list,single-object",
        ValueDescription = "Expression selecting the node or nodes to remove",
        ValueRequired = true,
        ValueMode = SlotValueMode.Expression,
        ReturnsMode = SlotReturnsMode.None,
        SignatureType = typeof(global::magic.signals.contracts.NoChildrenSignature))]
    public class RemoveNodes : ISlot
    {
        /// <summary>
        /// Implementation of signal
        /// </summary>
        /// <param name="signaler">Signaler used to signal</param>
        /// <param name="input">Parameters passed from signaler</param>
        public void Signal(ISignaler signaler, Node input)
        {
            // Grouping by parent, such that each list of children is only walked once. ToList, since we change what we evaluate.
            foreach (var idx in input.Evaluate().GroupBy(x => x.Parent).ToList())
            {
                idx.Key.RemoveRange(idx);
            }
        }
    }
}
