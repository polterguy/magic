/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using magic.node;
using magic.node.extensions;

namespace magic.lambda.auth.helpers
{
    /// <summary>
    /// Helper class for RS256 and ES256/ES384/ES512 signing and verification of JWT tokens, using
    /// RSA or elliptic curve keys the caller passes in explicitly. Magic never reads these keys from configuration, the caller loads
    /// them using whatever logic it wants to, allowing for any number of keys per cloudlet.
    ///
    /// Keys can be PEM encoded, or DER encoded as raw bytes or base64, the latter being what
    /// [crypto.rsa.create-key] and [crypto.ec.create-key] return. The algorithm follows from the key,
    /// RS256 for RSA keys, and ES256, ES384 or ES512 for P-256, P-384 or P-521 elliptic curve keys.
    ///
    /// Notice, if no key is given, the callers of this class fall back to HS256 using the auth
    /// secret, exactly as before.
    /// </summary>
    public static class AuthSigningKeys
    {
        // Notice, bounded, since keys are supplied by callers and could in theory be unique per invocation.
        const int MaxCachedKeys = 256;

        // Notice, keyed by the SHA256 of the key, such that the key itself is not kept as a dictionary key.
        static readonly ConcurrentDictionary<string, ParsedKey> _cache = new();

        // JWA algorithm and JWK curve name per supported elliptic curve OID, since RFC 7518 binds each ES algorithm to one curve.
        static readonly Dictionary<string, (string Algorithm, string Curve)> _curves = new()
        {
            { "1.2.840.10045.3.1.7", (SecurityAlgorithms.EcdsaSha256, JsonWebKeyECTypes.P256) },
            { "1.3.132.0.34", (SecurityAlgorithms.EcdsaSha384, JsonWebKeyECTypes.P384) },
            { "1.3.132.0.35", (SecurityAlgorithms.EcdsaSha512, JsonWebKeyECTypes.P521) },
        };

        /*
         * Immutable holder of one parsed key, where Private is null for a public key, and
         * Algorithm is the only JWT algorithm the key is used with.
         */
        sealed class ParsedKey
        {
            public ParsedKey(SecurityKey privateKey, SecurityKey publicKey, string algorithm)
            {
                Private = privateKey;
                Public = publicKey;
                Algorithm = algorithm;
            }

            public SecurityKey Private { get; }
            public SecurityKey Public { get; }
            public string Algorithm { get; }
        }

        /// <summary>
        /// Returns the key supplied as the specified argument, or null if the argument does not exist.
        ///
        /// Notice, if the argument exists but has no value we throw, instead of silently falling
        /// back to HS256, since a key that failed to load must never turn into the auth secret.
        /// </summary>
        /// <param name="input">Arguments to the slot.</param>
        /// <param name="name">Name of the argument, e.g. 'private-key'.</param>
        /// <returns>The key as a string or byte[], or null if no such argument was given.</returns>
        public static object GetKeyArgument(Node input, string name)
        {
            var node = input.Children.FirstOrDefault(x => x.Name == name);
            return node == null ? null : GetKeyValue(node);
        }

        /// <summary>
        /// Returns the key supplied as the value of the specified argument node, throwing if it has no value.
        /// </summary>
        /// <param name="argument">Argument node, e.g. [public-key], possibly having an expression as its value.</param>
        /// <returns>The key as a string or byte[].</returns>
        public static object GetKeyValue(Node argument)
        {
            var value = argument.GetEx<object>();
            if (value == null || (value is string str && string.IsNullOrWhiteSpace(str)) || (value is byte[] bytes && bytes.Length == 0))
                throw new HyperlambdaException($"The [{argument.Name}] argument was given, but has no value");
            return value;
        }

        /// <summary>
        /// Returns the credentials to use when signing a new token.
        /// </summary>
        /// <param name="secret">Auth secret from configuration, used if no private key is given.</param>
        /// <param name="privateKey">RSA or elliptic curve private key as PEM, base64 DER or byte[], or null to use HS256.</param>
        /// <returns>Signing credentials for a new token.</returns>
        public static SigningCredentials GetSigningCredentials(string secret, object privateKey)
        {
            if (privateKey == null)
                return new SigningCredentials(
                    new SymmetricSecurityKey(AuthKeyDerivation.GetKeyBytes(secret)),
                    SecurityAlgorithms.HmacSha256Signature);

            var parsed = Parse(privateKey, "[private-key]");
            var key = parsed.Private ??
                throw new HyperlambdaException("The [private-key] is a public key, a private key is required to sign tokens");
            return new SigningCredentials(key, parsed.Algorithm);
        }

