/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Crypto.Parameters;

namespace magic.lambda.crypto.lib.ec
{
    /// <summary>
    /// Helper class to cryptographically sign a message using ECDSA with SHA256.
    /// </summary>
    public class Signer
    {
        readonly ECPrivateKeyParameters _privateKey;

        /// <summary>
        /// Creates a new instance of the signer.
        /// </summary>
        /// <param name="privateKey">DER encoded elliptic curve private key to sign with</param>
        public Signer(byte[] privateKey)
        {
            _privateKey = Keys.Private(privateKey);
        }

        /// <summary>
        /// Cryptographically signs the specified message.
        /// </summary>
        /// <param name="message">Message you want to sign</param>
        /// <returns>DER encoded ECDSA signature</returns>
        public byte[] Sign(byte[] message)
        {
            // Deterministic nonce according to RFC 6979, since a repeated nonce leaks the private key.
            var signer = new DsaDigestSigner(new ECDsaSigner(new HMacDsaKCalculator(new Sha256Digest())), new Sha256Digest());
            signer.Init(true, _privateKey);
            signer.BlockUpdate(message, 0, message.Length);
            return signer.GenerateSignature();
        }
    }
}
