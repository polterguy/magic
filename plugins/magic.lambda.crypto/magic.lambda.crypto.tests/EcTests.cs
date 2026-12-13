/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Text;
using Xunit;
using magic.node.extensions;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.X509;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace magic.lambda.crypto.tests
{
    public class EcTests
    {
        [Theory]
        [InlineData("P-256", 91)]
        [InlineData("P-384", 120)]
        [InlineData("P-521", 158)]
        public void CreateKey_Curves(string curve, int publicLength)
        {
            var lambda = Common.Evaluate($@"
crypto.ec.create-key
   curve:{curve}
   raw:true");
            var publicKey = lambda.Children.First().Children.First(x => x.Name == "public").Value as byte[];
            Assert.Equal(publicLength, publicKey.Length);
            Assert.NotNull(lambda.Children.First().Children.First(x => x.Name == "private").Value as byte[]);
            Assert.Equal(32, (lambda.Children.First().Children.First(x => x.Name == "fingerprint-raw").Value as byte[]).Length);
        }

        [Fact]
        public void CreateKey_DefaultIsP256Base64()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
   seed:Thomas Hansen is cool");
            var publicKey = lambda.Children.First().Children.First(x => x.Name == "public").GetEx<string>();
            Assert.Equal(91, Convert.FromBase64String(publicKey).Length);
        }

        [Fact]
        public void CreateKey_UnsupportedCurve_Throws()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.ec.create-key
   curve:secp112r1"));
            Assert.Contains("P-256", ex.Message);
        }

        [Fact]
        public void SignAndVerify()
        {
            Assert.Null(Record.Exception(() => Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.sign:Hello World
   private-key:x:@crypto.ec.create-key/*/private
crypto.ec.verify:Hello World
   signature:x:@crypto.ec.sign
   public-key:x:@crypto.ec.create-key/*/public")));
        }

        [Fact]
        public void SignAndVerify_Raw()
        {
            Assert.Null(Record.Exception(() => Common.Evaluate(@"
crypto.ec.create-key
   raw:true
crypto.ec.sign:Hello World
   raw:true
   private-key:x:@crypto.ec.create-key/*/private
crypto.ec.verify:Hello World
   signature:x:@crypto.ec.sign
   public-key:x:@crypto.ec.create-key/*/public")));
        }

        [Fact]
        public void Sign_IsDeterministic()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.sign:Hello World
   private-key:x:@crypto.ec.create-key/*/private
crypto.ec.sign:Hello World
   private-key:x:@crypto.ec.create-key/*/private");
            Assert.Equal(lambda.Children.Skip(1).First().Value, lambda.Children.Skip(2).First().Value);
        }

        [Fact]
        public void Verify_TamperedMessage_Throws()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.sign:Hello World
   private-key:x:@crypto.ec.create-key/*/private
crypto.ec.verify:Hello World!
   signature:x:@crypto.ec.sign
   public-key:x:@crypto.ec.create-key/*/public"));
            Assert.Contains("mismatch", ex.Message);
        }

        [Fact]
        public void Sign_RsaKey_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.rsa.create-key
   strength:1024
crypto.ec.sign:Hello World
   private-key:x:@crypto.rsa.create-key/*/private"));
        }

        [Fact]
        public void EncryptAndDecrypt()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.encrypt:Hello World
   public-key:x:@crypto.ec.create-key/*/public
crypto.ec.decrypt:x:-
   private-key:x:@crypto.ec.create-key/*/private");
            Assert.Equal("Hello World", lambda.Children.Skip(2).First().Value);
        }

        [Fact]
        public void EncryptAndDecrypt_P521Raw()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
   curve:P-521
   raw:true
crypto.ec.encrypt:Hello World
   raw:true
   public-key:x:@crypto.ec.create-key/*/public
crypto.ec.decrypt:x:-
   raw:true
   private-key:x:@crypto.ec.create-key/*/private");
            Assert.Equal("Hello World", Encoding.UTF8.GetString(lambda.Children.Skip(2).First().Value as byte[]));
        }

        [Fact]
        public void Encrypt_IsRandomised()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.encrypt:Hello World
   public-key:x:@crypto.ec.create-key/*/public
crypto.ec.encrypt:Hello World
   public-key:x:@crypto.ec.create-key/*/public");
            Assert.NotEqual(lambda.Children.Skip(1).First().Value, lambda.Children.Skip(2).First().Value);
        }

        [Fact]
        public void Decrypt_WrongKey_Throws()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.create-key
crypto.ec.encrypt:Hello World
   public-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/public
crypto.ec.decrypt:x:-
   private-key:x:@crypto.ec.create-key/*/private"));
            Assert.Contains("Unable to decrypt", ex.Message);
        }

        [Fact]
        public void Decrypt_WrongCurve_Throws()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.create-key
   curve:P-384
crypto.ec.encrypt:Hello World
   public-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/public
crypto.ec.decrypt:x:-
   private-key:x:@crypto.ec.create-key/*/private"));
            Assert.Contains("same curve", ex.Message);
        }

        /*
         * A package's length prefix comes from the caller, so a prefix larger than the package, a
         * negative one, or a package too short to hold one must be rejected before anything is allocated.
         */
        [Theory]
        [InlineData("////fwAAAAAAAAAAAAAAAA==")]
        [InlineData("/////wAAAAAAAAAAAAAAAA==")]
        [InlineData("AAA=")]
        public void Decrypt_MalformedLengthPrefix_Throws(string package)
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
crypto.ec.create-key
crypto.ec.decrypt:""{package}""
   private-key:x:@crypto.ec.create-key/*/private"));
            Assert.Contains("Malformed encrypted package", ex.Message);
        }

        [Fact]
        public void Combination_EcToEc()
        {
            var lambda = Common.Evaluate(@"

// Recipient's key(s).
crypto.ec.create-key

// Sender's key(s).
crypto.ec.create-key

// Signing and encrypting.
crypto.encrypt:This is some super secret!
   encryption-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/public
   signing-key:x:@crypto.ec.create-key/*/private
   signing-key-fingerprint:x:@crypto.ec.create-key/*/fingerprint

// Decrypting and verifying signature.
crypto.decrypt:x:-
   decryption-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/private
   verify-key:x:@crypto.ec.create-key/*/public
");
            Assert.Equal("This is some super secret!", lambda.Children.Skip(3).First().Value);
        }

        [Fact]
        public void Combination_RsaSignerToEcRecipient()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
crypto.rsa.create-key
   strength:1024
crypto.encrypt:This is some super secret!
   encryption-key:x:@crypto.ec.create-key/*/public
   signing-key:x:@crypto.rsa.create-key/*/private
   signing-key-fingerprint:x:@crypto.rsa.create-key/*/fingerprint
crypto.decrypt:x:-
   decryption-key:x:@crypto.ec.create-key/*/private
   verify-key:x:@crypto.rsa.create-key/*/public
");
            Assert.Equal("This is some super secret!", lambda.Children.Skip(3).First().Value);
        }

        [Fact]
        public void Combination_EcSignerToRsaRecipient()
        {
            var lambda = Common.Evaluate(@"
crypto.rsa.create-key
   strength:1024
crypto.ec.create-key
crypto.encrypt:This is some super secret!
   encryption-key:x:@crypto.rsa.create-key/*/public
   signing-key:x:@crypto.ec.create-key/*/private
   signing-key-fingerprint:x:@crypto.ec.create-key/*/fingerprint
crypto.decrypt:x:-
   decryption-key:x:@crypto.rsa.create-key/*/private
   verify-key:x:@crypto.ec.create-key/*/public
");
            Assert.Equal("This is some super secret!", lambda.Children.Skip(3).First().Value);
        }

        [Fact]
        public void Combination_GetKeyReturnsEcRecipientFingerprint()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.create-key
crypto.encrypt:This is some super secret!
   encryption-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/public
   signing-key:x:@crypto.ec.create-key/*/private
   signing-key-fingerprint:x:@crypto.ec.create-key/*/fingerprint
crypto.get-key:x:-
");
            Assert.Equal(
                lambda.Children.First().Children.First(x => x.Name == "fingerprint").Value,
                lambda.Children.Skip(3).First().Value);
        }

        [Fact]
        public void Combination_EcPackageWithRsaKey_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.ec.create-key