        /// <summary>
        /// Returns the public key to verify RS256 or ES256/ES384/ES512 tokens with.
        ///
        /// Notice, a private key is accepted too, but only its public half is ever returned.
        /// </summary>
        /// <param name="publicKey">RSA or elliptic curve public (or private) key as PEM, base64 DER or byte[].</param>
        /// <returns>Public key to validate tokens with.</returns>
        public static SecurityKey GetVerificationKey(object publicKey)
        {
            return Parse(publicKey, "[public-key]").Public;
        }

        /// <summary>
        /// Returns true if a token signed with the specified algorithm should be accepted when
        /// verifying using the specified key. Only the key's own algorithm is accepted, RS256 for
        /// RSA keys and the curve's ES algorithm for elliptic curve keys, such that a token signed
        /// with the same key using another algorithm, or with HMAC, is refused.
        /// </summary>
        /// <param name="algorithm">The 'alg' of the incoming token.</param>
        /// <param name="publicKey">RSA or elliptic curve public (or private) key as PEM, base64 DER or byte[].</param>
        /// <returns>True if the algorithm is accepted.</returns>
        public static bool IsValidAlgorithm(string algorithm, object publicKey)
        {
            return algorithm == Parse(publicKey, "[public-key]").Algorithm;
        }

        /// <summary>
        /// Returns the public half of the specified key as a JSON Web Key.
        ///
        /// Notice, the returned key never contains private key material.
        /// </summary>
        /// <param name="publicKey">RSA or elliptic curve public (or private) key as PEM, base64 DER or byte[].</param>
        /// <returns>Public JSON Web Key.</returns>
        public static JsonWebKey GetPublicJsonWebKey(object publicKey)
        {
            var parsed = Parse(publicKey, "[public-key]");

            // Notice, a new instance, since the parsed key is cached and shared.
            var result = parsed.Public is JsonWebKey ec ?
                new JsonWebKey { Kty = ec.Kty, Crv = ec.Crv, X = ec.X, Y = ec.Y } :
                JsonWebKeyConverter.ConvertFromRSASecurityKey((RsaSecurityKey)parsed.Public);
            result.Kid = parsed.Public.KeyId;
            result.Use = "sig";
            result.Alg = parsed.Algorithm;
            return result;
        }

        /*
         * Private helper methods.
         */

        /*
         * Parses the key once and caches the result, trying RSA first and elliptic curve second.
         */
        static ParsedKey Parse(object key, string argumentName)
        {
            if (key == null || (key is string str && string.IsNullOrWhiteSpace(str)))
                throw new HyperlambdaException($"No {argumentName} supplied");

            var raw = key as byte[] ?? Encoding.UTF8.GetBytes(key as string ?? throw new HyperlambdaException($"The {argumentName} must be a string or a byte[]"));
            var hash = Convert.ToHexString(SHA256.HashData(raw));
            if (_cache.TryGetValue(hash, out var cached))
                return cached;

            // Notice, never including the key itself in the exception.
            var invalid = $"The {argumentName} is not a valid RSA or elliptic curve key, expected PEM, or DER as base64 or byte[]";
            ParsedKey result;
            try
            {
                result = ParseRsa(key, argumentName) ?? ParseEc(key, argumentName);
            }
            catch (Exception error) when (error is CryptographicException or ArgumentException or FormatException)
            {
                throw new HyperlambdaException(invalid, error);
            }
            if (result == null)
                throw new HyperlambdaException(invalid);

            if (_cache.Count >= MaxCachedKeys)
                _cache.Clear();
            _cache[hash] = result;
            return result;
        }

