/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Encodings;
using Org.BouncyCastle.Crypto.Digests;
using Util = magic.lambda.crypto.lib.utilities;

namespace magic.lambda.crypto.lib.rsa
{
    /// <summary>
    /// Helper class to encrypt some message(s) using RSA cryptography
    /// </summary>
    public class Encrypter : Util.EncrypterBase
    {
        readonly AsymmetricKeyParameter _publicRsaKey;

        /// <summary>
        /// Creates a new instance of the encrypter.
        /// </summary>
        /// <param name="publicRsaKey">Public RSA key used to encrypt the message(s)</param>
        public Encrypter(byte[] publicRsaKey)
        {
            _publicRsaKey = PublicKeyFactory.CreateKey(publicRsaKey);
        }

        #region [ -- Implementation of abstract base class -- ]

        /// <inheritdoc />
        protected override byte[] EncryptImplementation(byte[] message)
        {
            // Creating our encryption engine. The padding is OAEP rather than the legacy PKCS#1 v1.5
            // scheme, whose padding checks make decryption vulnerable to the Bleichenbacher/Manger
            // chosen-ciphertext oracle class.
            var encryptionEngine = new OaepEncoding(new RsaEngine(), new Sha256Digest());
            encryptionEngine.Init(true, _publicRsaKey);

            // Encrypting message, and returning results to according to caller's specifications.
            var result = encryptionEngine.ProcessBlock(message, 0, message.Length);
            return result;
        }

        #endregion
    }
}
