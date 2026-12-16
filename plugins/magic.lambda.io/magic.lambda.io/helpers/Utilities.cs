/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using magic.node;
using magic.node.contracts;
using magic.node.extensions;
using magic.signals.contracts;

namespace magic.lambda.io.helpers
{
    internal static class Utilities
    {
        /*
         * Verifies the vocabulary in scope allows this slot to touch the specified path.
         *
         * Notice, the signaler only ever sees a slot's VALUE, so a path carried anywhere else - the
         * destination of a copy, an entry written by an unzip - has to be verified here, using the
         * same comparison the slot publishes through IWhitelistComparer.
         */
        internal static void VerifyPath(ISignaler signaler, Node input, string path, Func<string, string, bool> comparer)
        {
            var whitelist = signaler.Peek<List<Node>>("whitelist");
            if (whitelist == null)
                return;

            if (!whitelist.Any(x => x.Name == input.Name && (x.Value == null || comparer(x.Get<string>(), path))))
                throw new HyperlambdaException($"Slot [{input.Name}] is not allowed to access '{path}' in current scope");
        }

        /*
         * The folders a [whitelist] can never read, since both carry secrets: the configuration
         * folder holds the server's secrets, such as the key tickets are signed with, and the
         * data folder holds the raw database files, including the user database with its
         * credential hashes. Code inside a [whitelist] can never read either, however its
         * vocabulary is pinned, while the code that runs without one, which is trusted, still can.
         */
        static readonly string[] RestrictedFolders = { "config", "data" };

