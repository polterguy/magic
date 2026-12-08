/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Text;
using magic.node;
using magic.signals.contracts;
using magic.lambda.crypto.lib.ec;

namespace magic.lambda.crypto.slots.ec
{
    /// <summary>
    /// [crypto.ec.decrypt] slot to decrypt some content previously encrypted with [crypto.ec.encrypt],
    /// using the private elliptic curve key.
    /// </summary>
    [Slot(
        Name = "crypto.ec.decrypt",
        Description = "Decrypts ECIES encrypted data",
        ValueKind = "ec-encrypted-package",
        ValueDescription = "Encrypted package to decrypt",
        ValueRequired = true,
        ValueMode = SlotValueMode.ValueOrExpression,
        ReturnsMode = SlotReturnsMode.Value,
        ReturnsKind = "text,binary-content",
        ReturnsDescription = "Resolves to the decrypted content as text or raw bytes when [raw] is true",
        SignatureType = typeof(global::magic.lambda.crypto.signatures.EcPrivateKeySignature))]
    public class Decrypt : ISlot
    {
        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler invoking slot.</param>
        /// <param name="input">Arguments to slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var arguments = Utilities.GetArguments(input, true, "private-key");
            var result = new Decrypter(arguments.Key).Decrypt(arguments.Message);
            input.Value = arguments.Raw ? (object)result : Encoding.UTF8.GetString(result);
        }
    }
}
