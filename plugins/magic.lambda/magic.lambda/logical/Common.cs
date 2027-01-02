/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using System.Threading.Tasks;

namespace magic.lambda.logical
{
    /*
     * Common helper class for conditional slots, being [and] and [or].
     */
    internal static class Common
    {
        /*
         * Signals each children node of specified input node, until condition
         * is somehow returned from invocation. If condition is reached,
         * the method returns true - Otherwise it'll return false.
         */
        static internal async Task<bool> Signal(ISignaler signaler, Node input, bool condition)
        {
            foreach (var idx in input.Children)
            {
                signaler.ThrowIfCancelled();
                if (idx.Name != string.Empty && idx.Name.FirstOrDefault() != '.')
                {
                    await signaler.SignalAsync(idx.Name, idx);
                }
                if (idx.GetEx<bool>() == condition)
                    return true;
            }
            return false;
        }
    }
}
