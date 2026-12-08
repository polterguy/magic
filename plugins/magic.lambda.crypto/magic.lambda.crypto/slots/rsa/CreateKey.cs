/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.crypto.lib.rsa;

namespace magic.lambda.crypto.slots.rsa
{
    /// <summary>
    /// [crypto.rsa.create-key] slot to create an RSA keypair and return as DER encoded.
    /// </summary>
    [Slot(
        Name = "crypto.rsa.create-key",
        Description = "Generates a fresh RSA key pair; returns the public key and private key as separate child nodes for storage or distribution",
        ReturnsMode = SlotReturnsMode.Lambda,
        ReturnsKind = "rsa-key-pair,lambda-tree",
        ReturnsDescription = "Resolves to the generated RSA key pair as child nodes",
        SignatureType = typeof(global::magic.lambda.crypto.signatures.RsaCreateKeySignature))]
    public class CreateKey : ISlot
    {
        /// <summary>
        /// Implementation of slot.
        /// </summary>
        /// <param name="signaler">Signaler invoking slot.</param>
        /// <param name="input">Arguments to slot.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            // Retrieving arguments.
            var arguments = GetArguments(input);

            // Generating key pair.
            var generator = new KeyGenerator(arguments.Seed);
            Utilities.AddKeyPair(input, generator.Generate(arguments.Strength), arguments.Raw);
        }

        #region [ -- Private helper methods -- ]

        static (int Strength, byte[] Seed, bool Raw) GetArguments(Node input)
        {
            var strength = input.Children.FirstOrDefault(x => x.Name == "strength")?.GetEx<int>() ?? 2048;

            /*
             * RSA key generation cost grows super-linearly with modulus size, and the work
             * is synchronous and uncancellable - an unbounded [strength] is therefore a
             * CPU-exhaustion DoS vector, so the caller is confined to a sane range.
             */
            if (strength < 1024 || strength > 4096)
                throw new HyperlambdaException("RSA [strength] must be between 1024 and 4096");

            var seed = Utilities.GetSeed(input);

            var raw = input.Children.FirstOrDefault(x => x.Name == "raw")?.GetEx<bool>() ?? false;

            input.Clear();
            return (strength, seed, raw);
        }

        #endregion
    }
}
