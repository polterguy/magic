/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Text;
using System.Linq;
using magic.node;
using magic.node.extensions;
using magic.lambda.crypto.lib.rsa;

namespace magic.lambda.crypto
{
    /*
     * Helper class to retrieve common arguments.
     */
    internal static class Utilities
    {
        /*
         * Retrieves arguments specified to slot.
         */
        internal static (byte[] Message, byte[] Key, bool Raw) GetArguments(
            Node input,
            bool messageIsBase64,
            string keyName)
        {
            // Retrieving message as byte[], converting if necessary.
            var message = GetContent(input, messageIsBase64);

            // Retrieving key to use for cryptography operation.
            var key = GetKeyFromArguments(input, keyName);

            var raw = input.Children.FirstOrDefault(x => x.Name == "raw")?.GetEx<bool>() ?? false;

            input.Clear();
            return (message, key, raw);
        }

        /*
         * Private helper method to return byte[] representation of key.
         */
        internal static byte[] GetKeyFromArguments(
            Node input,
            string keyType,
            bool throwOnMissing = true)
        {
            // Sanity checking invocation.
            var keys = input.Children.Where(x => x.Name == keyType);
            if (keys.Count() != 1)
            {
                if (throwOnMissing)
                    throw new HyperlambdaException($"You must provide a [{keyType}]");
                return Array.Empty<byte>();
            }

            // Retrieving key, making sure we support both base64 encoded, and raw byte[] keys.
            var key = keys.First()?.GetEx<object>();
            if (key is string strKey)
                return Convert.FromBase64String(strKey); // base64 encoded.

            // Rejecting malformed input with a clean exception rather than passing null into the
            // crypto library, where it would surface as an ungraceful non-HyperlambdaException.
            return key as byte[] ??
                throw new HyperlambdaException($"[{keyType}] must be a base64 encoded string or raw byte[] key");
        }

        /*
         * Returns the optional [seed] argument as byte[], string seeds are UTF8 encoded.
         */
        internal static byte[] GetSeed(Node input)
        {
            var rawSeed = input.Children.FirstOrDefault(x => x.Name == "seed")?.GetEx<object>();
            return rawSeed is string strSeed ? Encoding.UTF8.GetBytes(strSeed) : rawSeed as byte[];
        }

        /*
         * Returns a generated key pair to caller as [private], [public], [fingerprint] and [fingerprint-raw].
         */
        internal static void AddKeyPair(Node input, KeyPair keyPair, bool raw)
        {
            if (raw)
            {
                // Returning as DER encoded raw byte[].
                input.Add(new Node("private", keyPair.PrivateKey));
                input.Add(new Node("public", keyPair.PublicKey));
            }
            else
            {
                // Returning as base64 encoded DER format.
                input.Add(new Node("private", Convert.ToBase64String(keyPair.PrivateKey)));
                input.Add(new Node("public", Convert.ToBase64String(keyPair.PublicKey)));
            }
            input.Add(new Node("fingerprint", keyPair.Fingerprint));
            input.Add(new Node("fingerprint-raw", keyPair.FingerprintRaw));
        }

        /*
         * Returns content of node as byte[] for encryption/decryption.
         */
        internal static byte[] GetContent(Node input, bool base64 = false)
        {
            var contentObject = input.GetEx<object>() ??
                throw new HyperlambdaException("No content for cryptography operation");

            // Checking if content is already byte[].
            if (contentObject is byte[] bytes)
                return bytes;

            // Content is string, figuring out how to return it.
            if (base64)
                return Convert.FromBase64String((string)contentObject);
            else
                return Encoding.UTF8.GetBytes((string)contentObject);
        }

        /*
         * Returns byte[] representation of fingerprint used in invocation.
         */
        internal static byte[] GetFingerprint(Node input)
        {
            // Sanity checking invocation.
            var nodes = input.Children.Where(x => x.Name == "signing-key-fingerprint");
            if (nodes.Count() != 1)
                throw new HyperlambdaException($"You must provide [signing-key-fingerprint]");

            // Retrieving key, making sure we support both base64 encoded, and raw byte[] keys.
            var result = nodes.First()?.GetEx<object>();
            if (result is byte[] resultRaw)
            {
                if (resultRaw.Length != 32)
                    throw new HyperlambdaException("Fingerprint is not 32 bytes long");
                return resultRaw;
            }
            else
            {
                if (result is not string resultString)
                    throw new HyperlambdaException("[signing-key-fingerprint] must be a base64 encoded string or byte[]");
                var resultFingerprint = resultString.Replace("-", "");
                int noChars = resultFingerprint.Length;
                byte[] bytes = new byte[noChars / 2];
                for (int i = 0; i < noChars; i += 2)
                {
                    bytes[i / 2] = Convert.ToByte(resultFingerprint.Substring(i, 2), 16);
                }
                if (bytes.Length != 32)
                    throw new HyperlambdaException("Fingerprint is not 32 bytes long");
                return bytes;
            }
        }
    }
}
