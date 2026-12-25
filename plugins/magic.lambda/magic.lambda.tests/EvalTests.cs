/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using System.Threading.Tasks;
using Xunit;
using magic.node;
using magic.node.extensions;

namespace magic.lambda.tests
{
    public class EvalTests
    {
        [Fact]
        public void InvokeCustomSignal()
        {
            var lambda = Common.Evaluate(@"foo");
            Assert.Equal("OK", lambda.Children.First().Value);
        }

        [Fact]
        public void InvokeNonExistingSignal_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"foo_XXX"));
        }

        [Fact]
        public void InvokeEval()
        {
            var lambda = Common.Evaluate(@"
.src
eval
   """"
   .
   set-value:x:@.src
      .:OK
");
            Assert.Equal("OK", lambda.Children.First().Value);
        }

        [Fact]
        public void InvokeEvalExpression()
        {
            var lambda = Common.Evaluate(@"
.src
try
   .eval
      throw:foo
   eval:x:@.eval
.catch
   set-value:x:@.src
      .:OK
");
            Assert.Equal("OK", lambda.Children.First().Value);
        }

        [Fact]
        public void InvokeEvalThrows()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.src
eval:x:@.src
   set-value:x:@.src
      .:OK
"));
        }

        [Fact]
        public async Task InvokeEvalAsync()
        {
            var lambda = await Common.EvaluateAsync(@"
.src
eval
   set-value:x:@.src
      .:OK
");
            Assert.Equal("OK", lambda.Children.First().Value);
        }

        [Fact]
        public void EvalWhitelist()
        {
            var lambda = Common.Evaluate(@"
.result
add:x:-
   whitelist
      vocabulary
         return
         vocabulary
      .lambda
         vocabulary
         return:x:-/*
");
            Assert.Equal(2, lambda.Children.First().Children.Count());
            var first = lambda.Children.First().Children.First().Get<string>();
            var second = lambda.Children.First().Children.Skip(1).First().Get<string>();
            Assert.True(first == "return" || first == "vocabulary");
            Assert.True(second == "return" || second == "vocabulary");
        }

        [Fact]
        public async Task EvalWhitelistAsync()
        {
            var lambda = await Common.EvaluateAsync(@"
.result
add:x:-
   whitelist
      vocabulary
         return
         vocabulary
      .lambda
         vocabulary
         return:x:-/*
");
            Assert.Equal(2, lambda.Children.First().Children.Count());
            var first = lambda.Children.First().Children.First().Get<string>();
            var second = lambda.Children.First().Children.Skip(1).First().Get<string>();
            Assert.True(first == "return" || first == "vocabulary");
            Assert.True(second == "return" || second == "vocabulary");
        }

        [Fact]
        public void EvalWhitelist_WildcardPin_Succeeds()
        {
            var lambda = Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:foo-*
      .lambda
         return-value:foo-bar
");
            Assert.Equal("foo-bar", lambda.Children.First().Value);
        }

        [Fact]
        public void EvalWhitelist_WildcardPin_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:foo-*
      .lambda
         return-value:bar-foo
"));
        }

        [Fact]
        public void EvalWhitelist_ExactPin_Succeeds()
        {
            var lambda = Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:foo-bar
      .lambda
         return-value:foo-bar
");
            Assert.Equal("foo-bar", lambda.Children.First().Value);
        }

        [Fact]
        public void EvalWhitelist_ExactPin_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:foo-bar
      .lambda
         return-value:foo-barx
"));
        }

        [Fact]
        public void EvalWhitelist_WildcardNotLast_Throws()
        {
            // A wildcard anywhere but the end is refused rather than silently matching nothing.
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:fo*o
      .lambda
         return-value:foo
"));
        }

        [Fact]
        public void EvalWhitelist_LeadingWildcard_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:*foo
      .lambda
         return-value:barfoo
"));
        }

        [Fact]
        public void EvalWhitelist_Nested_Throws()
        {
            // A nested declaration would replace the vocabulary rather than narrow it.
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
whitelist
   vocabulary
      whitelist
      vocabulary
      return-value
   .lambda
      whitelist
         vocabulary
            return-value
            io.file.load
         .lambda
            return-value:escaped
"));
        }

        [Fact]
        public void EvalWhitelist_MultiplePins_MatchesEither()
        {
            var lambda = Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:foo-bar
         return-value:baz-*
      .lambda
         return-value:baz-howdy
");
            Assert.Equal("baz-howdy", lambda.Children.First().Value);
        }

        [Fact]
        public void EvalWhitelist_WildcardNotAtEnd_Refused()
        {
            // A wildcard is only legal as the last character, hence this pattern is refused.
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:fo*o
      .lambda
         return-value:fooo
"));
        }

        [Fact]
        public void EvalWhitelist_WildcardMatchesEmptyRemainder()
        {
            var lambda = Common.Evaluate(@"
.result
set-value:x:@.result
   whitelist
      vocabulary
         return-value:foo*
      .lambda
         return-value:foo
");
            Assert.Equal("foo", lambda.Children.First().Value);
        }

        [Fact]
        public void EvalWhitelist_01_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.result
add:x:-
   whitelist
      vocabulary
         return
         vocabulary
      .lambda
         .foo
         set-value:x:@.foo
            .:foo
         vocabulary
         return:x:-/*
"));
        }

        [Fact]
        public async Task EvalWhitelistAsync_01_Throws()
        {
            await Assert.ThrowsAsync<HyperlambdaException>(async () => await Common.EvaluateAsync(@"
.result
add:x:-
   whitelist
      vocabulary
         return
         vocabulary
      .lambda
         .foo
         set-value:x:@.foo
            .:foo
         vocabulary
         return:x:-/*
"));
        }

        [Fact]
        public void EvalWhitelist_02_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
whitelist
   .lambda
      .foo
      set-value:x:@.foo
         .:foo
"));
        }

        [Fact]
        public async Task EvalWhitelistAsync_02_Throws()
        {
            await Assert.ThrowsAsync<HyperlambdaException>(async () => await Common.EvaluateAsync(@"
whitelist
   .lambda
      .foo
      set-value:x:@.foo
         .:foo
"));
        }

        [Fact]
        public void EvalWhitelist_03_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
whitelist
   vocabulary
      add
      vocabulary
"));
        }

        [Fact]
        public async Task EvalWhitelistAsync_03_Throws()
        {
            await Assert.ThrowsAsync<HyperlambdaException>(async () => await Common.EvaluateAsync(@"
whitelist
   vocabulary
      add
      vocabulary
"));
        }

        [Fact]
        public void EvalContext()
        {
            var lambda = Common.Evaluate(@"
.result
context:foo
   value:bar
   .lambda
      set-value:x:@.result
         get-context:foo
");
            Assert.Equal("bar", lambda.Children.First().Get<string>());
        }

        [Fact]
        public void EvalContextNode()
        {
            var lambda = Common.Evaluate(@"
.result
context:foo
   value:node:bar
   .lambda
      set-value:x:@.result
         get-context:foo
");
            Assert.Equal("bar", lambda.Children.First().Get<Node>().Children.First().Name);
        }

        [Fact]
        public async Task EvalContextAsync()
        {
            var lambda = await Common.EvaluateAsync(@"
.result
context:foo
   value:bar
   .lambda
      set-value:x:@.result
         get-context:foo
");
            Assert.Equal("bar", lambda.Children.First().Get<string>());
        }

        [Fact]
        public void EvalContext_Throws_01()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.result
context
   value:bar
   .lambda
      set-value:x:@.result
         get-context:foo
"));
        }

        [Fact]
        public void EvalContext_Throws_02()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.result
context:foo
   value
   .lambda
      set-value:x:@.result
         get-context:foo
"));
        }

        [Fact]
        public void EvalContext_Throws_03()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
context:foo
   value:howdy
"));
        }

        [Fact]
        public void EndlessRecursion_Throws()
        {
            var exception = Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.recurse
   eval:x:@.recurse
eval:x:@.recurse
"));
            Assert.Contains("Maximum execution depth", exception.Message);
        }

        [Fact]
        public void ExecutionDepth_CountsNestedBlocksOnly()
        {
            // More blocks than the maximum depth, but after each other, and not inside of each other.
            var lambda = Common.Evaluate(string.Concat(Enumerable.Repeat("eval\n   foo\n", 1100)));
            Assert.Equal("OK", lambda.Children.Last().Children.First().Value);
        }

        [Fact]
        public void EvalWhitelist_BareInvocation_Throws()
        {
            // Invoking a pinned slot without a value used to crash with a NullReferenceException
            // from the default wildcard comparison, and must now yield a HyperlambdaException.
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
whitelist
   vocabulary
      return-value:foo-*
   .lambda
      return-value
"));
        }
    }
}
