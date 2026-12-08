/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Threading.Tasks;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;
using magic.node;
using magic.node.extensions;

namespace magic.lambda.auth.tests
{
    public class Es256Tests
    {
        static readonly string _privateKey = CreateEcKey(ECCurve.NamedCurves.nistP256);
        static readonly string _publicKey = ToPublicPem(_privateKey);
        static readonly string[] _es256Only = ["ES256"];
        static readonly string[] _jwkFields = ["kty", "use", "alg", "kid", "crv", "x", "y"];
        static readonly string[] _rsaThenEc = ["RSA", "EC"];

        [Fact]
        public void PrivateKey_SignsWithEs256AndKid()
        {
            var token = new JsonWebToken(Rs256Tests.CreateToken(_privateKey));
            Assert.Equal("ES256", token.Alg);
            Assert.Equal(GetJwks(_publicKey).Single().Kid, token.Kid);
        }

        [Theory]
        [InlineData("P-384", "ES384")]
        [InlineData("P-521", "ES512")]
        public void PrivateKey_CurveDecidesAlgorithm(string curve, string algorithm)
        {
            var privateKey = CreateEcKey(curve == "P-384" ? ECCurve.NamedCurves.nistP384 : ECCurve.NamedCurves.nistP521);
            var token = Rs256Tests.CreateToken(privateKey);
            Assert.Equal(algorithm, new JsonWebToken(token).Alg);
            Assert.Null(Record.Exception(() => Rs256Tests.Read(token, ToPublicPem(privateKey))));
        }

        [Fact]
        public async Task PrivateKey_ExternalSystemValidatesUsingOnlyJwks()
        {
            // This is what another system does, it only knows the published JWKS.
            var result = await new JsonWebTokenHandler().ValidateTokenAsync(Rs256Tests.CreateToken(_privateKey), new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                IssuerSigningKey = GetJwks(_publicKey).Single(),
                ValidAlgorithms = _es256Only,
            });
            Assert.True(result.IsValid);
        }

        [Fact]
        public void ReadToken_PublicKey_AcceptsEs256()
        {
            Assert.Null(Record.Exception(() => Rs256Tests.Read(Rs256Tests.CreateToken(_privateKey), _publicKey)));
        }

        [Fact]
        public void ReadToken_PublicKey_RefusesTokenSignedWithSecret()
        {
            Assert.Throws<HyperlambdaException>(() => Rs256Tests.Read(Rs256Tests.CreateToken(null), _publicKey));
        }

        [Fact]
        public void ReadToken_OtherEcKey_Refuses()
        {
            var other = CreateEcKey(ECCurve.NamedCurves.nistP256);
            Assert.Throws<HyperlambdaException>(() => Rs256Tests.Read(Rs256Tests.CreateToken(other), _publicKey));
        }

        [Fact]
        public void ReadToken_RsaPublicKey_RefusesEs256()
        {
            using var rsa = RSA.Create(2048);
            Assert.Throws<HyperlambdaException>(() => Rs256Tests.Read(Rs256Tests.CreateToken(_privateKey), rsa.ExportSubjectPublicKeyInfoPem()));
        }

        [Fact]
        public void ReadToken_EcPublicKey_RefusesRs256()
        {
            using var rsa = RSA.Create(2048);
            Assert.Throws<HyperlambdaException>(() => Rs256Tests.Read(Rs256Tests.CreateToken(rsa.ExportRSAPrivateKeyPem()), _publicKey));
        }

        [Fact]
        public void ReadToken_NoPublicKey_RefusesEs256()
        {
            Assert.Throws<HyperlambdaException>(() => Rs256Tests.Read(Rs256Tests.CreateToken(_privateKey), null));
        }

        [Fact]
        public void DerKeys_LikeCryptoEcCreateKey_SignAndVerify()
        {
            // [crypto.ec.create-key] returns DER, as base64 or byte[], PKCS#8 private and SubjectPublicKeyInfo public.
            using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var privateBase64 = Convert.ToBase64String(ecdsa.ExportPkcs8PrivateKey());
            var publicBytes = ecdsa.ExportSubjectPublicKeyInfo();

            var token = Rs256Tests.CreateToken(privateBase64);
            Rs256Tests.Read(token, publicBytes);
            Rs256Tests.Read(token, Convert.ToBase64String(publicBytes));
            Assert.Equal(new JsonWebToken(token).Kid, GetJwks(ecdsa.ExportSubjectPublicKeyInfoPem()).Single().Kid);
        }

        [Fact]
        public void PrivateKey_PublicKeyCannotSign()
        {
            Assert.Throws<HyperlambdaException>(() => Rs256Tests.CreateToken(_publicKey));
        }

        [Fact]
        public void Jwks_EcKeyFields()
        {
            var node = new Node();
            node.Add(new Node("public-key", _privateKey));
            Common.Initialize().Signal("auth.jwks", node);
            var key = node.Children.Single(x => x.Name == "keys").Children.Single();
            Assert.Equal(_jwkFields, key.Children.Select(x => x.Name).ToArray());
            Assert.Equal("EC", key.Children.Single(x => x.Name == "kty").Value);
            Assert.Equal("ES256", key.Children.Single(x => x.Name == "alg").Value);
            Assert.Equal("P-256", key.Children.Single(x => x.Name == "crv").Value);
        }

        [Fact]
        public void Jwks_RsaAndEcKeysTogether()
        {
            using var rsa = RSA.Create(2048);
            var node = new Node();
            node.Add(new Node("public-key", rsa.ExportSubjectPublicKeyInfoPem()));
            node.Add(new Node("public-key", _publicKey));
            node.Add(new Node("public-key", _privateKey));
            Common.Initialize().Signal("auth.jwks", node);
            var keys = node.Children.Single(x => x.Name == "keys").Children.ToList();
            Assert.Equal(2, keys.Count);
            Assert.Equal(_rsaThenEc, keys.Select(x => x.Children.Single(y => y.Name == "kty").Get<string>()).ToArray());
        }

        /*
         * Private helper methods.
         */

        static JsonWebKey[] GetJwks(params string[] publicKeys)
        {
            var node = new Node();
            foreach (var idx in publicKeys)
                node.Add(new Node("public-key", idx));
            Common.Initialize().Signal("auth.jwks", node);
            return node.Children.Single(x => x.Name == "keys").Children.Select(x => new JsonWebKey
            {
                Kty = x.Children.Single(y => y.Name == "kty").Get<string>(),
                Kid = x.Children.Single(y => y.Name == "kid").Get<string>(),
                Crv = x.Children.Single(y => y.Name == "crv").Get<string>(),
                X = x.Children.Single(y => y.Name == "x").Get<string>(),
                Y = x.Children.Single(y => y.Name == "y").Get<string>(),
            }).ToArray();
        }

        static string CreateEcKey(ECCurve curve)
        {
            using var ecdsa = ECDsa.Create(curve);
            return ecdsa.ExportECPrivateKeyPem();
        }

        static string ToPublicPem(string privateKey)
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(privateKey);
            return ecdsa.ExportSubjectPublicKeyInfoPem();
        }
    }
}
