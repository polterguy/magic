/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using Xunit;
using magic.node.extensions;
using magic.lambda.io.tests.helpers;

namespace magic.lambda.io.tests
{
    public class WhitelistRefusalTests
    {
        /*
         * A slot that changes the file system cannot be granted to a [whitelist], neither with a pinned path nor without
         * one. Code that needs to save a file for a sandboxed caller does so from a file the vocabulary executes by name.
         */
        [Theory]
        [InlineData("io.file.copy")]
        [InlineData("io.file.delete")]
        [InlineData("io.file.move")]
        [InlineData("io.file.patch")]
        [InlineData("io.file.save")]
        [InlineData("io.file.save.binary")]
        [InlineData("io.file.unzip")]
        [InlineData("io.folder.copy")]
        [InlineData("io.folder.create")]
        [InlineData("io.folder.delete")]
        [InlineData("io.folder.move")]
        [InlineData("io.stream.save-file")]
        public void SlotChangingTheFileSystemCannotBeWhitelisted(string slot)
        {
            var unpinned = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
whitelist
   vocabulary
      {slot}
   .lambda
      return:foo"));
            Assert.Equal($"[{slot}] can never be used inside a [whitelist]", unpinned.Message);

            var pinned = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
whitelist
   vocabulary
      {slot}:/etc/*
   .lambda
      return:foo"));
            Assert.Equal($"[{slot}] can never be used inside a [whitelist]", pinned.Message);
        }

        [Theory]
        [InlineData("io.file.exists")]
        [InlineData("io.file.list")]
        [InlineData("io.file.load")]
        [InlineData("io.folder.exists")]
        [InlineData("io.folder.list")]
        public void SlotThatOnlyReadsCanStillBeWhitelisted(string slot)
        {
            var lambda = Common.Evaluate($@"
whitelist
   vocabulary
      {slot}:/etc/*
      return
   .lambda
      return:foo");

            Assert.Equal("foo", lambda.Children.First().Value);
        }

        /*
         * The file resolver treats '\' as a folder separator, so a pin granting one level of a folder must not grant
         * the levels below it through a backslash.
         */
        /*
         * A '.' or empty segment names no folder, so a wildcard segment cannot be used up by one to reach a file one
         * folder above what the pin allows.
         */
        [Theory]
        [InlineData("/modules/./public/x.md")]
        [InlineData("/modules//public/x.md")]
        [InlineData("/modules/.\\public/x.md")]
        public void DotOrEmptySegmentDoesNotFillAWildcard(string path)
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
whitelist
   vocabulary
      io.file.exists:/modules/*/public/*.md
   .lambda
      io.file.exists:{path}"));
        }

        [Fact]
        public void DotSegmentIsTheSameFolder()
        {
            var lambda = Common.Evaluate(@"
whitelist
   vocabulary
      io.file.exists:/modules/*/public/*.md
      return
   .lambda
      io.file.exists:/modules/foo/./public/x.md
      return:foo", new FileService { ExistsAction = path => true });
            Assert.Equal("foo", lambda.Children.First().Value);
        }

        [Fact]
        public void BackslashDoesNotReachBelowThePinnedFolder()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
whitelist
   vocabulary
      io.file.exists:/etc/*
   .lambda
      io.file.exists:/etc/foo\bar.txt"));
        }

        [Fact]
        public void BackslashIsMatchedAsASeparator()
        {
            var reached = false;
            var lambda = Common.Evaluate(@"
whitelist
   vocabulary
      io.file.exists:/etc/*
      return
   .lambda
      io.file.exists:/etc\bar.txt
      return:foo", new FileService { ExistsAction = path => { reached = true; return true; } });

            Assert.True(reached);
            Assert.Equal("foo", lambda.Children.First().Value);
        }
    }
}
