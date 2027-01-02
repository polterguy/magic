/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Threading.Tasks;
using Xunit;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.node.extensions.hyperlambda;

namespace magic.lambda.tests
{
    /*
     * The time limit is checked between slots, so an expression taking weeks to evaluate must check it itself
     * when it is found in code we do not trust, which is code executed by [whitelist].
     */
    public class ExpressionTimeLimitTests
    {
        static readonly TimeSpan _limit = TimeSpan.FromMilliseconds(500);

        // Every level reads all ten nodes of the one below it, each of them being such an expression, hence 10^levels reads.
        static string Nested(int levels, string consumer)
        {
            var result = new StringBuilder(".z:q\n.n0\n");
            for (var idx = 0; idx < 10; idx++)
            {
                result.Append("   .:a\n");
            }
            for (var level = 1; level < levels; level++)
            {
                result.Append($".n{level}\n");
                for (var idx = 0; idx < 10; idx++)
                {
                    result.Append($"   .:x:@.n{level - 1}/*/={{@.z}}\n");
                }
            }
            return result.Append(consumer.Replace("LAST", $"@.n{levels - 1}/*")).ToString();
        }

        [Theory]
        [InlineData("get-count:x:LAST/={@.z}")]
        [InlineData("exists:x:LAST/={@.z}")]
        [InlineData("unwrap:x:LAST")]
        [InlineData("set-value:x:LAST/={@.z}\n   .:foo")]
        [InlineData("for-each:x:LAST/={@.z}\n   return")]
        [InlineData("remove-nodes:x:LAST/={@.z}")]
        [InlineData("add:x:.\n   get-nodes:x:LAST/={@.z}")]
        [InlineData("if\n   exists:x:LAST/={@.z}\n   .lambda\n      return")]
        public async Task NestedExpressions_StopInsideWhitelist(string consumer)
        {
            var timer = Stopwatch.StartNew();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await Whitelist(Nested(13, consumer), _limit));

            // Without the check this takes weeks. The margin is for slow build servers.
            Assert.True(timer.Elapsed < TimeSpan.FromSeconds(20), $"Stopped after {timer.Elapsed}");
        }

        [Fact]
        public async Task LongListOfExpressions_StopsInsideWhitelist()
        {
            // Every expression searches through the list to find a node that is in front of it.
            var list = new Node(".n", null, Enumerable.Range(0, 1000000).Select(_ => new Node(".", Expression.Create("@.q"))));
            var lambda = new Node("", null, new[] { new Node(".q", "foo"), list, new Node("unwrap", Expression.Create("../*/.n/*")) });
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await Whitelist(lambda, _limit));
        }

        [Fact]
        public async Task SandboxedCodeCannotCatchItsWayOut()
        {
            var code = "try\n" + string.Concat(Nested(13, "get-count:x:LAST/={@.z}").Split('\n').Select(x => "   " + x + "\n")) +
                ".catch\n   .foo:bar\n   get-value:x:@.foo\nreturn:x:../*/.catch/*/get-value";
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await Whitelist(code, _limit));
        }

        [Fact]
        public async Task FewLevels_GiveTheSameResultInsideAndOutside()
        {
            var code = Nested(4, "get-count:x:LAST\nget-value:x:LAST/0/./0\nget-count:x:LAST/={@.z}\nreturn-nodes:x:../*/[get-count|get-value]");
            var inside = await Whitelist(code, TimeSpan.FromMinutes(5));
            Assert.Equal("10", inside.Children.First().Get<string>());
            Assert.Equal("0", inside.Children.Last().Get<string>());
        }

        [Theory]
        [InlineData("-/[1,1]")]
        [InlineData("+/[1,3]")]
        public void SkippedNodesAreNotRead(string expression)
        {
            // A root node has no siblings, so reading its previous or next one throws.
            var root = new Node();
            Assert.Empty(Expression.Create(expression).Evaluate(root));
            using var cancellation = new CancellationTokenSource();
            Expression.StopWhen(cancellation.Token);
            Assert.Empty(Expression.Create(expression).Evaluate(root));
        }

        [Fact]
        public async Task CodeAfterWhitelistIsNotStopped()
        {
            var signaler = Common.GetSignaler();
            var context = CreateContext(TimeSpan.FromMinutes(5));
            await signaler.ScopeAsync("execution.context", context, async () =>
                await signaler.SignalAsync("eval", CreateWhitelist(HyperlambdaParser.Parse("return:foo"))));

            // This is what code handling a timeout does.
            context.Cancel();
            Assert.Equal("bar", Trusted());
        }

        [Fact]
        public async Task CodeHandlingTheTimeoutIsNotStopped()
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await Whitelist(Nested(13, "get-count:x:LAST/={@.z}"), _limit));
            Assert.Equal("bar", Trusted());
        }

        [Fact]
        public async Task CodeOutsideWhitelistIsNotStopped()
        {
            var signaler = Common.GetSignaler();
            var context = CreateContext(TimeSpan.FromMinutes(5));
            context.Cancel();
            await signaler.ScopeAsync("execution.context", context, () =>
            {
                Assert.Equal("bar", Trusted());
                return Task.CompletedTask;
            });
        }

        [Fact]
        public async Task WhitelistWithoutTimeLimitStillWorks()
        {
            var signaler = Common.GetSignaler();
            var lambda = CreateWhitelist(HyperlambdaParser.Parse(".foo:bar\nreturn:x:@.foo"));
            await signaler.SignalAsync("eval", lambda);
            Assert.Equal("bar", lambda.Children.First().Value);
        }

        #region [ -- Private helper methods -- ]

        static string Trusted()
        {
            return HyperlambdaParser.Parse(".foo:bar\nget-value:x:@.foo").Children.Last().GetEx<string>();
        }

        static magic.signals.contracts.ExecutionContext CreateContext(TimeSpan limit)
        {
            var result = new magic.signals.contracts.ExecutionContext("expression-test", new CancellationTokenSource());
            result.TrySetTimeout(limit);
            return result;
        }

        static Node CreateWhitelist(Node code)
        {
            var slots = new[] { "get-count", "get-value", "get-nodes", "exists", "unwrap", "set-value", "for-each", "remove-nodes", "add", "if", "try", "return", "return-nodes" };
            var vocabulary = new Node("vocabulary", null, slots.Select(x => new Node(x)));
            code.Name = ".lambda";
            return new Node("", null, new[] { new Node("whitelist", null, new[] { vocabulary, code }) });
        }

        static Task<Node> Whitelist(string code, TimeSpan limit)
        {
            return Whitelist(HyperlambdaParser.Parse(code), limit);
        }

        static async Task<Node> Whitelist(Node code, TimeSpan limit)
        {
            var signaler = Common.GetSignaler();
            var lambda = CreateWhitelist(code);
            await signaler.ScopeAsync("execution.context", CreateContext(limit), async () =>
                await signaler.SignalAsync("eval", lambda));
            return lambda.Children.First();
        }

        #endregion
    }
}
