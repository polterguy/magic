/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Collections.Generic;
using Xunit;
using magic.lambda.io.tests.helpers;

namespace magic.lambda.io.tests
{
    /*
     * [execute-file] unwraps its own arguments before reading its filename, so a filename expression pointing
     * through those arguments used to resolve to one file when the pin was verified, and to another when the
     * file was loaded, which then ran without any whitelist.
     */
    public class ExecuteFilePinTests
    {
        [Fact]
        public void ArgumentsUnwrappingCannotChangeTheFileThatRuns_Iterator()
        {
            var loaded = Run(@"
whitelist
   vocabulary
      execute-file:/modules/ok/public.hl
   .lambda
      .evil
         x:/modules/anything/admin-only.hl
      execute-file:x:*/a/0/-
         a:x:@.evil/*
            x:/modules/ok/public.hl");

            Assert.Equal(["/modules/ok/public.hl"], loaded);
        }

        [Fact]
        public void ArgumentsUnwrappingCannotChangeTheFileThatRuns_Chain()
        {
            var loaded = Run(@"
whitelist
   vocabulary
      execute-file:/modules/foo/*.hl
   .lambda
      .p:/modules/foo/ok.hl
      .e:x:@.p
      .p:/modules/bar/evil.hl
      execute-file:x:../**/a
         a:x:@.e");

            Assert.Equal(["/modules/foo/ok.hl"], loaded);
        }

        static List<string> Run(string hl)
        {
            var loaded = new List<string>();
            Common.Evaluate(hl, new FileService
            {
                LoadAction = path =>
                {
                    loaded.Add(path.Substring(path.IndexOf("/modules/")));
                    return "return:ok";
                },
            });
            return loaded;
        }
    }
}
