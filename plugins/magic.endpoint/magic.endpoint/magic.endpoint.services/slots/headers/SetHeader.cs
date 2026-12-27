/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Collections.Generic;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.endpoint.contracts.poco;

namespace magic.endpoint.services.slots.headers
{
    /// <summary>
    /// [response.headers.set] slot for adding a Response HTTP header that will be
    /// returned back to the client as an HTTP header.
    /// </summary>
    [Slot(
        Name = "response.headers.set",
        Description = "Sets one or more response headers from key/value child nodes",
        ReturnsMode = SlotReturnsMode.None,
        SignatureType = typeof(global::magic.endpoint.services.signatures.ResponseHeadersSetSignature))]
    public class SetHeader : ISlot
    {
        // Headers code inside a [whitelist] can set.
        static readonly HashSet<string> _sandboxHeaders = new(StringComparer.OrdinalIgnoreCase)
        {
            "Cache-Control",
            "Content-Disposition",
            "Content-Language",
            "ETag",
            "Expires",
            "Last-Modified",
            "Retry-After",
        };

        /// <summary>
        /// Implementation of your slot.
        /// </summary>
        /// <param name="signaler">Signaler used to raise signal.</param>
        /// <param name="input">Arguments to your slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var response = signaler.Peek<MagicResponse>("http.response");

            /*
             * Sandboxed code might be supplied by anyone, and a header can do far more than describe the response. It can turn
             * the result into HTML executing in our origin, have browsers report every failed request of our visitors to
             * somebody else, or sign them out. So only headers that say something about this one response are allowed.
             */
            var sandboxed = signaler.Peek<List<Node>>("whitelist") != null;
            foreach (var idx in input.Children)
            {
                if (sandboxed && !_sandboxHeaders.Contains(idx.Name))
                    throw new HyperlambdaException($"Sandboxed code is not allowed to set the {idx.Name} header");
                response.Headers[idx.Name] = idx.GetEx<string>();
            }
        }
    }
}
