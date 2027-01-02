/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using System.Collections.Generic;
using Xunit;
using magic.node.extensions;

namespace magic.node.tests
{
    /*
     * The '-' and '+' iterators and Node.RemoveRange must yield exactly what one node at a time yields, also for
     * lists so long that searching from the beginning for every node would take minutes.
     */
    public class LongListTests
    {
        const int Many = 1000000;

        [Theory]
        [InlineData("*/-", "4,0,1,2,3")]
        [InlineData("*/+", "1,2,3,4,0")]
        [InlineData("*/-/-", "3,4,0,1,2")]
        [InlineData("*/+/-", "0,1,2,3,4")]
        [InlineData("*/[d|c]/-", "1,2")]
        [InlineData("*/[a|c]/+", "1,3,0")]
        [InlineData("3/--/[0,3]", "2,1,0")]
        [InlineData("*/--/*/--", ",0,1,2,3")]
        public void Siblings(string expression, string expected)
        {
            var root = new Node("");
            foreach (var idx in new[] { "a", "b", "c", "d", "a" })
            {
                root.Add(new Node(idx, root.ChildCount));
            }

            var result = Expression.Create(expression).Evaluate(root);
            Assert.Equal(expected, string.Join(",", result.Select(x => x.Value)));
        }

        [Theory]
        [InlineData("*/-")]
        [InlineData("*/+")]
        [InlineData("*/[b|c]/-")]
        [InlineData("*/--")]
        public void SiblingsOfMany(string expression)
        {
            var root = CreateMany();
            Assert.NotEmpty(Expression.Create(expression).Evaluate(root).ToList());
        }

        [Fact]
        public void ManyNames()
        {
            var root = CreateMany();
            var names = string.Concat(Enumerable.Repeat("x|", Many));
            Assert.Equal(Many / 2, Expression.Create($"*/[{names}b]").Evaluate(root).Count());
        }

        [Fact]
        public void RemoveRange()
        {
            var root = CreateMany();
            var removing = root.Children.Where(x => x.Name == "b").ToList();
            root.RemoveRange(removing);
            Assert.Equal(Many / 2, root.ChildCount);
            Assert.All(root.Children, x => Assert.Equal("a", x.Name));
            Assert.All(removing, x => Assert.Null(x.Parent));
        }

        [Fact]
        public void RemoveRange_IgnoresNodesOfOthers()
        {
            var other = new Node("other", null, new[] { new Node("child") });
            var root = new Node("", null, new[] { new Node("a") });
            root.RemoveRange(other.Children);
            new Node("empty").RemoveRange(other.Children);
            Assert.Single(root.Children);
            Assert.Same(other, other.Children.Single().Parent);
        }

        #region [ -- Private helper methods -- ]

        static Node CreateMany()
        {
            var children = new List<Node>(Many);
            for (var idx = 0; idx < Many; idx++)
            {
                children.Add(new Node(idx % 2 == 0 ? "a" : "b"));
            }
            return new Node("", null, children);
        }

        #endregion
    }
}
