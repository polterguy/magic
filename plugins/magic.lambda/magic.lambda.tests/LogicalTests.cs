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
    public class LogicalTests
    {
        [Fact]
        public void And_01()
        {
            var lambda = Common.Evaluate(@"
.foo1:bool:true
and
   get-value:x:../*/.foo1
   .:bool:true");
            Assert.True((bool)lambda.Children.Skip(1).First().Value);
        }

        [Fact]
        public void And_02()
        {
            var lambda = Common.Evaluate(@"
.foo1:bool:true
and
   get-value:x:../*/.foo1
   .:bool:true
   .:bool:false");
            Assert.False((bool)lambda.Children.Skip(1).First().Value);
        }

        [Fact]
        public void AndWhitelist()
        {
            var lambda = Common.Evaluate(@"
whitelist
   vocabulary
      get-value
      and
      return
   .lambda
      .foo1:bool:true
      and
         get-value:x:../*/.foo1
         .:bool:true
      return:x:-");
            Assert.True(lambda.Children.First().Get<bool>());
        }

        [Fact]
        public void AndWhitelist_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
whitelist
   vocabulary
      and
   .lambda
      .foo1:bool:true
      and
         get-value:x:../*/.foo1
         .:bool:true"));
        }

        [Fact]
        public void OrWhitelist()
        {
            var lambda = Common.Evaluate(@"
whitelist
   vocabulary
      get-value
      or
      return
   .lambda
      .foo1:bool:false
      or
         get-value:x:../*/.foo1
         .:bool:true
      return:x:-");
            Assert.True(lambda.Children.First().Get<bool>());
        }

        [Fact]
        public async Task OrWhitelistAsync_Throws()
        {
            await Assert.ThrowsAsync<HyperlambdaException>(async () => await Common.EvaluateAsync(@"
whitelist
   vocabulary
      or
   .lambda
      .foo1:bool:true
      or
         get-value:x:../*/.foo1
         .:bool:true"));
        }

        [Fact]
        public void OrWhitelist_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
.foo1:bool:true
whitelist
   vocabulary
      set-value
      or
   .lambda
      or
         get-value:x:../*/.foo1
         .:bool:true"));
        }

        [Fact]
        public async Task AndWhitelistAsync_Throws()
        {
            await Assert.ThrowsAsync<HyperlambdaException>(async () => await Common.EvaluateAsync(@"
.foo1:bool:true
whitelist
   vocabulary
      set-value
      and
   .lambda
      and
         get-value:x:../*/.foo1
         .:bool:true"));
        }

        [Fact]
        public void Or_01()
        {
            var lambda = Common.Evaluate(@"
.foo1:bool:true
or
   get-value:x:../*/.foo1
   .:bool:false");
            Assert.True((bool)lambda.Children.Skip(1).First().Value);
        }

        [Fact]
        public void Or_02()
        {
            var lambda = Common.Evaluate(@"
.foo1:bool:false
or
   get-value:x:../*/.foo1
   .:bool:true
   .:bool:false");
            Assert.True((bool)lambda.Children.Skip(1).First().Value);
        }

        [Fact]
        public void Or_03()
        {
            var lambda = Common.Evaluate(@"
.foo1:bool:false
or
   get-value:x:../*/.foo1
   .:bool:false
   .:bool:false");
            Assert.False((bool)lambda.Children.Skip(1).First().Value);
        }

        [Fact]
        public async Task DeeplyNestedOr_ThrowsInsteadOfOverflowingTheStack()
        {
            var root = new Node();
            var current = root;
            for (var idx = 0; idx < 20_000; idx++)
            {
                var child = new Node("or");
                current.Add(child);
                current = child;
            }
            current.Add(new Node(".", true));
            var signaler = Common.GetSignaler();
            var exception = await Assert.ThrowsAsync<HyperlambdaException>(() => signaler.SignalAsync("eval", root));
            Assert.Contains("nested too deeply", exception.Message);
        }
    }
}
