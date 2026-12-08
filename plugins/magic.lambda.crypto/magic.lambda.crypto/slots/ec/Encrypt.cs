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
    /// [crypto.ec.encrypt] slot to encrypt some content for an elliptic curve public key using ECIES,
    /// such that it can only be decrypted with its private key.
    /// </summary>
    [Slot(
        Name = "crypto.ec.encrypt",
        Description = "Encrypts data for an elliptic curve public key using ECIES (ECDH, HKDF-SHA256 and AES-GCM)",
        ValueKind = "text,binary-content",
        ValueDescription = "Content to encrypt",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "ec-encrypted-package,fingerprint-source",
        ReturnsDescription = "Resolves to the encrypted package as base64 text or raw bytes when [raw] is true",
        SignatureType = typeof(global::magic.lambda.crypto.signatures.EcPublicKeySignature))]
    public class Encrypt : ISlot
    {
        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler invoking slot.</param>
        /// <param name="input">Arguments to slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var arguments = Utilities.GetArguments(input, false, "public-key");
            var result = new Encrypter(arguments.Key).Encrypt(arguments.Message);
            input.Value = arguments.Raw ? (object)result : Convert.ToBase64String(result);
        }
    }
}
