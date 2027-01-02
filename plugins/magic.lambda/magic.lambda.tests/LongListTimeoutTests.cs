/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Xunit;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.lambda.tests
{
    /*
     * A single slot working its way through a long list must stop when its time is up, and not when it is done.
     * Every one of these would take minutes if it did not.
     */
    public class LongListTimeoutTests
    {
        const int Many = 300000;

        [Theory]
        [InlineData("insert-before")]
        [InlineData("insert-after")]
        public async Task Insert(string slot)
        {
            var source = new Node(".", null, CreateMany(Many * 5, () => new Node("foo")));
            await AssertStops(
                new Node(".data", null, CreateMany(Many * 5, () => new Node("bar"))),
                new Node(slot, Expression.Create("../*/.data/0"), new[] { source }));
        }

        [Fact]
        public async Task Apply()
        {
            var arguments = CreateMany(Many, () => new Node("other")).Append(new Node("arg", "value"));
            await AssertStops(
                new Node(".data", null, CreateMany(Many, () => new Node("foo", "{arg}"))),
                new Node("apply", Expression.Create("../*/.data"), arguments));
        }

        [Fact]
        public async Task Switch()
        {
            var cases = CreateMany(Many, () => new Node("case", "foo"));
            await AssertStops(new Node("switch", "foo", cases));
        }

        [Theory]
        [InlineData("and", true)]
        [InlineData("or", false)]
        public async Task Logical(string slot, bool value)
        {
            // Every condition searches through the list to find a node that is in front of it.
            var conditions = CreateMany(Many, () => new Node("get-value", Expression.Create("@.value")));
            await AssertStops(
                new Node(".value", value),
                new Node(".data", null, CreateMany(Many, () => new Node("foo"))),
                new Node(slot, null, conditions));
        }

        #region [ -- Private helper methods -- ]

        static IEnumerable<Node> CreateMany(int count, Func<Node> create)
        {
            return Enumerable.Range(0, count).Select(_ => create());
        }

        static async Task AssertStops(params Node[] statements)
        {
            var signaler = Common.GetSignaler();
            var lambda = new Node("", null, statements);
            var context = new magic.signals.contracts.ExecutionContext("long-list-test", new CancellationTokenSource());
            context.TrySetTimeout(TimeSpan.FromMilliseconds(500));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await signaler.ScopeAsync("execution.context", context, async () =>
                    await signaler.SignalAsync("eval", lambda)));
        }

        #endregion
    }
}
