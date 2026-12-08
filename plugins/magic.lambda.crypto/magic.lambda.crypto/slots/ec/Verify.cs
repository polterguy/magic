/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.crypto.lib.ec;

namespace magic.lambda.crypto.slots.ec
{
    /// <summary>
    /// [crypto.ec.verify] slot to verify that some piece of text was cryptographically
    /// signed with a specific private elliptic curve key.
    /// </summary>
    [Slot(
        Name = "crypto.ec.verify",
        Description = "Verifies an ECDSA with SHA256 signature",
        ValueKind = "text,binary-content",
        ValueDescription = "Content to verify against the supplied signature",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ReturnsMode = SlotReturnsMode.None,
        SignatureType = typeof(global::magic.lambda.crypto.signatures.EcVerifySignature))]
    public class Verify : ISlot
    {
        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler invoking slot.</param>
        /// <param name="input">Arguments to slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var rawSignature = input.Children.FirstOrDefault(x => x.Name == "signature")?.GetEx<object>();
            var signature = rawSignature is string strSign ?
                Convert.FromBase64String(strSign) :
                rawSignature as byte[] ??
                throw new HyperlambdaException("[signature] must be a base64 encoded string or raw byte[] signature");
            var arguments = Utilities.GetArguments(input, false, "public-key");
            input.Value = null;
            new Verifier(arguments.Key).Verify(arguments.Message, signature);
        }
    }
}
