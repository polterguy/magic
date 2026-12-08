/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using magic.node.extensions;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.X509;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using magic.lambda.crypto.lib.rsa;
using Util = magic.lambda.crypto.lib.utilities;

namespace magic.lambda.crypto.lib.ec
{
    /// <summary>
    /// Helper class that allows you to generate an elliptic curve key pair.
    /// </summary>
    public class KeyGenerator
    {
        readonly SecureRandom _csrng;

        /// <summary>
        /// Creates a new instance of your class
        /// </summary>
        /// <param name="seed">Seed to use for the CSRNG</param>
        public KeyGenerator(byte[] seed = null)
        {
            _csrng = new SecureRandom();
            if (seed != null)
                _csrng.SetSeed(seed);
        }

        /// <summary>
        /// Creates a new elliptic curve key pair for you on the specified curve.
        /// </summary>
        /// <param name="curve">Name of curve, one of the keys in Keys.Curves, such as P-256</param>
        /// <returns>The newly created key pair</returns>
        public KeyPair Generate(string curve)
        {
            if (!Keys.Curves.TryGetValue(curve, out var oid))
                throw new HyperlambdaException($"Elliptic [curve] must be one of {string.Join(", ", Keys.Curves.Keys)}");
            var generator = new ECKeyPairGenerator();
            generator.Init(new ECKeyGenerationParameters(oid, _csrng));

            // Creating keypair, DER encoded the same way as RSA keys, implying named curve OIDs.
            var keyPair = generator.GenerateKeyPair();
            var privateInfo = PrivateKeyInfoFactory.CreatePrivateKeyInfo(keyPair.Private);
            var publicInfo = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(keyPair.Public);
            var publicKey = publicInfo.GetDerEncoded();
            var fingerprint = Util.Utilities.CreateSha256Fingerprint(publicKey);
            var fingerprintRaw = Util.Utilities.CreateSha256(publicKey);
            return new KeyPair(publicKey, privateInfo.GetDerEncoded(), fingerprint, fingerprintRaw);
        }
    }
}
