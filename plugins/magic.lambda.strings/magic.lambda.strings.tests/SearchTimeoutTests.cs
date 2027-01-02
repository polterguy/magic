/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using magic.node;
using magic.signals.contracts;

namespace magic.lambda.strings.tests
{
    public class SearchTimeoutTests
    {
        // Worst case for a search, being a text and a value that are equal except for one character in the middle.
        static readonly string _text = new('a', 8000000);
        static readonly string _what = new string('a', 2000000) + "b" + new string('a', 2000000);

        [Theory]
        [InlineData("strings.contains")]
        [InlineData("strings.replace")]
        [InlineData("strings.split")]
        public async Task LongSearch_Timeout(string slot)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await Execute(slot, _text, TimeSpan.FromMilliseconds(50), _what));
        }

        [Theory]
        [InlineData("strings.trim")]
        [InlineData("strings.trim-start")]
        [InlineData("strings.trim-end")]
        public async Task LongTrim(string slot)
        {
            // Would take hours if every character was compared to every character to trim.
            var result = await Execute(slot, _text, TimeSpan.FromMinutes(1), new string('b', 8000000) + "a");
            Assert.Equal("", result.Value);
        }

        [Fact]
        public async Task LongReplaceNotOf()
        {
            // Would take an hour if every character was compared to every character to keep.
            var result = await Execute("strings.replace-not-of", _text, TimeSpan.FromMinutes(1), new string('b', 8000000), "");
            Assert.Equal("", result.Value);
        }

        [Fact]
        public async Task LongContains()
        {
            var what = new string('x', 300);
            Assert.True((bool)(await Execute("strings.contains", new string('a', 5000) + what, null, what)).Value);
            Assert.True((bool)(await Execute("strings.contains", what, null, what)).Value);
            Assert.False((bool)(await Execute("strings.contains", new string('x', 299), null, what)).Value);
            Assert.False((bool)(await Execute("strings.contains", new string('a', 5000), null, what)).Value);
        }

        [Fact]
        public async Task LongReplace()
        {
            // Having occurrences at every position around where one window ends, and the next one starts.
            var what = new string('x', 300);
            for (var idx = 1000; idx < 1050; idx++)
            {
                var before = new string('a', idx);
                var result = await Execute("strings.replace", before + what + "b" + what + "c", null, what, "-");
                Assert.Equal(before + "-b-c", result.Value);
            }
        }

        [Fact]
        public async Task LongSplit()
        {
            var what = new string('x', 300);
            var result = await Execute("strings.split", $"a{what}b,c{what}{what}d", null, what, ",");
            Assert.Equal("a|b|c|d", string.Join("|", result.Children.Select(x => x.Value)));
        }

        [Fact]
        public async Task ManySeparators_Timeout()
        {
            var separators = Enumerable.Range(0, 100000).Select(x => "b" + x).ToArray();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await Execute("strings.split", _text, TimeSpan.FromMilliseconds(50), separators));
        }

        [Fact]
        public async Task ManySeparators_SameResultAsDotNet()
        {
            var random = new Random(42);
            for (var idx = 0; idx < 2000; idx++)
            {
                var text = RandomString(random, 60);
                var separators = Enumerable.Range(0, random.Next(17, 30)).Select(_ => RandomString(random, 4)).ToArray();
                var result = await Execute("strings.split", text, null, separators);
                Assert.Equal(text.Split(separators, StringSplitOptions.RemoveEmptyEntries), result.Children.Select(x => x.Value));
            }
        }

        #region [ -- Private helper methods -- ]

        static string RandomString(Random random, int max)
        {
            return string.Concat(Enumerable.Range(0, random.Next(0, max)).Select(_ => "abcdef"[random.Next(6)]));
        }

        static async Task<Node> Execute(string slot, string text, TimeSpan? timeout, params string[] arguments)
        {
            var signaler = Common.Initialize().GetService(typeof(ISignaler)) as ISignaler;
            var node = new Node(slot, text, arguments.Select(x => new Node(".", x)));
            var lambda = new Node("", null, new[] { node });
            var context = new magic.signals.contracts.ExecutionContext("search-timeout-test", new CancellationTokenSource());
            if (timeout.HasValue)
                context.TrySetTimeout(timeout.Value);
            await signaler.ScopeAsync("execution.context", context, async () =>
            {
                await signaler.SignalAsync("eval", lambda);
            });
            return node;
        }

        #endregion
    }
}
