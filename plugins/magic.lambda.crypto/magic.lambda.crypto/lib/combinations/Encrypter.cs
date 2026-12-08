/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.IO;
using Org.BouncyCastle.Security;
using Util = magic.lambda.crypto.lib.utilities;

namespace magic.lambda.crypto.lib.combinations
{
    /// <summary>
    /// Encrypter helper class, allowing you to combine RSA or elliptic curve cryptography with AES,
    /// to create an encrypted package. The type of the encryption key decides which is used.
    /// </summary>
    public class Encrypter : Util.EncrypterBase
    {
        readonly byte[] _encryptionKey;
        readonly byte[] _seed;

        /// <summary>
        /// Creates a new instance with the specified seed and encryption key.
        /// </summary>
        /// <param name="encryptionKey">Public RSA or elliptic curve key to use for encryption operation(s)</param>
        /// <param name="seed">Seed to use for the CSRNG used to generate a random AES key, or the ephemeral elliptic curve key</param>
        public Encrypter(byte[] encryptionKey, byte[] seed = null)
        {
            _encryptionKey = encryptionKey;
            _seed = seed;
        }

        #region [ -- Implementation of abstract base class -- ]

        /// <inheritdoc />
        protected override byte[] EncryptImplementation(byte[] message)
        {
            // Creating encryption stream.
            using (var encStream = new MemoryStream())
            {
                // Simplifying life.
                var encWriter = new BinaryWriter(encStream);

                // Writing encryption key's fingerprint.
                var fingerprint = Util.Utilities.CreateSha256(_encryptionKey);
                encWriter.Write(fingerprint);

                /*
                 * Elliptic curve keys produce [int32 length][ephemeral public key][AES payload],
                 * which is the same layout as the RSA path below, with the ephemeral public key
                 * where RSA puts its encrypted AES key.
                 */
                if (ec.Keys.IsEcPublicKey(_encryptionKey))
                {
                    encWriter.Write(new ec.Encrypter(_encryptionKey, _seed).Encrypt(message));
                    return encStream.ToArray();
                }

                // Writing encrypted AES key.
                var aesKey = CreateAesKey();
                var rsaEncrypter = new rsa.Encrypter(_encryptionKey); 
                var encryptedAesKey = rsaEncrypter.Encrypt(aesKey);
                encWriter.Write(encryptedAesKey.Length);
                encWriter.Write(encryptedAesKey);

                // Writing encrypted content.
                var aesEcnrypter = new aes.Encrypter(aesKey);
                var encrypted = aesEcnrypter.Encrypt(message);
                encWriter.Write(encrypted);
                return encStream.ToArray();
            }
        }

        /*
         * Creates a symmetric AES encryption key, to encrypt payload.
         */
        byte[] CreateAesKey()
        {
            var csrng = new SecureRandom();
            if (_seed != null)
                csrng.SetSeed(_seed);
            var bytes = new byte[32];
            csrng.NextBytes(bytes);
            return bytes;
        }

        #endregion
    }
}
