/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Microsoft.Extensions.DependencyInjection;
using magic.signals.contracts;
using magic.node.extensions;
using magic.node.extensions.hyperlambda;

namespace magic.lambda.strings.tests
{
    public class RegexTimeoutTests
    {
        [Fact]
        public async Task Matches_Timeout_01()
        {
            var exception = await Assert.ThrowsAsync<HyperlambdaException>(async () =>
                await EvaluateWithDeadline(@"
.pat:(a+)+$
.foo:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaab
strings.matches:x:-
   get-value:x:@.pat
", TimeSpan.FromMilliseconds(50)));

            Assert.Contains("timed out", exception.Message);
        }

        [Fact]
        public async Task Matches_Timeout_ManySlowMatches()
        {
            // No single match is anywhere near the deadline, but all of them together would take minutes.
            var line = new string('a', 24) + "b\n";
            var text = string.Concat(System.Linq.Enumerable.Repeat(line, 10000));
            var lambda = new magic.node.Node("", null, new[]
            {
                new magic.node.Node("strings.matches", text, new[] { new magic.node.Node(".", "(?m)^((a|aa)+$|a+b)") })
            });
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await EvaluateWithDeadline(lambda, TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public async Task Replace_Timeout_01()
        {
            var exception = await Assert.ThrowsAsync<HyperlambdaException>(async () =>
                await EvaluateWithDeadline(@"
.pat:(a+)+$
.foo:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaab
strings.regex-replace:x:-
   get-value:x:@.pat
   .:x
", TimeSpan.FromMilliseconds(50)));

            Assert.Contains("timed out", exception.Message);
        }

        [Fact]
        public async Task Matches_WithinDeadline_01()
        {
            var lambda = await EvaluateWithDeadline(@"
.pat:han[0-9]*sen
.foo:thomas han0123sen
strings.matches:x:-
   get-value:x:@.pat
", TimeSpan.FromSeconds(5));

            var result = lambda.Children.Skip(2).First();
            Assert.Single(result.Children);
            Assert.Equal("han0123sen", result.Children.First().Value);
        }

        [Fact]
        public async Task Replace_WithinDeadline_01()
        {
            var lambda = await EvaluateWithDeadline(@"
.pat:han[0-9]*sen
.foo:thomas han0123sen
strings.regex-replace:x:-
   get-value:x:@.pat
   .:cool hansen
", TimeSpan.FromSeconds(5));

            Assert.Equal("thomas cool hansen", lambda.Children.Skip(2).First().Value);
        }

        #region [ -- Private helper methods -- ]

        static Task<magic.node.Node> EvaluateWithDeadline(string hl, TimeSpan deadline)
        {
            return EvaluateWithDeadline(HyperlambdaParser.Parse(hl), deadline);
        }

        static async Task<magic.node.Node> EvaluateWithDeadline(magic.node.Node lambda, TimeSpan deadline)
        {
            var services = Common.Initialize();
            var signaler = services.GetService(typeof(ISignaler)) as ISignaler;
            var context = new magic.signals.contracts.ExecutionContext("regex-timeout-test", new CancellationTokenSource());
            context.TrySetTimeout(deadline);

            await signaler.ScopeAsync("execution.context", context, async () =>
            {
                await signaler.SignalAsync("eval", lambda);
            });
            return lambda;
        }

        #endregion
    }
}
