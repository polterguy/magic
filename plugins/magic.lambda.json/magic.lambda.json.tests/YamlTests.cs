/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using Xunit;
using magic.node.extensions;
using magic.lambda.json.utilities;

namespace magic.lambda.json.tests
{
    /*
     * YAML aliases repeat the node their anchor names, so aliases referring to aliases turn a few
     * hundred bytes into gigabytes (the "billion laughs" attack). [YamlGuard] refuses any document
     * that contains one, and both YAML slots run it before deserializing.
     */
    public class YamlTests
    {
        const string Aliased = "a: &a [x]\nb: *a";
        const string NestedAliases = "a: &a [x]\nb: &b [*a]\nc: [*b]";
        const string Plain = "a: 1\nb:\n  - x\n  - y";

        [Fact]
        public void GuardRefusesAliases()
        {
            var exception = Assert.Throws<HyperlambdaException>(() => YamlGuard.Ensure(Aliased));

            Assert.Equal("YAML aliases are not supported", exception.Message);
        }

        [Fact]
        public void GuardRefusesNestedAliases()
        {
            var exception = Assert.Throws<HyperlambdaException>(() => YamlGuard.Ensure(NestedAliases));

            Assert.Equal("YAML aliases are not supported", exception.Message);
        }

        [Fact]
        public void GuardAcceptsPlainYamlAndUnusedAnchors()
        {
            var plain = Record.Exception(() => YamlGuard.Ensure("a: 1\nb:\n  - x\n  - y"));
            var anchor = Record.Exception(() => YamlGuard.Ensure("a: &a [x]"));

            Assert.Null(plain);
            Assert.Null(anchor);
        }

        [Fact]
        public void Yaml2LambdaRefusesAliases()
        {
            var exception = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($"yaml2lambda:@\"{Aliased}\""));

            Assert.Equal("YAML aliases are not supported", exception.Message);
        }

        [Fact]
        public void Yaml2JsonRefusesAliases()
        {
            var exception = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($"yaml2json:@\"{Aliased}\""));

            Assert.Equal("YAML aliases are not supported", exception.Message);
        }

        [Fact]
        public void Yaml2LambdaParsesPlainYaml()
        {
            var lambda = Common.Evaluate($"yaml2lambda:@\"{Plain}\"");
            var result = lambda.Children.First();

            Assert.Equal("1", result.Children.First(x => x.Name == "a").Get<string>());
            var b = result.Children.First(x => x.Name == "b");
            Assert.Equal(2, b.Children.Count());
            Assert.Equal("x", b.Children.First().Get<string>());
            Assert.Equal("y", b.Children.Skip(1).First().Get<string>());
        }

        [Fact]
        public void Yaml2JsonParsesPlainYaml()
        {
            var lambda = Common.Evaluate($"yaml2json:@\"{Plain}\"");
            var json = lambda.Children.First().Get<string>().Replace(" ", "");

            Assert.Contains("\"a\":\"1\"", json);
            Assert.Contains("\"b\":[\"x\",\"y\"]", json);
        }
    }
}
