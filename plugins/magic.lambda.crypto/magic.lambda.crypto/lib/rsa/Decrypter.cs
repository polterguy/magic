/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Encodings;
using Org.BouncyCastle.Crypto.Digests;
using magic.node.extensions;
using Util = magic.lambda.crypto.lib.utilities;

namespace magic.lambda.crypto.lib.rsa
{
    /// <summary>
    /// Helper class to decrypt a message using RSA encryption.
    /// </summary>
    public class Decrypter : Util.DecrypterBase
    {
        readonly AsymmetricKeyParameter _privateRsaKey;

        /// <summary>
        /// Creates a new instance of the class.
        /// </summary>
        /// <param name="privateRsaKey">Private RSA key used to decrypt the message(s)</param>
        public Decrypter(byte[] privateRsaKey)
        {
            _privateRsaKey = PrivateKeyFactory.CreateKey(privateRsaKey);
        }

        /// <inheritdoc />
        protected override byte[] DecryptImplementation(byte[] message)
        {
            // Creating our decryption engine. The padding is OAEP rather than the legacy PKCS#1 v1.5
            // scheme, whose padding checks make decryption vulnerable to the Bleichenbacher/Manger
            // chosen-ciphertext oracle class.
            var encryptEngine = new OaepEncoding(new RsaEngine(), new Sha256Digest());
            encryptEngine.Init(false, _privateRsaKey);

            // Decrypting message, and returning results to according to caller's specifications.
            try
            {
                var result = encryptEngine.ProcessBlock(message, 0, message.Length);
                return result;
            }
            catch (InvalidCipherTextException)
            {
                // Translating the padding failure into a clean exception, since it is the expected
                // outcome for malformed or legacy-format ciphertexts, and the caller must see it as
                // an ordinary HyperlambdaException rather than an ungraceful crypto error.
                throw new HyperlambdaException("Unable to decrypt message using the supplied private key");
            }
        }
    }
}
