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
        /// <summary>
        /// Implementation of your slot.
        /// </summary>
        /// <param name="signaler">Signaler used to raise signal.</param>
        /// <param name="input">Arguments to your slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var response = signaler.Peek<MagicResponse>("http.response");

            // Sandboxed code might be supplied by anyone, and must not decide that its result is HTML executing in our origin.
            var sandboxed = signaler.Peek<List<Node>>("whitelist") != null;
            foreach (var idx in input.Children)
            {
                if (sandboxed && idx.Name.Trim().Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                    throw new HyperlambdaException("Sandboxed code is not allowed to set the Content-Type header");
                response.Headers[idx.Name] = idx.GetEx<string>();
            }
        }
    }
}
