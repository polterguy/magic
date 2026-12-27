/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Text;
using System.Collections.Generic;

namespace magic.node.extensions.hyperlambda
{
    /// <summary>
    /// Class that allows you to create Hyperlambda from a Lambda/Node-list.
    /// </summary>
    public static class HyperlambdaGenerator
    {
        static readonly string[] _lineSeparators = ["\r\n", "\n", "\r"];

        /// <summary>
        /// Returns Hyperlambda for the specified collection of nodes.
        /// </summary>
        /// <param name="nodes">Nodes to create Hyperlambda from</param>
        /// <param name="comments">Whether or not not keep comments or not</param>
        /// <returns>Hyperlambda representing the specified list of nodes</returns>
        public static string GetHyperlambda(IEnumerable<Node> nodes, bool comments = false)
        {
            return GetHyperlambda(nodes, comments, 0);
        }

        #region [ -- Private helper methods -- ]

        // Upper bound on nesting depth, guarding against a stack overflow from a maliciously deep lambda.
        const int MaxDepth = 256;

        /*
         * Upper bound on how many nodes can be the value of each other. A node can be its own value, and each level
         * escapes the text of the levels below it once more, which doubles its size.
         */
        const int MaxValueDepth = 16;

        /*
         * Implementation of the above, where valueDepth is the number of nodes we're currently serializing the value of.
         */
        static string GetHyperlambda(IEnumerable<Node> nodes, bool comments, int valueDepth)
        {
            if (valueDepth > MaxValueDepth)
                throw new HyperlambdaException("Nodes are nested too deeply as the values of each other");

            var result = new StringBuilder();
            GetHyper(result, nodes, 0, comments, valueDepth);
            return result.ToString();
        }

        /*
         * Creates Hyperlambda for the specified level for the given nodes and appends
         * the Hyperlambda into the specified StringBuilder.
         */
        static void GetHyper(
            StringBuilder builder,
            IEnumerable<Node> nodes,
            int level,
            bool comments,
            int valueDepth)
        {
            if (level > MaxDepth)
                throw new HyperlambdaException("Lambda is nested too deeply");

            foreach (var idx in nodes)
            {
                /*
                 * Serializing name into builder.
                 * Notice unless this returns true we don't try to append the value into the StringBuilder,
                 * which might happen if the node actually is supposed to be semantically persisted as a
                 * comment into the StringBuilder.
                 */
                if (AppendName(builder, idx, idx.Name, comments, level))
                    AppendValue(builder, idx, valueDepth); // Serializing value into builder, if any.

                // Adding Carriage Return, and serializing children, if any.
                builder.Append("\r\n");
                GetHyper(builder, idx.Children, level + 1, comments, valueDepth);
            }
        }

        /*
         * Appends the name for the specified node into the StringBuilder and returns true
         * if the caller should append the value of the node - Otherwise it returns false.
         */
        static bool AppendName(
            StringBuilder builder,
            Node node,
            string name,
            bool comments,
            int level)
        {
            if (comments && node.Name == ".." && node.Value is string)
            {
                // Appending comment.
                AppendComment(builder, node, level);
                return false;
            }
            else
            {
                // Indenting correctly.
                PrependSpacing(builder, level);

                // Checking if we need to escape the name, or wrap it in double quotes, etc.
                if (name.Contains('\n'))
                    name = "@\"" + name.Replace("\"", "\"\"") + "\"";
                else if (name.Contains('"') ||
                    name.Contains(':') ||
                    name.StartsWith(' ') ||
                    name.EndsWith(' '))
                    name = "\"" + name.Replace("\"", "\\\"") + "\"";
                else if (node.Value == null && name == "")
                    name = @"""""";
                builder.Append(name);
                return true;
            }
        }

        /*
         * Appends a comment into the specified StringBuilder, where the comment is the value
         * of the specified Node.
         */
        static void AppendComment(StringBuilder builder, Node node, int level)
        {
            // Adding spacing for comment.
            builder.Append("\r\n");

            // Indenting correctly.
            PrependSpacing(builder, level);

            // Retrieving comment value.
            var value = node.Get<string>();

            // Checking comment type.
            var splits = value.Split(_lineSeparators, System.StringSplitOptions.None);
            if (splits.Length == 1)
            {
                // Single line comment.
                builder.Append("// ").Append(value.Trim());
            }
            else
            {
                // Multi line comment.
                builder.Append("/*\r\n");
                foreach (var idxComment in splits)
                {
                    // Indenting correctly.
                    PrependSpacing(builder, level);
                    if (idxComment == " ")
                        builder
                            .Append(" * ")
                            .Append("\r\n");
                    else
                        builder
                            .Append(" * ")
                            .Append(idxComment)
                            .Append("\r\n");
                }

                // Closing comment.
                PrependSpacing(builder, level);
                builder.Append(" */");
            }
        }

        /*
         * Adds the correct number of SP characters into the specified StringBuilder for
         * the specified level.
         */
        static void PrependSpacing(StringBuilder builder, int level)
        {
            int idxLevel = level;
            while (idxLevel-- > 0)
                builder.Append("   ");
        }

        /*
         * Appends the value for the specified node into the specified StringBuilder.
         */
        static void AppendValue(StringBuilder builder, Node node, int valueDepth)
        {
            if (node.Value != null)
            {
                // Converting type to string.
                var value = node.Value is Node nested ?
                    ("node", GetHyperlambda(nested.Children, false, valueDepth + 1)) :
                    Converter.ToString(node.Value);
                builder.Append(':');

                // Checking if we need to provide an explicit type declaration.
                if (!string.IsNullOrEmpty(value.Item1) && value.Item1 != "string")
                    builder
                        .Append(value.Item1)
                        .Append(':'); // Persisting type declaration into StringBuilder
                if (value.Item1 == "node" && value.Item2 == "")
                    builder.Append(@"""""");
                else
                    builder.Append(CreateStringLiteral(value.Item2));
            }
        }

        /*
         * Creates a string literal from the specified content and returns to caller.
         */
        static string CreateStringLiteral(string content)
        {
            var builder = new StringBuilder(content.Length + 10);
            if (content.Contains("\r\n"))
            {
                builder.Append("@\"");
                foreach (var idx in content)
                {
                    switch (idx)
                    {
                        case '"':
                            builder.Append("\"\"");
                            break;

                        default:
                            builder.Append(idx);
                            break;
                    }
                }
                builder.Append('"');
            }
            else
            {
                var hasControlChar = content.StartsWith(' ') || content.EndsWith(' ');
                foreach (var idx in content)
                {
                    switch (idx)
                    {
                        case '\n':
                            hasControlChar = true;
                            builder.Append("\\n");
                            break;

                        case '\r':
                            hasControlChar = true;
                            builder.Append("\\r");
                            break;

                        case '\t':
                            hasControlChar = true;
                            builder.Append("\\t");
                            break;

                        case '\\':
                            hasControlChar = true;
                            builder.Append("\\\\");
                            break;

                        case ':':
                            hasControlChar = true;
                            builder.Append(':');
                            break;

                        case '"':
                            hasControlChar = true;
                            builder.Append("\\\"");
                            break;

                        case '\'':
                            hasControlChar = true;
                            builder.Append('\'');
                            break;

                        default:
                            builder.Append(idx);
                            break;
                    }
                }
                if (hasControlChar)
                {
                    builder.Insert(0, "\"");
                    builder.Append('"');
                }
            }
            return builder.ToString();
        }

        #endregion
    }
}
