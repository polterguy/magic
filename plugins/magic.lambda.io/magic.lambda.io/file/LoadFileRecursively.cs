/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using magic.node;
using magic.node.contracts;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.io.helpers;

namespace magic.lambda.io.file
{
    /// <summary>
    /// [io.file.load-recursively] slot for loading a file on your server.
    /// </summary>
    [Slot(
        Name = "io.file.load-recursively",
        PinRequired = true,
        Description = "Loads files recursively from the specified folder",
        ValueKind = "folder-path",
        ValueDescription = "Folder path to load from",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.Lambda,
        ReturnsKind = "loaded-file-list,node-list",
        ReturnsElementKind = "loaded-file,lambda-tree",
        ReturnsDescription = "Returns one unnamed child node per loaded file; each entry has a [name] child (relative file path) and a [content] child (file content as string)",
        SignatureType = typeof(global::magic.lambda.io.signatures.LoadFilesRecursivelySignature))]
    public class LoadFileRecursively : ISlotAsync, IWhitelistComparer
    {

        /// <inheritdoc />
        public Func<string, string, bool> Comparer => Utilities.MatchesFolder;
        readonly IRootResolver _rootResolver;
        readonly IFileService _service;

        /// <summary>
        /// Constructs a new instance of your type.
        /// </summary>
        /// <param name="rootResolver">Instance used to resolve the root folder of your app.</param>
        /// <param name="service">Underlaying file service implementation.</param>
        public LoadFileRecursively(IRootResolver rootResolver, IFileService service)
        {
            _rootResolver = rootResolver;
            _service = service;
        }

        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler used to raise the signal.</param>
        /// <param name="input">Arguments to slot.</param>
        /// <returns>An awaitable task.</returns>
        public async Task SignalAsync(ISignaler signaler, Node input)
        {
            var folder = _rootResolver.AbsolutePath(input.GetEx<string>());
            Utilities.EnsureNotRestricted(signaler, _rootResolver, input.Name, folder);
            input.Clear();
            foreach (var idx in (await _service.LoadAllAsync(folder, null)).Where(x => !Utilities.IsRestricted(signaler, _rootResolver, x.Filename)))
            {
                var idxNode = new Node(".");
                idxNode.Add(new Node("name", _rootResolver.RelativePath(idx.Filename)));
                idxNode.Add(new Node("content", Encoding.UTF8.GetString(idx.Content)));
                input.Add(idxNode);
            }
            input.Value = null;
        }
    }
}
