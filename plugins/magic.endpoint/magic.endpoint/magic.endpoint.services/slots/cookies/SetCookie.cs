/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Collections.Generic;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.endpoint.contracts.poco;

namespace magic.endpoint.services.slots.cookies
{
    /// <summary>
    /// [response.cookies.set] slot for creating and returning a cookie to the client.
    /// </summary>
    [Slot(
        Name = "response.cookies.set",
        Description = "Sets a response cookie",
        ValueKind = "cookie-name",
        ValueDescription = "Cookie name to set",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ValueExpressionResolution = SlotValueExpressionResolution.SingleNode,
        ReturnsMode = SlotReturnsMode.None,
        SignatureType = typeof(global::magic.endpoint.services.signatures.ResponseCookieSetSignature))]
    public class SetCookie : ISlot
    {
        /// <summary>
        /// Implementation of your slot.
        /// </summary>
        /// <param name="signaler">Signaler used to raise signal.</param>
        /// <param name="input">Arguments to your slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var name = input.GetEx<string>();

            /*
             * The [ticket] cookie is what the backend authenticates requests with, so sandboxed code setting it
             * would sign our visitors in as somebody else.
             */
            if (signaler.Peek<List<Node>>("whitelist") != null &&
                "ticket".Equals(name?.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new HyperlambdaException("Sandboxed code is not allowed to set the ticket cookie");

            signaler
                .Peek<MagicResponse>("http.response")
                .Cookies
                .Add(new MagicCookie
                {
                    Name = name,
                    Value = input.Children.FirstOrDefault(x => x.Name == "value")?.GetEx<string>() ??
                        throw new HyperlambdaException("No [value] provided to [response.cookies.set]"),
                    Expires = input.Children.FirstOrDefault(x => x.Name == "expires")?.GetEx<DateTime>(),
                    HttpOnly = input.Children.FirstOrDefault(x => x.Name == "http-only")?.GetEx<bool>() ?? false,
                    Secure = input.Children.FirstOrDefault(x => x.Name == "secure")?.GetEx<bool>() ?? false,
                    Domain = input.Children.FirstOrDefault(x => x.Name == "domain")?.GetEx<string>(),
                    Path = input.Children.FirstOrDefault(x => x.Name == "path")?.GetEx<string>(),
                    SameSite = input.Children.FirstOrDefault(x => x.Name == "same-site")?.GetEx<string>(),
                });
        }
    }
}
