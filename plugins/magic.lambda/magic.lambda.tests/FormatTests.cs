/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using Xunit;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.lambda.tests
{
    public class FormatTests
    {
        [Fact]
        public void Format_01()
        {
            var lambda = Common.Evaluate(@"
.foo:int:57
format:x:-
   pattern:""{0:00000}""");
            Assert.Equal("00057", lambda.Children.Skip(1).First().Value);
            Assert.Empty(lambda.Children.Skip(1).First().Children);
        }

        [Fact]
        public void Format_02()
        {
            var lambda = Common.Evaluate(@"
.foo:decimal:57
format:x:-
   pattern:""{0:0.00}""");
            Assert.Equal("57.00", lambda.Children.Skip(1).First().Value);
            Assert.Empty(lambda.Children.Skip(1).First().Children);
        }

        [Fact]
        public void Format_03()
        {
            var lambda = Common.Evaluate(@"
.foo:decimal:57
format:x:-
   pattern:""{0:0.00}""
   culture:nb-NO");
            Assert.Equal("57,00", lambda.Children.Skip(1).First().Value);
            Assert.Empty(lambda.Children.Skip(1).First().Children);
        }

        [Fact]
        public void FormatSignatureDocumentsFormattableValueKind()
        {
            var lambda = Common.Evaluate(@"slot.signature:format");
            var input = lambda.Children.First().Children.First(x => x.Name == "input");

            Assert.Equal("scalar", input.Children.First(x => x.Name == "kind").GetEx<string>());
            Assert.Equal(SlotValueMode.ValueOrExpression.ToString(), input.Children.First(x => x.Name == "mode").GetEx<string>());
        }

        [Theory]
        [InlineData("{0:D1000}")]
        [InlineData("{0:N000001000}")]
        [InlineData("{0,1000}")]
        [InlineData("{0, -5000:N2}")]
        [InlineData("{0,5:D5000}")]
        public void Format_HugeWidthOrPrecision_Throws(string pattern)
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate($"format:int:1\n   pattern:\"{pattern}\""));
        }

        [Theory]
        [InlineData("{0:D999}", 999)]
        [InlineData("{0,999}", 999)]
        [InlineData("Year 20260 {0:0000} 12345", 21)]
        public void Format_OrdinaryPattern_Succeeds(string pattern, int length)
        {
            var lambda = Common.Evaluate($"format:int:1\n   pattern:\"{pattern}\"");
            Assert.Equal(length, lambda.Children.First().Get<string>().Length);
        }
    }
}
