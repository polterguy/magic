/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using System.Threading.Tasks;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.lambda.strings.replace
{
    /// <summary>
    /// [strings.trim]/[strings.trim-start]/[strings.trim-end] slot for trimming a specified string,
    /// optionally passing in a string that defines which characters to trim away.
    /// </summary>
    [Slot(
        Name = "strings.trim",
        Description = "Trims characters from both ends of the specified string",
        ValueKind = "text",
        ValueDescription = "Text to trim",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "text",
        ReturnsDescription = "Resolves to the trimmed string",
        SignatureType = typeof(global::magic.lambda.strings.signatures.TrimSignature))]
    [Slot(
        Name = "strings.trim-start",
        Description = "Trims characters from the start of the specified string",
        ValueKind = "text",
        ValueDescription = "Text to trim",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "text",
        ReturnsDescription = "Resolves to the string with leading characters removed",
        SignatureType = typeof(global::magic.lambda.strings.signatures.TrimSignature))]
    [Slot(
        Name = "strings.trim-end",
        Description = "Trims characters from the end of the specified string",
        ValueKind = "text",
        ValueDescription = "Text to trim",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "text",
        ReturnsDescription = "Resolves to the string with trailing characters removed",
        SignatureType = typeof(global::magic.lambda.strings.signatures.TrimSignature))]
    public class Trim : ISlotAsync
    {
        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler used to raise signal.</param>
        /// <param name="input">Arguments to your slot.</param>
        /// <returns>Awaitable task</returns>
        public async Task SignalAsync(ISignaler signaler, Node input)
        {
            SanityCheck(input);
            await signaler.SignalAsync("eval", input, skipWhitelist: true);
            TrimImplementation(input);
            input.Clear(); // House cleaning.
        }

        #region [ -- Private helper methods -- ]

        static void SanityCheck(Node input)
        {
            if (input.Children.Count() > 1)
                throw new HyperlambdaException("[strings.trim] can handle at most one argument");
        }

        static void TrimImplementation(Node input)
        {
            var original = input.GetEx<string>();
            var what = input.Children.FirstOrDefault()?.GetEx<string>();

            /*
             * Trimming whitespace if we were not given anything to trim, and otherwise with a set, such that
             * the time does not depend upon the length of what to trim.
             */
            var set = string.IsNullOrEmpty(what) ? null : what.ToHashSet();
            bool ShouldTrim(char ch) => set?.Contains(ch) ?? char.IsWhiteSpace(ch);

            var start = 0;
            var end = original.Length;
            if (input.Name != "strings.trim-end")
            {
                while (start < end && ShouldTrim(original[start]))
                    start++;
            }
            if (input.Name != "strings.trim-start")
            {
                while (end > start && ShouldTrim(original[end - 1]))
                    end--;
            }
            input.Value = original[start..end];
        }

        #endregion
    }
}
