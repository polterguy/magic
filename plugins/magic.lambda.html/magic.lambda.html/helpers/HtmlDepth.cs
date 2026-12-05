/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Collections.Generic;
using HtmlAgilityPack;
using magic.node.extensions;

namespace magic.lambda.html.slots.helpers
{
    /// <summary>
    /// Rejects HTML documents nested deeper than the recursive parsers can handle.
    /// </summary>
    public static class HtmlDepth
    {
        /*
         * Upper bound on element nesting, guarding against a stack overflow from a maliciously
         * deep document. A stack overflow cannot be caught, and kills the whole process.
         */
        const int MaxDepth = 256;

        /// <summary>
        /// Throws if the specified HTML node is nested deeper than MaxDepth.
        /// </summary>
        /// <param name="root">Root node of the document to check.</param>
        public static void Ensure(HtmlNode root)
        {
            // Iterative on purpose, since the check itself must not recurse.
            var stack = new Stack<(HtmlNode Node, int Depth)>();
            stack.Push((root, 0));
            while (stack.Count > 0)
            {
                var (node, depth) = stack.Pop();
                if (depth > MaxDepth)
                    throw new HyperlambdaException("HTML document is nested too deeply");
                foreach (var idxChild in node.ChildNodes)
                {
                    stack.Push((idxChild, depth + 1));
                }
            }
        }
    }
}
