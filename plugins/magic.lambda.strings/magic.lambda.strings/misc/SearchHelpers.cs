/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using magic.signals.contracts;

namespace magic.lambda.strings.misc
{
    /// <summary>
    /// Shared helper for slots searching for a string inside of another string.
    ///
    /// Searching for a long string can take time proportional to the length of both strings multiplied, and so
    /// can splitting on many separators, and the .NET methods cannot be cancelled. Hence, these are searched
    /// for in small windows, checking if execution has been cancelled between each window, such that [execution.timeout] stops the search.
    /// </summary>
    internal static class SearchHelpers
    {
        // Searching for a string no longer than this is fast enough to leave it to .NET.
        const int LongSearch = 256;

        // Splitting on no more separators than this is fast enough to leave it to .NET, which tries every separator at every position.
        const int ManySeparators = 16;

        // Number of positions searched between each time we check if execution has been cancelled.
        const int WindowSize = 1024;

        /// <summary>
        /// Returns true if text contains what.
        /// </summary>
        internal static bool Contains(ISignaler signaler, string text, string what)
        {
            if (!IsLong(what))
                return text.Contains(what);
            return IndexOf(signaler.GetExecutionContext(), text, what, 0) != -1;
        }

        /// <summary>
        /// Replaces every occurrence of what with the specified replacement.
        /// </summary>
        internal static string Replace(ISignaler signaler, string text, string what, string with)
        {
            if (!IsLong(what))
                return text.Replace(what, with);

            var context = signaler.GetExecutionContext();
            var result = new StringBuilder();
            var position = 0;
            int idx;
            while ((idx = IndexOf(context, text, what, position)) != -1)
            {
                result.Append(text, position, idx - position).Append(with);
                position = idx + what.Length;
            }
            return result.Append(text, position, text.Length - position).ToString();
        }

        /// <summary>
        /// Splits text on every occurrence of any of the separators, and removes empty entries.
        /// </summary>
        internal static IEnumerable<string> Split(ISignaler signaler, string text, string[] separators)
        {
            if (separators.Length <= ManySeparators && !separators.Any(IsLong))
                return text.Split(separators, StringSplitOptions.RemoveEmptyEntries);

            var context = signaler.GetExecutionContext();
            var usable = separators.Where(x => !string.IsNullOrEmpty(x)).ToArray();
            var next = usable.Select(x => IndexOf(context, text, x, 0)).ToArray();
            var result = new List<string>();
            var position = 0;
            while (true)
            {
                var first = FirstSeparator(context, text, usable, next, position);
                var end = first == -1 ? text.Length : next[first];
                if (end > position)
                    result.Add(text[position..end]);
                if (first == -1)
                    return result;
                position = end + usable[first].Length;
            }
        }

        #region [ -- Private helper methods -- ]

        static bool IsLong(string what)
        {
            return what?.Length > LongSearch;
        }

        /*
         * Returns the index of the separator found first at or after the specified position, or -1 if there are none.
         * The one declared first wins if two starts at the same position. The next array holds the next occurrence
         * of each separator, and is only updated for those having been passed.
         */
        static int FirstSeparator(ExecutionContext context, string text, string[] separators, int[] next, int position)
        {
            var first = -1;
            for (var idx = 0; idx < separators.Length; idx++)
            {
                if (next[idx] != -1 && next[idx] < position)
                    next[idx] = IndexOf(context, text, separators[idx], position);
                if (next[idx] != -1 && (first == -1 || next[idx] < next[first]))
                    first = idx;
            }
            return first;
        }

        /*
         * Returns the position of the first occurrence of what, starting at the specified position, or -1 if there
         * are none. Every window overlaps the next with the length of what, such that no occurrence is missed.
         */
        static int IndexOf(ExecutionContext context, string text, string what, int start)
        {
            while (true)
            {
                context?.ThrowIfCancellationRequested();
                var length = Math.Min(WindowSize - 1 + what.Length, text.Length - start);
                var idx = text.AsSpan(start, length).IndexOf(what.AsSpan(), StringComparison.Ordinal);
                if (idx != -1)
                    return start + idx;
                if (start + length == text.Length)
                    return -1;
                start += WindowSize;
            }
        }

        #endregion
    }
}
