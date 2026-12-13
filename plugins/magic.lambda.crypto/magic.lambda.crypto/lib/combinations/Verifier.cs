/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.IO;
using System.Text;
using magic.node.extensions;
using Util = magic.lambda.crypto.lib.utilities;

namespace magic.lambda.crypto.lib.combinations
{
    /// <summary>
    /// Helper class to verify the signature of a message that was previously signed
    /// using the Signer equivalent.
    /// </summary>
    public class Verifier
    {
        readonly byte[] _publicKey;

        /// <summary>
        /// Creates a new instance of your class.
        /// </summary>
        /// <param name="publicKey">Public RSA or elliptic curve key to use to verify the integrity of the message</param>
        public Verifier(byte[] publicKey)
        {
            _publicKey = publicKey;
        }

        #region [ -- Overloaded API methods -- ]

        /// <summary>
        /// Verifies the integrity of a cryptographically signed message.
        /// 
        /// Notice, will throw an exception if signature is not a match.
        /// </summary>
        /// <param name="message">Byte representation of a message previously signed with the Signer equivalent</param>
        /// <returns>The raw message, without the signature and fingerprint of the signing key used to sign the package</returns>
        public byte[] Verify(byte[] message)
        {
            return VerifyImplementation(message);
        }

        /// <summary>
        /// Verifies the integrity of a cryptographically signed message.
        /// 
        /// Notice, will throw an exception if signature is not a match.
        /// </summary>
        /// <param name="message">Base64 representation of a message previously signed with the Signer equivalent</param>
        /// <returns>The raw message, without the signature and fingerprint of the signing key used to sign the package</returns>
        public byte[] Verify(string message)
        {
            return VerifyImplementation(Convert.FromBase64String(message));
        }

        /// <summary>
        /// Verifies the integrity of a cryptographically signed message.
        /// 
        /// Notice, will throw an exception if signature is not a match.
        /// </summary>
        /// <param name="message">Byte representation of a message previously signed with the Signer equivalent</param>
        /// <returns>The raw message, without the signature and fingerprint of the signing key used to sign the package</returns>
        public string VerifyToString(byte[] message)
        {
            return Encoding.UTF8.GetString(VerifyImplementation(message));
        }

        /// <summary>
        /// Verifies the integrity of a cryptographically signed message.
        /// 
        /// Notice, will throw an exception if signature is not a match.
        /// </summary>
        /// <param name="message">Base64 representation of a message previously signed with the Signer equivalent</param>
        /// <returns>The raw message, without the signature and fingerprint of the signing key used to sign the package</returns>
        public string VerifyToString(string message)
        {
            return Encoding.UTF8.GetString(VerifyImplementation(Convert.FromBase64String(message)));
        }

        #endregion

        #region [ -- Private helper methods -- ]

        byte[] VerifyImplementation(byte[] message)
        {
            // Reading decrypted content and returning results to caller.
            using (var stream = new MemoryStream(message))
            {
                // Simplifying life.
                using (var reader = new BinaryReader(stream))
                {
                    // Reading signing key.
                    var signingKey = reader.ReadBytes(32);
                    if (signingKey.Length != 32)
                        throw new HyperlambdaException("Malformed signed package");

                    // Reading signature, bounded by what remains of the package so a forged length cannot force a huge allocation.
                    var signature = Util.Utilities.ReadLengthPrefixed(reader);

                    // Reading decrypted content.
                    var result = Util.Utilities.ReadRestOfStream(stream);

                    // Verifying signature.
                    // Verifying with ECDSA or RSA, depending upon the type of the public key.
                    if (ec.Keys.IsEcPublicKey(_publicKey))
                        new ec.Verifier(_publicKey).Verify(result, signature);
                    else
                        new rsa.Verifier(_publicKey).Verify(result, signature);

                    // Returning only the content of the message to the caller.
                    return result;
                }
            }
        }

        #endregion
    }
}