crypto.rsa.create-key
   strength:1024
crypto.encrypt:This is some super secret!
   encryption-key:x:@crypto.ec.create-key/*/public
   signing-key:x:@crypto.rsa.create-key/*/private
   signing-key-fingerprint:x:@crypto.rsa.create-key/*/fingerprint
crypto.decrypt:x:-
   decryption-key:x:@crypto.rsa.create-key/*/private
"));
        }

        [Fact]
        public void Combination_SignAndVerifyEc()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
crypto.sign:Hello World
   signing-key:x:@crypto.ec.create-key/*/private
   signing-key-fingerprint:x:@crypto.ec.create-key/*/fingerprint
crypto.verify:x:-
   public-key:x:@crypto.ec.create-key/*/public
");
            Assert.Equal("Hello World", lambda.Children.Skip(2).First().Value);
        }

        [Fact]
        public void Combination_VerifyEcWithWrongKey_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.create-key
crypto.sign:Hello World
   signing-key:x:@crypto.ec.create-key/*/private
   signing-key-fingerprint:x:@crypto.ec.create-key/*/fingerprint
crypto.verify:x:-
   public-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/public
"));
        }

        [Fact]
        public void Sign_UnsupportedCurveKey_Throws()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
crypto.ec.sign:Hello World
   private-key:{CreateSecp256k1Key().Private}"));
            Assert.Contains("P-256", ex.Message);
        }

        [Fact]
        public void Encrypt_UnsupportedCurveKey_Throws()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
crypto.ec.encrypt:Hello World
   public-key:{CreateSecp256k1Key().Public}"));
            Assert.Contains("P-256", ex.Message);
        }

        [Fact]
        public void Combination_UnsupportedCurveRecipient_Throws()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
crypto.ec.create-key
crypto.encrypt:This is some super secret!
   encryption-key:{CreateSecp256k1Key().Public}
   signing-key:x:@crypto.ec.create-key/*/private
   signing-key-fingerprint:x:@crypto.ec.create-key/*/fingerprint"));
            Assert.Contains("P-256", ex.Message);
        }

        [Fact]
        public void Verify_SignatureNotStringOrBytes_Throws()
        {
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.verify:Hello World
   signature:int:5
   public-key:x:@crypto.ec.create-key/*/public"));
            Assert.Contains("[signature]", ex.Message);
        }

        [Fact]
        public void Verify_SignatureFromOtherKey_Throws()
        {
            Assert.Throws<HyperlambdaException>(() => Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.create-key
crypto.ec.sign:Hello World
   private-key:x:@crypto.ec.create-key/*/private
crypto.ec.verify:Hello World
   signature:x:@crypto.ec.sign
   public-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/public"));
        }

        [Fact]
        public void Decrypt_TamperedPackage_Throws()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
   raw:true
crypto.ec.encrypt:Hello World
   raw:true
   public-key:x:@crypto.ec.create-key/*/public");
            var privateKey = lambda.Children.First().Children.First(x => x.Name == "private").Value as byte[];
            var package = lambda.Children.Skip(1).First().Value as byte[];
            package[^1] ^= 1;
            var ex = Assert.Throws<HyperlambdaException>(() => Common.Evaluate($@"
crypto.ec.decrypt:{Convert.ToBase64String(package)}
   private-key:{Convert.ToBase64String(privateKey)}"));
            Assert.Contains("Unable to decrypt", ex.Message);
        }

        [Fact]
        public void Combination_EcToEcP384WithSeed()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
   curve:P-384
crypto.ec.create-key
   curve:P-384
crypto.encrypt:This is some super secret!
   seed:some seed
   encryption-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/public
   signing-key:x:@crypto.ec.create-key/*/private
   signing-key-fingerprint:x:@crypto.ec.create-key/*/fingerprint
crypto.decrypt:x:-
   decryption-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/private
   verify-key:x:@crypto.ec.create-key/*/public
");
            Assert.Equal("This is some super secret!", lambda.Children.Skip(3).First().Value);
        }

        [Fact]
        public void Combination_DecryptWithoutVerify_ReturnsSignedPackage()
        {
            var lambda = Common.Evaluate(@"
crypto.ec.create-key
crypto.ec.create-key
crypto.encrypt:This is some super secret!
   encryption-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/public
   signing-key:x:@crypto.ec.create-key/*/private
   signing-key-fingerprint:x:@crypto.ec.create-key/*/fingerprint
crypto.decrypt:x:-
   decryption-key:x:@crypto.ec.create-key/@crypto.ec.create-key/*/private
crypto.verify:x:-
   public-key:x:@crypto.ec.create-key/*/public
");
            Assert.Equal("This is some super secret!", lambda.Children.Skip(4).First().Value);
        }

        /*
         * Creates a key pair on secp256k1, which is a named curve we deliberately do not support.
         */
        static (string Private, string Public) CreateSecp256k1Key()
        {
            var generator = new ECKeyPairGenerator();
            generator.Init(new ECKeyGenerationParameters(SecObjectIdentifiers.SecP256k1, new SecureRandom()));
            var pair = generator.GenerateKeyPair();
            return (
                Convert.ToBase64String(PrivateKeyInfoFactory.CreatePrivateKeyInfo(pair.Private).GetDerEncoded()),
                Convert.ToBase64String(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(pair.Public).GetDerEncoded()));
        }
    }
}
