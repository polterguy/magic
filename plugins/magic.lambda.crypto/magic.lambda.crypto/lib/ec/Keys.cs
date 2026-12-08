/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using System.Collections.Generic;
using magic.node.extensions;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Utilities;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace magic.lambda.crypto.lib.ec
{
    /// <summary>
    /// The elliptic curves we support, and helpers to parse DER encoded elliptic curve keys.
    /// </summary>
    public static class Keys
    {
        /// <summary>
        /// Supported curves, by name.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, DerObjectIdentifier> Curves = new Dictionary<string, DerObjectIdentifier>
        {
            { "P-256", SecObjectIdentifiers.SecP256r1 },
            { "P-384", SecObjectIdentifiers.SecP384r1 },
            { "P-521", SecObjectIdentifiers.SecP521r1 },
        };

        /// <summary>
        /// Parses a DER encoded SubjectPublicKeyInfo elliptic curve public key.
        /// </summary>
        /// <param name="key">DER encoded public key</param>
        /// <returns>The parsed public key</returns>
        public static ECPublicKeyParameters Public(byte[] key)
        {
            return Check(PublicKeyFactory.CreateKey(key)) as ECPublicKeyParameters ??
                throw new HyperlambdaException("Key is not an elliptic curve public key");
        }

        /// <summary>
        /// Parses a DER encoded PKCS#8 elliptic curve private key.
        /// </summary>
        /// <param name="key">DER encoded private key</param>
        /// <returns>The parsed private key</returns>
        public static ECPrivateKeyParameters Private(byte[] key)
        {
            return Check(PrivateKeyFactory.CreateKey(key)) as ECPrivateKeyParameters ??
                throw new HyperlambdaException("Key is not an elliptic curve private key");
        }

        /// <summary>
        /// Returns true if the specified DER encoded public key is an elliptic curve key.
        /// </summary>
        /// <param name="key">DER encoded SubjectPublicKeyInfo public key</param>
        /// <returns>True if key is an elliptic curve key</returns>
        public static bool IsEcPublicKey(byte[] key)
        {
            return PublicKeyFactory.CreateKey(key) is ECPublicKeyParameters;
        }

        /// <summary>
        /// Returns true if the specified DER encoded private key is an elliptic curve key.
        /// </summary>
        /// <param name="key">DER encoded PKCS#8 private key</param>
        /// <returns>True if key is an elliptic curve key</returns>
        public static bool IsEcPrivateKey(byte[] key)
        {
            return PrivateKeyFactory.CreateKey(key) is ECPrivateKeyParameters;
        }

        /*
         * ECDH between the two keys, and HKDF-SHA256 of the shared secret into a 256 bits AES key,
         * bound to the ephemeral public key. The raw shared secret is never used as a key directly.
         */
        internal static byte[] DeriveAesKey(
            ECPrivateKeyParameters privateKey,
            ECPublicKeyParameters publicKey,
            byte[] ephemeralPublicKey)
        {
            if (!privateKey.Parameters.Equals(publicKey.Parameters))
                throw new HyperlambdaException("Elliptic curve keys are not on the same curve");
            var agreement = new ECDHBasicAgreement();
            agreement.Init(privateKey);
            var secret = BigIntegers.AsUnsignedByteArray(agreement.GetFieldSize(), agreement.CalculateAgreement(publicKey));
            var hkdf = new HkdfBytesGenerator(new Sha256Digest());
            hkdf.Init(new HkdfParameters(secret, null, ephemeralPublicKey));
            var result = new byte[32];
            hkdf.GenerateBytes(result, 0, result.Length);
            return result;
        }

        /*
         * Only named curves from our list are accepted, since a key carrying its own explicit
         * curve parameters, or a weak named curve, opens for invalid curve attacks.
         */
        static AsymmetricKeyParameter Check(AsymmetricKeyParameter key)
        {
            if (key is ECKeyParameters ecKey &&
                !(ecKey.Parameters is ECNamedDomainParameters named && Curves.Values.Contains(named.Name)))
                throw new HyperlambdaException($"Elliptic curve keys must use one of the curves {string.Join(", ", Curves.Keys)}");
            return key;
        }
    }
}
