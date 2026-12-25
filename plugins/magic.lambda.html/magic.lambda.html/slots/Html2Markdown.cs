/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.html.slots.helpers;

namespace magic.lambda.html.slots
{
    /// <summary>
    /// [html2markdown] slot for transforming a piece of HTML to Markdown.
    /// </summary>
    [Slot(
        Name = "html2markdown",
        Description = "Transforms HTML into Markdown",
        ValueKind = "html",
        ValueDescription = "HTML markup to transform",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "markdown,text",
        ReturnsDescription = "Resolves to the generated Markdown",
        SignatureType = typeof(global::magic.lambda.html.signatures.Html2MarkdownSignature))]
    public class Html2Markdown : ISlot
    {
        /*
         * Every brace standing next to another one of its kind, which is what [strings.mixin] reads as code. Each brace is
         * matched on its own, since escaping pairs leaves two in a row whenever their number is odd.
         */
        static readonly Regex _adjacentBraces = new Regex(@"(?<=\{)\{|\{(?=\{)|(?<=\})\}|\}(?=\})", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

        /// <summary>
        /// Slot implementation.
        /// </summary>
        /// <param name="signaler">Signaler that raised signal.</param>
        /// <param name="input">Arguments to slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            // Getting HTML.
            var html = input.GetEx<string>();

            // Loading HTML document.
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            HtmlDepth.Ensure(doc.DocumentNode);

            // Figuring out document URL.
            var url = input.Children.FirstOrDefault(x => x.Name == "url")?.GetEx<string>();

            // Figuring out settings we should apply.
            var images = input.Children.FirstOrDefault(x => x.Name == "images")?.GetEx<bool>() ?? true;
            var code = input.Children.FirstOrDefault(x => x.Name == "code")?.GetEx<bool>() ?? true;
            var lists = input.Children.FirstOrDefault(x => x.Name == "lists")?.GetEx<bool>() ?? true;

            // House cleaning.
            input.Clear();

            // Parsing document creating our Markdown.
            var parser = new Html2MarkdownParser(
                doc,
                url,
                input,
                images,
                code,
                lists);

            // Returning result to caller.
            var markdown = parser.Markdown();
            input.Value = markdown == null ? null : _adjacentBraces.Replace(markdown, "\\$0");
        }
    }
}
