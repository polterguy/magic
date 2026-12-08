/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.auth.helpers;
using magic.lambda.auth.contracts;

namespace magic.lambda.auth
{
    /// <summary>
    /// [auth.ticket.create] slot for creating a new JWT token.
    /// </summary>
    [Slot(
        Name = "auth.ticket.create",
        Whitelistable = false,
        Description = "Issues a signed JWT carrying the supplied username, roles, and claims; typically returned after a successful login",
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "jwt,text",
        ReturnsDescription = "Resolves to the created JWT ticket string",
        SignatureType = typeof(global::magic.lambda.auth.signatures.CreateTicketSignature))]
    public class CreateTicket : ISlot
    {
        readonly IAuthSettings _settings;

        /// <summary>
        /// Creates a new instance of the class.
        /// </summary>
        /// <param name="settings">Settings for auth.</param>
        public CreateTicket(IAuthSettings settings)
        {
            _settings = settings;
        }

        /// <summary>
        /// Implementation for the slots.
        /// </summary>
        /// <param name="signaler">Signaler used to raise the signal.</param>
        /// <param name="input">Arguments to your signal.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var username = input.Children.FirstOrDefault(x => x.Name == "username")?.GetEx<string>()
                ?? throw new HyperlambdaException("No [username] supplied to [auth.ticket.create]");
            var roles = input.Children
                .FirstOrDefault(x => x.Name == "roles")?
                .Children
                .Select(x => x.GetEx<string>())
                .ToArray();
            var claims = input.Children
                .FirstOrDefault(x => x.Name == "claims")?
                .Children
                .Select(x => (x.Name, x.GetEx<string>()))
                .ToArray();
            var expires = input.Children.FirstOrDefault(x => x.Name == "expires")?.GetEx<DateTime?>();
            if (!expires.HasValue)
            {
                var duration = input.Children.FirstOrDefault(x => x.Name == "duration")?.GetEx<long>();
                if (duration != null)
                    expires = DateTime.UtcNow.AddMinutes(duration.Value);
            }

            // Notice, if caller supplies a private key we sign with RS256 or ES256/ES384/ES512 depending upon the key, otherwise with HS256 using the auth secret.
            var privateKey = AuthSigningKeys.GetKeyArgument(input, "private-key");

            input.Clear();
            input.Value = TicketFactory.CreateTicket(
                _settings,
                new Ticket(username, roles, claims, expires),
                privateKey);
        }
    }
}
