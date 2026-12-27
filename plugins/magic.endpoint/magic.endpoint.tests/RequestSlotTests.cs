/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using magic.node;
using magic.node.extensions;
using magic.node.extensions.hyperlambda;
using magic.signals.contracts;
using magic.endpoint.contracts.poco;

namespace magic.endpoint.tests
{
    public class RequestSlotTests
    {
        static readonly string[] FooAndX = ["foo", "x"];

        static Node Signal(string slot, MagicRequest request, Action<Node> args = null)
        {
            var signaler = Common.Initialize().GetService<ISignaler>();
            var node = new Node(slot);
            args?.Invoke(node);
            signaler.Scope("http.request", request, () => signaler.Signal(slot, node));
            return node;
        }

        static MagicRequest Request(string ip = "192.168.1.7") => new MagicRequest
        {
            URL = "/magic/modules/foo/bar",
            Ip = IPAddress.Parse(ip),
        };

        static MagicResponse SetHeader(string name, List<Node> whitelist)
        {
            var signaler = Common.Initialize().GetService<ISignaler>();
            var response = new MagicResponse();
            var node = new Node("response.headers.set");
            node.Add(new Node(name, "application/json;,text/html"));
            signaler.Scope("http.response", response, () =>
                signaler.Scope("whitelist", whitelist, () =>
                    signaler.Signal("response.headers.set", node)));
            return response;
        }

        [Theory]
        [InlineData("Content-Type")]
        [InlineData("content-type")]
        [InlineData("NEL")]
        [InlineData("Report-To")]
        [InlineData("Clear-Site-Data")]
        [InlineData("Set-Cookie")]
        [InlineData("X-Accel-Redirect")]
        [InlineData("Link")]
        public void SandboxedCodeCannotSetOtherHeaders(string name)
        {
            Assert.Throws<HyperlambdaException>(() => SetHeader(name, [new Node("response.headers.set")]));
        }

        [Fact]
        public void HeadersCanBeSet()
        {
            Assert.Single(SetHeader("cache-control", [new Node("response.headers.set")]).Headers);
            Assert.Single(SetHeader("X-Foo", null).Headers);
            Assert.Single(SetHeader("Content-Type", null).Headers);
        }

        static MagicResponse SetCookie(string name, List<Node> whitelist)
        {
            var signaler = Common.Initialize().GetService<ISignaler>();
            var response = new MagicResponse();
            var node = new Node("response.cookies.set", name, [new Node("value", "foo")]);
            signaler.Scope("http.response", response, () =>
                signaler.Scope("whitelist", whitelist, () =>
                    signaler.Signal("response.cookies.set", node)));
            return response;
        }

        [Theory]
        [InlineData("ticket")]
        [InlineData("Ticket")]
        [InlineData(" ticket ")]
        public void SandboxedCodeCannotSetTicketCookie(string name)
        {
            Assert.Throws<HyperlambdaException>(() => SetCookie(name, [new Node("response.cookies.set")]));
        }

        [Fact]
        public void CookiesCanBeSet()
        {
            Assert.Single(SetCookie("theme", [new Node("response.cookies.set")]).Cookies);
            Assert.Single(SetCookie("ticket", null).Cookies);
        }

        [Fact]
        public void IpDefaultsToIpv4()
        {
            Assert.Equal("192.168.1.7", Signal("request.ip", Request()).Value);
        }

        [Fact]
        public void Ipv4MapsAnIpv6MappedAddress()
        {
            Assert.Equal("10.0.0.1", Signal("request.ip", Request("::ffff:10.0.0.1")).Value);
        }

        [Fact]
        public void IpCanBeReturnedAsIpv6()
        {
            var node = Signal("request.ip", Request(), x => x.Add(new Node("version", "ipv6")));
            Assert.Equal("::ffff:192.168.1.7", node.Value);
        }

        [Fact]
        public void IpWithUnknownVersionThrows()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Signal("request.ip", Request(), x => x.Add(new Node("version", "ipv9"))));
            Assert.Contains("ipv9", ex.Message);
        }

        [Fact]
        public void UrlReturnsUrlAndQueryParameters()
        {
            var request = Request();
            request.Query["foo"] = "bar";
            request.Query["x"] = "1";
            var node = Signal("request.url", request);
            Assert.Equal("/magic/modules/foo/bar", node.Value);
            Assert.Equal(FooAndX, node.Children.Select(x => x.Name).OrderBy(x => x).ToArray());
            Assert.Equal("bar", node.Children.First(x => x.Name == "foo").Value);
        }

        [Fact]
        public void ServerIpCanBeReturnedAsIpv6()
        {
            var node = Signal("server.ip", Request(), x => x.Add(new Node("version", "ipv6")));
            Assert.True(IPAddress.TryParse(node.Get<string>(), out _));
        }

        [Fact]
        public void ServerIpWithUnknownVersionThrows()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Signal("server.ip", Request(), x => x.Add(new Node("version", "ipv9"))));
            Assert.Contains("ipv9", ex.Message);
        }

        [Fact]
        public void VerbIsReturned()
        {
            var request = Request();
            request.Verb = "post";
            Assert.Equal("post", Signal("request.verb", request).Value);
        }

        [Fact]
        public void CookiesAreLookedUpByName()
        {
            var request = Request();
            request.Cookies["session"] = "abc";
            Assert.Equal("abc", Signal("request.cookies.get", request, x => x.Value = "session").Value);
            Assert.Null(Signal("request.cookies.get", request, x => x.Value = "missing").Value);
        }

        [Fact]
        public void HeadersAreLookedUpByName()
        {
            var request = Request();
            request.Headers["X-Custom"] = "yes";
            Assert.Equal("yes", Signal("request.headers.get", request, x => x.Value = "X-Custom").Value);
            Assert.Null(Signal("request.headers.get", request, x => x.Value = "X-Missing").Value);
        }

        [Fact]
        public void MimeTypesCanBeAddedAndListed()
        {
            var extension = string.Concat(".", Guid.NewGuid().ToString("N").AsSpan(0, 8));
            Signal("mime.add", Request(), x =>
            {
                x.Value = extension;
                x.Add(new Node("", "application/x-magic-test"));
            });
            var listed = Signal("mime.list", Request());
            Assert.Equal("application/x-magic-test", listed.Children.First(x => x.Name == extension).Value);
            Assert.Contains(listed.Children, x => x.Name == "json");
        }

        [Fact]
        public void MimeAddChildCannotChangeApprovedExtension()
        {
            var approved = string.Concat("a", Guid.NewGuid().ToString("N").AsSpan(0, 8));
            var swapped = string.Concat("b", Guid.NewGuid().ToString("N").AsSpan(0, 8));
            var signaler = Common.Initialize().GetService<ISignaler>();

            // A child rewriting the extension's node must not change the extension the whitelist approved.
            var lambda = HyperlambdaParser.Parse($@"
whitelist
   vocabulary
      mime.add:{approved}
      set-value
   .lambda
      .ext:{approved}
      mime.add:x:@.ext
         .:application/x-magic-test
         set-value:x:@.ext
            .:{swapped}
");
            signaler.Signal("eval", lambda);

            var mimeTypes = Signal("mime.list", Request());
            Assert.Contains(mimeTypes.Children, x => x.Name == approved);
            Assert.DoesNotContain(mimeTypes.Children, x => x.Name == swapped);
        }
    }
}
