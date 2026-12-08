/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.crypto.lib.ec;

namespace magic.lambda.crypto.slots.ec
{
    /// <summary>
    /// [crypto.ec.create-key] slot to create an elliptic curve keypair and return as DER encoded.
    /// </summary>
    [Slot(
        Name = "crypto.ec.create-key",
        Description = "Generates a fresh elliptic curve key pair; returns the public key and private key as separate child nodes for storage or distribution",
        ReturnsMode = SlotReturnsMode.Lambda,
        ReturnsKind = "ec-key-pair,lambda-tree",
        ReturnsDescription = "Resolves to the generated elliptic curve key pair as child nodes",
        SignatureType = typeof(global::magic.lambda.crypto.signatures.EcCreateKeySignature))]
    public class CreateKey : ISlot
    {
        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler invoking slot.</param>
        /// <param name="input">Arguments to slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            var curve = input.Children.FirstOrDefault(x => x.Name == "curve")?.GetEx<string>() ?? "P-256";
            var seed = Utilities.GetSeed(input);
            var raw = input.Children.FirstOrDefault(x => x.Name == "raw")?.GetEx<bool>() ?? false;
            input.Clear();

            var generator = new KeyGenerator(seed);
            Utilities.AddKeyPair(input, generator.Generate(curve), raw);
        }
    }
}
