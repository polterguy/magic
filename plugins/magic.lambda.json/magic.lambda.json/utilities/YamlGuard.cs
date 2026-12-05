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
    /// Rejects YAML documents containing aliases.
    /// </summary>
    public static class YamlGuard
    {
        /// <summary>
        /// Throws if the specified YAML contains an alias.
        /// </summary>
        /// <param name="yaml">YAML to check.</param>
        public static void Ensure(string yaml)
        {
            /*
             * An alias repeats the node its anchor names, so a few hundred bytes of aliases
             * referring to aliases expand into gigabytes (the "billion laughs" attack). Data
             * YAML has no need for them, hence they are refused rather than counted. Checked
             * in a pass of its own, since the deserializer wraps whatever its parser throws.
             */
            var parser = new Parser(new StringReader(yaml));
            while (parser.MoveNext())
            {
                if (parser.Current is AnchorAlias)
                    throw new HyperlambdaException("YAML aliases are not supported");
            }
        }
    }
}