        /*
         * Whether a path is a restricted folder or inside one, which only ever matters inside a [whitelist].
         *
         * Notice, the path is resolved first, since '/./config/x' and '/Config/x' name the same file as '/config/x'.
         */
        internal static bool IsRestricted(ISignaler signaler, IRootResolver rootResolver, string path)
        {
            // No signaler means no scope, which is how a slot is invoked directly by a test.
            if (signaler?.Peek<List<Node>>("whitelist") == null)
                return false;

            var resolved = Path.GetFullPath(path);
            foreach (var idx in RestrictedFolders)
            {
                var folder = Path.GetFullPath(rootResolver.DynamicFiles + idx);
                if (resolved.Equals(folder, StringComparison.OrdinalIgnoreCase) ||
                    resolved.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /*
         * Throws if a [whitelist] is in scope and the path is a restricted folder or inside one.
         */
        internal static void EnsureNotRestricted(ISignaler signaler, IRootResolver rootResolver, string slot, string path)
        {
            if (IsRestricted(signaler, rootResolver, path))
                throw new HyperlambdaException($"Slot [{slot}] is not allowed to read restricted folders in current scope");
        }

        /*
         * The folders a [whitelist] can execute files from.
         *
         * A file run with [io.file.execute] or [execute-file] runs with the whitelist cleared, and its [.arguments]
         * come from its caller, so the caller borrows everything the file can do, with values the caller chooses.
         * The platform's own files, such as the workflow helpers in /system/ and /misc/, take configuration keys,
         * URLs and connection strings as arguments, since they were written for trusted callers. Hence a sandbox can
         * only ever execute the operator's own files, being modules and files in /etc/, however its vocabulary is
         * pinned, while code running without a whitelist, which is trusted, still executes any file.
         */
        static readonly string[] ExecutableFolders = { "modules", "etc" };

        /*
         * Throws if a [whitelist] is in scope and the path is outside the folders a sandbox can execute files from.
         *
         * Notice, the path is resolved first, since '/modules/x/../../system/y.hl' names a file in /system/. The
         * comparison is case sensitive, which can only refuse a file, never let one through.
         */
        internal static void EnsureExecutable(ISignaler signaler, IRootResolver rootResolver, string slot, string path)
        {
            // No signaler means no scope, which is how a slot is invoked directly by a test.
            if (signaler?.Peek<List<Node>>("whitelist") == null)
                return;

            var resolved = Path.GetFullPath(path);
            if (ExecutableFolders.Any(x => resolved.StartsWith(Path.GetFullPath(rootResolver.DynamicFiles + x) + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
                return;

            throw new HyperlambdaException($"Slot [{slot}] can only execute files inside /modules/ or /etc/ in current scope");
        }

        /*
         * Compares a whitelist vocabulary pin to a FILENAME, such as "/etc/*" or "/etc/*.md".
         */
        internal static bool MatchesFile(string pattern, string filename)
        {
            return Matches(pattern, filename, isFolder: false);
        }

        /*
         * Compares a whitelist vocabulary pin to a FOLDER, being a wildcard segment followed by
         * the trailing slash every folder carries by convention.
         *
         * Notice, a folder has no extension, hence an extension wildcard is refused here even
         * though the same wildcard is legal as a filename.
         */
        internal static bool MatchesFolder(string pattern, string folder)
        {
            return Matches(pattern, folder, isFolder: true);
        }

        #region [ -- Private helper methods -- ]

        /*
         * Compares a pin to a path, segment by segment, which confines a wildcard to the segment it
         * occurs in exactly the way it is confined in a shell.
         *
         * Notice, every segment except the filename names a FOLDER, where the only legal wildcard is
         * "*" matching one level. Only the filename also accepts an extension, since an extension
         * on a folder segment is not something a folder can mean.
         */
        static bool Matches(string pattern, string path, bool isFolder)
        {
            /*
             * Comparing the canonical form of both, being the form the file is opened from, such that the pin
             * sees exactly the folders of the file that is eventually opened.
             */
            var patternSegments = CanonicalPath.Of(pattern).Split('/');
            var pathSegments = CanonicalPath.Of(path).Split('/');
            if (patternSegments.Length != pathSegments.Length)
                return false;

            // A folder ends with a slash, hence has no filename segment at all.
            var filename = isFolder ? -1 : patternSegments.Length - 1;

            return patternSegments
                .Select((x, i) => MatchesSegment(x, pathSegments[i], i == filename))
                .All(x => x);
        }

        /*
         * Compares one segment to one pattern segment.
         */
        static bool MatchesSegment(string pattern, string segment, bool isFilename)
        {
            // A literal segment.
            if (!pattern.Contains('*'))
                return pattern == segment;

            // The entire segment, legal for a folder and a filename alike.
            if (pattern == "*")
                return true;

            // An extension, legal only as the filename.
            if (!isFilename || !pattern.StartsWith('*') || pattern.LastIndexOf('*') != 0)
                throw new HyperlambdaException($"'{pattern}' is not a legal segment in a vocabulary path, a wildcard is either an entire segment such as '*', or a filename extension such as '*.md'");

            return segment.EndsWith(pattern.Substring(1), StringComparison.Ordinal);
        }

        /*
         * Commonalities between copy and move slots for both files and folders.
         */
        internal static async Task CopyMoveHelperAsync(
            ISignaler signaler,
            IRootResolver rootResolver,
            Node input,
            IIOService service,
            bool copy,
            bool isFolder)
        {
            // Sanity checking arguments.
            SanityCheckArguments(input);

            /*
             * Retrieving source before evaluating children, since this is the value the whitelist
             * approved, and no child should be able to change it afterwards.
             */
            var src = input.GetEx<string>();

            // Evaluating children, to make sure any signals wanting to retrieve our destination is evaluated.
            await signaler.SignalAsync("eval", input, skipWhitelist: true);

            // Retrieving source and destination path.
            var (Source, Destination) = GetCopyMovePaths(signaler, input, src, rootResolver, isFolder);

            // Checking if IO object exists, at which point we delete it.
            if (await service.ExistsAsync(Destination))
                await service.DeleteAsync(Destination);


            // Copying or moving file depending upon caller's needs.
            if (copy)
                await service.CopyAsync(
                    Source,
                    Destination);
            else
                await service.MoveAsync(
                    Source,
                    Destination);
        }

        /*
         * Sanity checks arguments for copy and move file/folder.
         */
        static void SanityCheckArguments(Node input)
        {
            if (!input.Children.Any())
                throw new HyperlambdaException("No destination provided to [io.file.copy]");
        }

        /*
         * Retrieves source and destination path for copy/move file/folder.
         */
        static (string Source, string Destination) GetCopyMovePaths(
            ISignaler signaler,
            Node input,
            string src,
            IRootResolver rootResolver,
            bool isFolder)
        {
            // Retrieving destination path as specified by caller, the source was retrieved before children were evaluated.
            var dest = input.Children.First().GetEx<string>();

            // Normalising paths for folders.
            if (isFolder)
            {
                // Folders.
                if (!src.EndsWith('/'))
                    src += "/";
                if (!dest.EndsWith('/'))
                    dest += "/";
            }
            else
            {
                // Notice, we default the filename of destination to source's filename unless explicitly specified by caller.
                if (dest.EndsWith("/", StringComparison.InvariantCultureIgnoreCase))
                    dest += Path.GetFileName(src);
            }

            // Notice, the destination is verified too, since a copy writes to it.
            VerifyPath(signaler, input, dest, isFolder ? MatchesFolder : MatchesFile);

            // Transforming relative paths to absolute paths.
            var source = rootResolver.AbsolutePath(src);
            var destination = rootResolver.AbsolutePath(dest);

            // Sanity checking arguments.
            if (source == destination)
                throw new HyperlambdaException($"You cannot [{input.Name}] a file using the same source and destination path");

            // Returning arguments to caller.
            return (source, destination);
        }

        #endregion
    }
}
