/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */
using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.lambda.validators.validators
{
    /// <summary>
    /// [validators.default] slot, for verifying that some input was given, and if not,
    /// create a node containing some default value.
    /// </summary>
    [Slot(
        Name = "validators.default",
        Description = "Adds default child nodes to the nodes selected by the input expression",
        ValueKind = "lambda-object",
        ValueDescription = "Expression selecting the node or nodes to apply defaults to",
        ValueRequired = true,
        ValueMode = SlotValueMode.Expression,
        ReturnsMode = SlotReturnsMode.None,
        SignatureType = typeof(global::magic.lambda.validators.signatures.DefaultValidatorSignature))]
    public class ValidateDefault : ISlot
    {
        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler used to raise the signal.</param>
        /// <param name="input">Arguments to signal.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            /*
             * The destinations are snapshotted before anything is added to them. The expression may be a
             * '**' walk, which yields descendants lazily, and adding a child to each would otherwise feed
             * that child straight back into the walk - growing the tree until the stack overflows and the
             * whole process terminates.
             */
            foreach (var idxDest in input.Evaluate().ToList())
            {
                foreach (var idxSrc in input.Children)
                {
                    var cur = idxDest.Children.FirstOrDefault(x => x.Name == idxSrc.Name);
                    if (cur == null)
                        idxDest.Add(idxSrc.Clone());
                    else if (cur.Value == null)
                        cur.Value = idxSrc.Value;
                }
            }

            // House cleaning.
            input.Clear();
        }
    }
}
