/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.IO;
using magic.node.extensions;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Util = magic.lambda.crypto.lib.utilities;

namespace magic.lambda.crypto.lib.ec
{
    /// <summary>
    /// Helper class to decrypt a message encrypted with the ECIES Encrypter equivalent.
    /// </summary>
    public class Decrypter : Util.DecrypterBase
    {
        readonly ECPrivateKeyParameters _privateKey;

        /// <summary>
        /// Creates a new instance of the class.
        /// </summary>
        /// <param name="privateKey">DER encoded elliptic curve private key to decrypt with</param>
        public Decrypter(byte[] privateKey)
        {
            _privateKey = Keys.Private(privateKey);
        }

        /// <inheritdoc />
        protected override byte[] DecryptImplementation(byte[] message)
        {
            using (var stream = new MemoryStream(message))
            {
                using (var reader = new BinaryReader(stream))
                {
                    // Reading ephemeral public key, and deriving AES key.
                    var ephemeralPublic = Util.Utilities.ReadLengthPrefixed(reader);
                    var aesKey = Keys.DeriveAesKey(_privateKey, Keys.Public(ephemeralPublic), ephemeralPublic);

                    // Decrypting content.
                    var encrypted = Util.Utilities.ReadRestOfStream(stream);
                    try
                    {
                        return new aes.Decrypter(aesKey).Decrypt(encrypted);
                    }
                    catch (InvalidCipherTextException)
                    {
                        // GCM tag mismatch, implying wrong key or tampered package.
                        throw new HyperlambdaException("Unable to decrypt message using the supplied private key");
                    }
                }
            }
        }
    }
}
