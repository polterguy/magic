/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using Xunit;
using magic.node.extensions;
using magic.lambda.io.tests.helpers;

namespace magic.lambda.io.tests
{
    /*
     * The slots whose argument is their security boundary declare PinRequired, so a [whitelist] vocabulary
     * entry for one of them must carry a concrete pin. The whitelist refuses the vocabulary as a whole when
     * it does not, before anything inside it can run.
     */
    public class PinRequiredTests
    {
        [Theory]
        [InlineData("load-file")]
        [InlineData("io.file.load")]
        [InlineData("io.file.load.binary")]
        [InlineData("io.file.load-recursively")]
        [InlineData("io.stream.open-file")]
        [InlineData("io.file.exists")]
        [InlineData("io.file.list")]
        [InlineData("io.file.list-recursively")]
        [InlineData("io.file.search")]
        [InlineData("io.folder.exists")]
        [InlineData("io.folder.list")]
        [InlineData("io.folder.list-recursively")]
        public void EntryWithoutPinIsRefusedWhenWhitelistIsCreated(string slot)
        {
            var exception = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
whitelist
   vocabulary
      {slot}
   .lambda
      {slot}:/etc/foo.txt"));

            Assert.Equal($"[{slot}] must be pinned to a value inside a [whitelist]", exception.Message);
        }

        [Theory]
        [InlineData("load-file")]
        [InlineData("io.file.load")]
        [InlineData("io.file.load.binary")]
        [InlineData("io.file.load-recursively")]
        [InlineData("io.stream.open-file")]
        [InlineData("io.file.exists")]
        [InlineData("io.file.list")]
        [InlineData("io.file.list-recursively")]
        [InlineData("io.file.search")]
        [InlineData("io.folder.exists")]
        [InlineData("io.folder.list")]
        [InlineData("io.folder.list-recursively")]
        public void WildcardOnlyPinIsRefusedWhenWhitelistIsCreated(string slot)
        {
            var exception = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
whitelist
   vocabulary
      {slot}:*
   .lambda
      {slot}:/etc/foo.txt"));

            Assert.Equal($"[{slot}] must be pinned to a value inside a [whitelist]", exception.Message);
        }
    }
}
