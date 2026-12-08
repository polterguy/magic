/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using magic.node;
using magic.signals.contracts;
using magic.lambda.crypto.lib.ec;

namespace magic.lambda.crypto.slots.ec
{
    /// <summary>
    /// [crypto.ec.sign] slot to cryptographically sign some piece of data with some
    /// private elliptic curve key using ECDSA.
    /// </summary>
    [Slot(
        Name = "crypto.ec.sign",
        Description = "Signs data using ECDSA with SHA256",
        ValueKind = "text,binary-content",
        ValueDescription = "Content to sign",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "ec-signature,fingerprint-source",
        ReturnsDescription = "Resolves to the DER encoded signature as base64 text or raw bytes when [raw] is true",
        SignatureType = typeof(global::magic.lambda.crypto.signatures.EcPrivateKeySignature))]
    public class Sign : ISlot
    {
        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler invoking slot.</param>
        /// <param name="input">Arguments to slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var arguments = Utilities.GetArguments(input, false, "private-key");
            var signature = new Signer(arguments.Key).Sign(arguments.Message);
            input.Value = arguments.Raw ? (object)signature : Convert.ToBase64String(signature);
        }
    }
}
