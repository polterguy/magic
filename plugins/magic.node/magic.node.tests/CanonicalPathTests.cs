/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using Xunit;
using magic.node.extensions;

namespace magic.node.tests
{
    /*
     * The one definition of a path, shared by the code opening files and the code checking paths, such that
     * every spelling of a path is seen as the same folders by both.
     */
    public class CanonicalPathTests
    {
        [Theory]
        [InlineData("/etc/foo.md", "/etc/foo.md")]
        [InlineData("etc/foo.md", "/etc/foo.md")]
        [InlineData("/etc\\foo.md", "/etc/foo.md")]
        [InlineData("/etc//foo.md", "/etc/foo.md")]
        [InlineData("/etc/./foo.md", "/etc/foo.md")]
        [InlineData("/./etc/foo.md", "/etc/foo.md")]
        [InlineData("/etc/", "/etc/")]
        [InlineData("/etc\\", "/etc/")]
        [InlineData("/etc/./", "/etc/")]
        [InlineData("/", "/")]
        [InlineData("", "/")]
        [InlineData("/./", "/")]
        public void SpellingsOfOnePathAreTheSamePath(string path, string canonical)
        {
            Assert.Equal(canonical, CanonicalPath.Of(path));
        }

        [Theory]
        [InlineData("/etc/../config/appsettings.json")]
        [InlineData("/etc\\..\\config")]
        [InlineData("..")]
        [InlineData("/etc/..")]
        public void ParentSegmentThrows(string path)
        {
            Assert.Throws<HyperlambdaException>(() => CanonicalPath.Of(path));
        }
    }
}
