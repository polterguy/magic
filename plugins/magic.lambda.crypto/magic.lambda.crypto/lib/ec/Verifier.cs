/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using magic.node.extensions;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Crypto.Parameters;

namespace magic.lambda.crypto.lib.ec
{
    /// <summary>
    /// Helper class to verify an ECDSA with SHA256 signature.
    /// </summary>
    public class Verifier
    {
        readonly ECPublicKeyParameters _publicKey;

        /// <summary>
        /// Creates a new instance of your type
        /// </summary>
        /// <param name="publicKey">DER encoded elliptic curve public key to verify signature with</param>
        public Verifier(byte[] publicKey)
        {
            _publicKey = Keys.Public(publicKey);
        }

        /// <summary>
        /// Verifies a signature towards a public key, throwing an exception if it does not match.
        /// </summary>
        /// <param name="message">Message to verify</param>
        /// <param name="signature">DER encoded signature that was generated from message</param>
        public void Verify(byte[] message, byte[] signature)
        {
            var signer = new DsaDigestSigner(new ECDsaSigner(), new Sha256Digest());
            signer.Init(false, _publicKey);
            signer.BlockUpdate(message, 0, message.Length);
            if (!signer.VerifySignature(signature))
                throw new HyperlambdaException("Signature mismatch");
        }
    }
}