        /*
         * Parses an RSA key, returning null if the key is not an RSA key.
         *
         * Notice, the keys are created from RSAParameters and not from an RSA instance, such that
         * IdentityModel creates its own RSA instances, avoiding one RSA instance shared between threads.
         */
        static ParsedKey ParseRsa(object key, string argumentName)
        {
            RSAParameters? privateParameters = null;
            RSAParameters publicParameters;
            using (var rsa = RSA.Create())
            {
                if (!Import(rsa, key,
                    (x, der) => x.ImportPkcs8PrivateKey(der, out _),
                    (x, der) => x.ImportRSAPrivateKey(der, out _),
                    (x, der) => x.ImportSubjectPublicKeyInfo(der, out _),
                    (x, der) => x.ImportRSAPublicKey(der, out _)))
                    return null;
                if (rsa.KeySize < 2048)
                    throw new HyperlambdaException($"The {argumentName} is a {rsa.KeySize} bit key, at least 2048 bits are required");
                try
                {
                    privateParameters = rsa.ExportParameters(true);
                }
                catch (CryptographicException)
                {
                    // Public key only, which is fine for verification.
                }
                publicParameters = rsa.ExportParameters(false);
            }

            // Key ID is the RFC 7638 thumbprint of the public key, identical for a key pair's private and public halves.
            var publicKey = new RsaSecurityKey(publicParameters);
            publicKey.KeyId = Base64UrlEncoder.Encode(publicKey.ComputeJwkThumbprint());
            var privateKey = privateParameters.HasValue ? new RsaSecurityKey(privateParameters.Value) { KeyId = publicKey.KeyId } : null;
            return new ParsedKey(privateKey, publicKey, SecurityAlgorithms.RsaSha256);
        }

        /*
         * Parses an elliptic curve key, returning null if the key is not an elliptic curve key.
         *
         * Notice, the keys are JSON Web Keys and not ECDsaSecurityKey, for the same reason as with RSA,
         * such that IdentityModel creates its own ECDsa instances instead of sharing one between threads.
         */
        static ParsedKey ParseEc(object key, string argumentName)
        {
            ECParameters? privateParameters = null;
            ECParameters publicParameters;
            using (var ecdsa = ECDsa.Create())
            {
                if (!Import(ecdsa, key,
                    (x, der) => x.ImportPkcs8PrivateKey(der, out _),
                    (x, der) => x.ImportECPrivateKey(der, out _),
                    (x, der) => x.ImportSubjectPublicKeyInfo(der, out _)))
                    return null;
                try
                {
                    privateParameters = ecdsa.ExportParameters(true);
                }
                catch (CryptographicException)
                {
                    // Public key only, which is fine for verification.
                }
                publicParameters = ecdsa.ExportParameters(false);
            }

            var oid = publicParameters.Curve.Oid?.Value;
            if (oid == null || !_curves.TryGetValue(oid, out var curve))
                throw new HyperlambdaException($"The {argumentName} is an elliptic curve key on an unsupported curve, use P-256, P-384 or P-521");

            // Key ID is the RFC 7638 thumbprint of the public key, identical for a key pair's private and public halves.
            var publicKey = new JsonWebKey
            {
                Kty = JsonWebAlgorithmsKeyTypes.EllipticCurve,
                Crv = curve.Curve,
                X = Base64UrlEncoder.Encode(publicParameters.Q.X),
                Y = Base64UrlEncoder.Encode(publicParameters.Q.Y),
            };
            publicKey.Kid = Base64UrlEncoder.Encode(publicKey.ComputeJwkThumbprint());
            var privateKey = privateParameters.HasValue ? new JsonWebKey
            {
                Kty = publicKey.Kty,
                Crv = publicKey.Crv,
                X = publicKey.X,
                Y = publicKey.Y,
                D = Base64UrlEncoder.Encode(privateParameters.Value.D),
                Kid = publicKey.Kid,
            } : null;
            return new ParsedKey(privateKey, publicKey, curve.Algorithm);
        }

        /*
         * Imports a PEM, or a DER encoded key given as base64 or byte[], trying the specified DER formats in order.
         * Returns false if the key is not of the algorithm's type.
         */
        static bool Import<T>(T algorithm, object key, params Action<T, byte[]>[] importers) where T : AsymmetricAlgorithm
        {
            if (key is string pem && pem.Contains("-----BEGIN", StringComparison.Ordinal))
            {
                try
                {
                    algorithm.ImportFromPem(pem);
                    return true;
                }
                catch (Exception error) when (error is CryptographicException or ArgumentException)
                {
                    // Not a PEM of this algorithm's type.
                    return false;
                }
            }
            var der = key as byte[] ?? Convert.FromBase64String((string)key);
            foreach (var idx in importers)
            {
                try
                {
                    idx(algorithm, der);
                    return true;
                }
                catch (CryptographicException)
                {
                    // Trying next format.
                }
            }
            return false;
        }
    }
}
