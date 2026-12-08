/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.auth.helpers;
using Microsoft.IdentityModel.Tokens;

namespace magic.lambda.auth
{
    /// <summary>
    /// [auth.jwks] slot returning a JSON Web Key Set for the RSA or elliptic curve key(s) supplied by the caller.
    /// </summary>
    [Slot(
        Name = "auth.jwks",
        Description = "Returns a public JSON Web Key Set for the supplied [public-key] arguments, removing duplicates, allowing other systems to verify RS256 or ES256/ES384/ES512 tokens created by [auth.ticket.create]",
        ReturnsMode = SlotReturnsMode.Lambda,
        ReturnsKind = "jwks,lambda-tree",
        ReturnsDescription = "Returns a [keys] node with one child per supplied key, having [kty], [use], [alg], [kid], and [n] and [e] for RSA keys, or [crv], [x] and [y] for elliptic curve keys",
        SignatureType = typeof(global::magic.lambda.auth.signatures.JwksSignature))]
    public class GetJwks : ISlot
    {
        /// <summary>
        /// Implementation for the slots.
        /// </summary>
        /// <param name="signaler">Signaler used to raise the signal.</param>
        /// <param name="input">Arguments to your signal.</param>
        public void Signal(ISignaler signaler, Node input)
        {
            // Throwing on unknown arguments, since a silently ignored key would be missing from the key set.
            var unknown = input.Children.FirstOrDefault(x => x.Name != "public-key");
            if (unknown != null)
                throw new HyperlambdaException($"[auth.jwks] does not understand [{unknown.Name}], pass keys as [public-key], a private key as its value is accepted too");

            // Notice, a private key is accepted too, but only its public half is ever returned.
            var jwks = input.Children
                .Where(x => x.Name == "public-key")
                .Select(x => AuthSigningKeys.GetPublicJsonWebKey(AuthSigningKeys.GetKeyValue(x)))
                .GroupBy(x => x.Kid)
                .Select(x => x.First())
                .ToList();
            if (jwks.Count == 0)
                throw new HyperlambdaException("No [public-key] supplied to [auth.jwks]");

            input.Clear();
            input.Value = null;
            var keys = new Node("keys");
            input.Add(keys);

            foreach (var jwk in jwks)
            {
                var key = new Node(".", null, new[]
                {
                    new Node("kty", jwk.Kty),
                    new Node("use", jwk.Use),
                    new Node("alg", jwk.Alg),
                    new Node("kid", jwk.Kid),
                });
                if (jwk.Kty == JsonWebAlgorithmsKeyTypes.EllipticCurve)
                {
                    key.Add(new Node("crv", jwk.Crv));
                    key.Add(new Node("x", jwk.X));
                    key.Add(new Node("y", jwk.Y));
                }
                else
                {
                    key.Add(new Node("n", jwk.N));
                    key.Add(new Node("e", jwk.E));
                }
                keys.Add(key);
            }
        }
    }
}
