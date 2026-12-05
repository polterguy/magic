/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.IO;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using magic.node.extensions;

namespace magic.lambda.json.utilities
{
    /// <summary>
    /// YAML parser refusing aliases and documents nested deeper than the deserializer can handle.
    /// </summary>
    public sealed class SafeYamlParser : IParser
    {
        /*
         * Upper bound on mapping and sequence nesting, guarding against a stack overflow from a
         * maliciously deep document. A stack overflow cannot be caught, and kills the whole process.
         */
        const int MaxDepth = 256;

        readonly Parser _parser;
        int _depth;

        /// <summary>
        /// Creates a parser reading YAML from the specified reader.
        /// </summary>
        /// <param name="reader">Reader providing the YAML.</param>
        public SafeYamlParser(TextReader reader)
        {
            _parser = new Parser(reader);
        }

        /// <summary>
        /// The current parsing event.
        /// </summary>
        public ParsingEvent Current => _parser.Current;

        /// <summary>
        /// Moves to the next parsing event, throwing on an alias or on nesting deeper than MaxDepth.
        /// </summary>
        /// <returns>True if there was another event.</returns>
        public bool MoveNext()
        {
            if (!_parser.MoveNext())
                return false;

            switch (_parser.Current)
            {
                /*
                 * An alias repeats the node its anchor names, so a few hundred bytes of aliases
                 * referring to aliases expand into gigabytes (the "billion laughs" attack). Data
                 * YAML has no need for them, hence they are refused rather than counted.
                 */
                case AnchorAlias:
                    throw new HyperlambdaException("YAML aliases are not supported");

                case MappingStart:
                case SequenceStart:
                    if (++_depth > MaxDepth)
                        throw new HyperlambdaException("YAML document is nested too deeply");
                    break;

                case MappingEnd:
                case SequenceEnd:
                    _depth--;
                    break;
            }
            return true;
        }
    }
}
