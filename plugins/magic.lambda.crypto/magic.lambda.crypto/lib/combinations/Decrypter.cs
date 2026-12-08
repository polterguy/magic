/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.IO;
using lib_rsa = magic.lambda.crypto.lib.rsa;
using Util = magic.lambda.crypto.lib.utilities;

namespace magic.lambda.crypto.lib.combinations
{
    /// <summary>
    /// Helper class allowing you to combine AES and RSA or elliptic curve cryptography, decrypting
    /// a previously encrypted message, that was encrypted using the Encrypter equivalent.
    /// The type of the private key decides which is used.
    /// </summary>
    public class Decrypter : Util.DecrypterBase
    {
        readonly byte[] _privateKey;

        /// <summary>
        /// Creates a new instance, allowing you to decrypt messages, using the
        /// specified private RSA or elliptic curve key.
        /// </summary>
        /// <param name="privateKey">Private RSA or elliptic curve key to use for decryption</param>
        public Decrypter(byte[] privateKey)
        {
            _privateKey = privateKey;
        }

        #region [ -- Implementation of abstract base class -- ]

        /// <inheritdoc />
        protected override byte[] DecryptImplementation(byte[] message)
        {
            // Creating decryption stream.
            using (var encStream = new MemoryStream(message))
            {
                // Simplifying life.
                using (var encReader = new BinaryReader(encStream))
                {
                    // Discarding encryption key's fingerprint.
                    encReader.ReadBytes(32);

                    // Elliptic curve packages are [int32 length][ephemeral public key][AES payload].
                    if (ec.Keys.IsEcPrivateKey(_privateKey))
                        return new ec.Decrypter(_privateKey).Decrypt(Util.Utilities.ReadRestOfStream(encStream));

                    // Reading encrypted AES key.
                    var encryptedAesKey = Util.Utilities.ReadLengthPrefixed(encReader);

                    // Decrypting AES key.
                    var rsaDecrypter = new lib_rsa.Decrypter(_privateKey);
                    var decryptedAesKey = rsaDecrypter.Decrypt(encryptedAesKey);

                    // Reading the encrypted content.
                    var encryptedContent = Util.Utilities.ReadRestOfStream(encStream);

                    // Decrypting content.
                    var aesDecrypter = new aes.Decrypter(decryptedAesKey);
                    var decryptedContent = aesDecrypter.Decrypt(encryptedContent);
                    return decryptedContent;
                }
            }
        }

        #endregion
    }
}
