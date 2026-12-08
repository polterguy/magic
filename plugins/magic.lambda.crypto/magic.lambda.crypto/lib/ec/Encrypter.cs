/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.IO;
using Org.BouncyCastle.X509;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Util = magic.lambda.crypto.lib.utilities;

namespace magic.lambda.crypto.lib.ec
{
    /// <summary>
    /// Helper class to encrypt message(s) for an elliptic curve public key using ECIES,
    /// implying an ephemeral key pair, ECDH, HKDF-SHA256 and AES-GCM.
    ///
    /// The result is [int32 length][ephemeral public key DER][AES-GCM payload].
    /// </summary>
    public class Encrypter : Util.EncrypterBase
    {
        readonly ECPublicKeyParameters _publicKey;
        readonly SecureRandom _csrng;

        /// <summary>
        /// Creates a new instance of the encrypter.
        /// </summary>
        /// <param name="publicKey">DER encoded elliptic curve public key to encrypt for</param>
        /// <param name="seed">Seed to use for the CSRNG creating the ephemeral key pair</param>
        public Encrypter(byte[] publicKey, byte[] seed = null)
        {
            _publicKey = Keys.Public(publicKey);
            _csrng = new SecureRandom();
            if (seed != null)
                _csrng.SetSeed(seed);
        }

        #region [ -- Implementation of abstract base class -- ]

        /// <inheritdoc />
        protected override byte[] EncryptImplementation(byte[] message)
        {
            // Creating ephemeral key pair on the same curve as the recipient's key.
            var generator = new ECKeyPairGenerator();
            generator.Init(new ECKeyGenerationParameters(_publicKey.Parameters, _csrng));
            var ephemeral = generator.GenerateKeyPair();
            var ephemeralPublic = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(ephemeral.Public).GetDerEncoded();

            // Deriving AES key and encrypting content.
            var aesKey = Keys.DeriveAesKey((ECPrivateKeyParameters)ephemeral.Private, _publicKey, ephemeralPublic);
            var encrypted = new aes.Encrypter(aesKey).Encrypt(message);

            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(ephemeralPublic.Length);
                    writer.Write(ephemeralPublic);
                    writer.Write(encrypted);
                }
                return stream.ToArray();
            }
        }

        #endregion
    }
}
