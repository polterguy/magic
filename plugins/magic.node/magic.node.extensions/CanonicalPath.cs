/*
 * Magic Cloud, copyright (c) 2026 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Collections.Generic;

namespace magic.node.extensions
{
    /// <summary>
    /// The one definition of what a path to a dynamic file means.
    /// </summary>
    public static class CanonicalPath
    {
        /// <summary>
        /// Returns the canonical form of a path relative to the dynamic files folder, being a leading slash,
        /// segments separated by a single slash, and a trailing slash only for a folder.
        ///
        /// Notice, a '\' separates folders the same way a '/' does, while empty and '.' segments mean
        /// nothing and are removed, and a '..' segment throws. Everything opening a file and everything
        /// checking a path uses this form, such that a check always sees the folders the file is opened from.
        /// </summary>
        /// <param name="path">Path to make canonical.</param>
        /// <returns>The canonical form of the path.</returns>
        public static string Of(string path)
        {
            var slashed = path.Replace('\\', '/');
            var segments = new List<string>();
            foreach (var idx in slashed.Split('/'))
            {
                if (idx == "..")
                    throw new HyperlambdaException("Path traversal attempt detected");
                if (idx.Length > 0 && idx != ".")
                    segments.Add(idx);
            }
            if (segments.Count == 0)
                return "/";
            return "/" + string.Join('/', segments) + (slashed.EndsWith('/') ? "/" : "");
        }
    }
}
