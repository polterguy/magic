/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using magic.node;
using magic.node.extensions;
using magic.node.extensions.hyperlambda;

namespace magic.lambda.validators.tests
{
    public class ValidatorTests
    {
        [Fact]
        public void VerifyEmail()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "foo@bar.com");
            signaler.Signal("validators.email", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyEmail_FAILS()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "foo@@bar.com");
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.email", args));
        }

        [Fact]
        public void VerifyInteger()
        {
            var signaler = Common.Initialize();
            var args = new Node("", 5, new Node[] { new Node("min", 4), new Node("max", 7) });
            signaler.Signal("validators.integer", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyInteger_FAILS_01()
        {
            var signaler = Common.Initialize();
            var args = new Node("", 8, new Node[] { new Node("min", 4), new Node("max", 7) });
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.integer", args));
        }

        [Fact]
        public void VerifyInteger_FAILS_02()
        {
            var signaler = Common.Initialize();
            var args = new Node("", 3, new Node[] { new Node("min", 4), new Node("max", 7) });
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.integer", args));
        }

        [Fact]
        public void VerifyString_01()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "howdy", new Node[] { new Node("min", 4), new Node("max", 7) });
            signaler.Signal("validators.string", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyString_02()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "howdy");
            signaler.Signal("validators.string", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyString_FAILS_01()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "how", new Node[] { new Node("min", 4), new Node("max", 7) });
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.string", args));
        }

        [Fact]
        public void VerifyString_FAILS_02()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "howdy world", new Node[] { new Node("min", 4), new Node("max", 7) });
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.string", args));
        }

        [Fact]
        public void VerifyUrl()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "http://foo.com");
            signaler.Signal("validators.url", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyHttpsUrl()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "https://foo.com");
            signaler.Signal("validators.url", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyUrl_FAILS()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "foo.com");
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.url", args));
        }

        [Fact]
        public void VerifyDate_01()
        {
            var signaler = Common.Initialize();
            var args = new Node("", DateTime.UtcNow, new Node[] { new Node("min", DateTime.UtcNow.AddSeconds(-5)), new Node("max", DateTime.UtcNow.AddSeconds(5)) });
            signaler.Signal("validators.date", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyDate_02()
        {
            var signaler = Common.Initialize();
            var args = new Node("", DateTime.UtcNow);
            signaler.Signal("validators.date", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyDate_FAILS_01()
        {
            var signaler = Common.Initialize();
            var args = new Node("", DateTime.UtcNow.AddSeconds(10), new Node[] { new Node("min", DateTime.UtcNow.AddSeconds(-5)), new Node("max", DateTime.UtcNow.AddSeconds(5)) });
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.date", args));
        }

        [Fact]
        public void VerifyDate_FAILS_02()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "not a date!");
            Assert.Throws<FormatException>(() => signaler.Signal("validators.date", args));
        }

        [Fact]
        public void VerifyDate_FAILS_03()
        {
            var signaler = Common.Initialize();
            var args = new Node("", DateTime.UtcNow.AddSeconds(-10), new Node[] { new Node("min", DateTime.UtcNow.AddSeconds(-5)), new Node("max", DateTime.UtcNow.AddSeconds(5)) });
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.date", args));
        }

        [Fact]
        public void VerifyEnum()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "foo", new Node[] { new Node("", "foo"), new Node("", "bar") });
            signaler.Signal("validators.enum", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyEnum_FAILS()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "foo1", new Node[] { new Node("", "foo"), new Node("", "bar") });
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.enum", args));
        }

        [Fact]
        public void VerifyEnum_ManyValuesAndOptions()
        {
            var signaler = Common.Initialize();
            var values = new Node(".values", null, Enumerable.Repeat(0, 300000).Select(_ => new Node(".", "last")));
            var args = new Node("validators.enum", Expression.Create("../*/.values/*"));
            args.AddRange(Enumerable.Repeat(0, 300000).Select(_ => new Node(".", "other")));
            args.Add(new Node(".", "last"));
            _ = new Node("", null, new[] { values, args });
            signaler.Signal("validators.enum", args);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyEnum_MessageListsEveryOption()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "bar1", new Node[] { new Node("", "foo"), new Node("", "bar"), new Node("", "bar") });
            var error = Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.enum", args));
            Assert.Equal("'bar1' is not a valid enum of ['foo', 'bar', 'bar'] for [value of node]", error.Message);
        }

        #pragma warning disable S2699
        [Fact]
        public void VerifyMandatory()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "foo");
            signaler.Signal("validators.mandatory", args);
        }
        #pragma warning restore S2699

        [Fact]
        public void VerifyMandator_FAILS()
        {
            var signaler = Common.Initialize();
            var args = new Node("");
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.mandatory", args));
        }

        [Fact]
        public void VerifyRegEx()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "foo", new Node[] { new Node("regex", "^foo$") });
            signaler.Signal("validators.regex", args);
            Assert.Null(args.Value);
            Assert.Empty(args.Children);
        }

        [Fact]
        public void VerifyRegEx_FAILS()
        {
            var signaler = Common.Initialize();
            var args = new Node("", "foo_XXX", new Node[] { new Node("regex", "^foo$") });
            Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.regex", args));
        }

        #pragma warning disable S2699
        [Fact]
        public void ValidateMultipleNodes()
        {
            Common.Evaluate(@".arguments
   foo
      objects
         .
            no:5
         .
            no:10
validators.integer:x:@.arguments/*/foo/*/objects/*/*/no
   min:5
   max:10");
        }
        #pragma warning restore S2699

        #pragma warning disable S2699
        [Fact]
        public void ValidateMandatoryExpression()
        {
            Common.Evaluate(@".arguments
   foo:bar
validators.mandatory:x:@.arguments/*/foo");
        }
        #pragma warning restore S2699

        #pragma warning disable S2699
        [Fact]
        public void ValidateMandatoryExpressionWithChildren()
        {
            Common.Evaluate(@".arguments
   foo
      actual:value
validators.mandatory:x:@.arguments/*/foo");
        }
        #pragma warning restore S2699

        [Fact]
        public void ValidateEmailExpression_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@".arguments
   foo:""Thomas Hansen <foo@bar.com>""
validators.email:x:@.arguments/*/foo"));
        }

        #pragma warning disable S2699
        [Fact]
        public void ValidateInteger()
        {
            Common.Evaluate(@".arguments
   foo:int:5
validators.integer:x:@.arguments/*/foo");
        }
        #pragma warning restore S2699

        [Fact]
        public void ValidateMultipleNodes_FAILS()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@".arguments
   foo
      objects
         .
            no:5
         .
            no:11
validators.integer:x:@.arguments/*/foo/*/objects/*/*/no
   min:5
   max:10"));
        }

        [Fact]
        public void VerifyDefault_01()
        {
            var result = Common.Evaluate(@".arguments
validators.default:x:@.arguments
   foo1:bar1");
            Assert.Single(result.Children.First().Children);
            Assert.Equal("bar1", result.Children.First().Children.First().Get<string>());
        }

        [Fact]
        public void VerifyDefault_02()
        {
            var result = Common.Evaluate(@".arguments
   foo1:bar2
validators.default:x:@.arguments
   foo1:bar1");
            Assert.Single(result.Children.First().Children);
            Assert.Equal("bar2", result.Children.First().Children.First().Get<string>());
        }

        [Fact]
        public void VerifyDefault_03()
        {
            var result = Common.Evaluate(@".arguments
   foo1:bar1
validators.default:x:@.arguments
   foo2:bar2");
            Assert.Equal(2, result.Children.First().Children.Count());
            Assert.Equal("bar1", result.Children.First().Children.First().Get<string>());
            Assert.Equal("bar2", result.Children.First().Children.Skip(1).First().Get<string>());
        }

        [Fact]
        public void VerifyDefault_04()
        {
            var result = Common.Evaluate(@".arguments
validators.default:x:@.arguments
   foo1:bar1
   foo2:bar2");
            Assert.Equal(2, result.Children.First().Children.Count());
            Assert.Equal("bar1", result.Children.First().Children.First().Get<string>());
            Assert.Equal("bar2", result.Children.First().Children.Skip(1).First().Get<string>());
        }

        [Fact]
        public void VerifyDefault_05()
        {
            var result = Common.Evaluate(@".arguments
   foo1:bar1
validators.default:x:@.arguments
   foo1:bar1
   foo2:bar2");
            Assert.Equal(2, result.Children.First().Children.Count());
            Assert.Equal("bar1", result.Children.First().Children.First().Get<string>());
            Assert.Equal("bar2", result.Children.First().Children.Skip(1).First().Get<string>());
        }

        [Fact]
        public void VerifyDefault_06()
        {
            var result = Common.Evaluate(@".arguments
   foo1
validators.default:x:@.arguments
   foo1:bar1
   foo2:bar2");
            Assert.Equal(2, result.Children.First().Children.Count());
            Assert.Equal("bar1", result.Children.First().Children.First().Get<string>());
            Assert.Equal("bar2", result.Children.First().Children.Skip(1).First().Get<string>());
        }

        [Fact]
        public void VerifyDefault_07()
        {
            var result = Common.Evaluate(@".arguments
   foo1
validators.default:x:@.arguments
   foo1:bar1
   foo2:bar2");
            Assert.Equal(2, result.Children.First().Children.Count());
            Assert.Equal("bar1", result.Children.First().Children.First().Get<string>());
            Assert.Equal("bar2", result.Children.First().Children.Skip(1).First().Get<string>());
            Assert.Equal("foo1", result.Children.First().Children.First().Name);
            Assert.Equal("foo2", result.Children.First().Children.Skip(1).First().Name);
        }

        [Fact]
        public async Task VerifyRegex_Timeout_01()
        {
            var exception = await Assert.ThrowsAsync<HyperlambdaException>(async () =>
                await EvaluateWithDeadline(@"
.pat:(a+)+$
.foo:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaab
validators.regex:x:@.foo
   regex:x:@.pat
", TimeSpan.FromMilliseconds(50)));

            Assert.Contains("timed out", exception.Message);
        }

        [Fact]
        public async Task VerifyRegex_Timeout_ManySlowValues()
        {
            // No single value is anywhere near the deadline, but all of them together would take minutes.
            var value = new string('a', 24) + "b";
            var values = new Node(".values", null, Enumerable.Repeat(0, 10000).Select(_ => new Node(".", value)));
            var validator = new Node("validators.regex", Expression.Create("../*/.values/*"), new[] { new Node("regex", "^((a|aa)+$|a+b)") });
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await EvaluateWithDeadline(new Node("", null, new[] { values, validator }), TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public async Task VerifyRegex_WithinDeadline_01()
        {
            var exception = await Record.ExceptionAsync(async () => await EvaluateWithDeadline(@"
.pat:han[0-9]*sen
.foo:thomas han0123sen
validators.regex:x:@.foo
   regex:x:@.pat
", TimeSpan.FromSeconds(5)));

            Assert.Null(exception);
        }

        [Fact]
        public void VerifyRegex_Error_Truncated()
        {
            var signaler = Common.Initialize();
            var args = new Node("", new string('a', 5000), new Node[] { new Node("regex", "nomatch") });

            var ex = Assert.Throws<HyperlambdaException>(() => signaler.Signal("validators.regex", args));

            Assert.Contains("\u2026", ex.Message);
            Assert.True(ex.Message.Length < 200);
        }

        #region [ -- Private helper methods -- ]

        static Task<Node> EvaluateWithDeadline(string hl, TimeSpan deadline)
        {
            return EvaluateWithDeadline(HyperlambdaParser.Parse(hl), deadline);
        }

        static async Task<Node> EvaluateWithDeadline(Node lambda, TimeSpan deadline)
        {
            var signaler = Common.Initialize();
            var context = new magic.signals.contracts.ExecutionContext("regex-timeout-test", new CancellationTokenSource());
            context.TrySetTimeout(deadline);

            await signaler.ScopeAsync("execution.context", context, async () =>
            {
                await signaler.SignalAsync("eval", lambda);
            });
            return lambda;
        }

        #endregion

        [Fact]
        public void Default_AllDescendants_AddsToEachNodeOnce()
        {
            var lambda = Common.Evaluate(@"
.arguments
   foo
validators.default:x:@.arguments/**
   bar:1");
            var args = lambda.Children.First();
            Assert.Equal("1", args.Children.First(x => x.Name == "bar").Value);
            Assert.Equal("1", args.Children.First(x => x.Name == "foo").Children.Single().Value);
            Assert.Empty(args.Children.First(x => x.Name == "bar").Children);
        }
    }
}
