/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Xunit;
using magic.node.extensions;
using magic.lambda.io.tests.helpers;

namespace magic.lambda.io.tests
{
    /*
     * A file run with [io.file.execute] or [execute-file] runs with the whitelist cleared, using arguments its
     * caller chooses. A shipped helper such as /system/misc/workflows/http-get.hl reads any configuration key it
     * is given and sends the value to any URL it is given, so a sandbox granted it, even by its exact path, could
     * read the key tickets are signed with. Hence a sandbox only executes files inside /modules/ and /etc/.
     */
    public class ExecuteFileFolderTests
    {
        [Theory]
        [InlineData("io.file.execute", "/system/misc/workflows/http-get.hl")]
        [InlineData("execute-file", "/system/misc/workflows/http-get.hl")]
        [InlineData("io.file.execute", "/system/misc/workflows/*.hl")]
        [InlineData("execute-file", "/system/misc/workflows/*.hl")]
        [InlineData("io.file.execute", "/*/*/*/*.hl")]
        [InlineData("execute-file", "/*/*/*/*.hl")]
        [InlineData("io.file.execute", "/misc/workflows/*.hl")]
        public async Task SandboxCannotExecuteFileOutsideModulesAndEtc(string slot, string pin)
        {
            var file = pin.StartsWith("/misc/") ? "/misc/workflows/config.hl" : "/system/misc/workflows/http-get.hl";
            var loaded = new List<string>();
            var exception = await Assert.ThrowsAsync<HyperlambdaException>(() => Common.EvaluateAsync($@"
whitelist
   vocabulary
      {slot}:""{pin}""
   .lambda
      {slot}:{file}", Files(loaded)));

            Assert.Equal($"Slot [{slot}] can only execute files inside /modules/ or /etc/ in current scope", exception.Message);
            Assert.Empty(loaded);
        }

        [Theory]
        [InlineData("io.file.execute", "/modules/foo/*.hl", "/modules/foo/bar.hl")]
        [InlineData("execute-file", "/modules/foo/bar.hl", "/modules/foo/bar.hl")]
        [InlineData("io.file.execute", "/etc/foo/bar.hl", "/etc/foo/bar.hl")]
        public async Task SandboxExecutesFileInsideModulesAndEtc(string slot, string pin, string file)
        {
            var loaded = new List<string>();
            var lambda = await Common.EvaluateAsync($@"
whitelist
   vocabulary
      {slot}:""{pin}""
      return
   .lambda
      {slot}:{file}
      return:x:-", Files(loaded));

            Assert.Single(loaded);
            Assert.EndsWith(file.TrimStart('/'), loaded[0]);
            Assert.Equal("ok", lambda.Children.First().Value);
        }

        [Fact]
        public async Task TrustedCodeStillExecutesSystemFiles()
        {
            var loaded = new List<string>();
            var lambda = await Common.EvaluateAsync(@"
io.file.execute:/system/misc/workflows/http-get.hl", Files(loaded));

            Assert.Single(loaded);
            Assert.Equal("ok", lambda.Children.First().Value);
        }

        static FileService Files(List<string> loaded)
        {
            return new FileService
            {
                LoadAction = path =>
                {
                    loaded.Add(path);
                    return "return:ok";
                },
            };
        }
    }
}
