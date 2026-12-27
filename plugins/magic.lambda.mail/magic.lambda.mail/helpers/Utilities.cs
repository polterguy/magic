/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using System.Threading.Tasks;
using magic.node;
using magic.node.extensions;
using magic.lambda.mail.contracts;
using magic.lambda.mail.contracts.settings;

namespace magic.lambda.mail.helpers
{
    /*
     * Utility class containing helpers methods.
     */
    internal static class Utilities
    {
        /*
         * Connects to server somehow, prioritising connection settings from input, defaulting
         * to configuration settings if no connection settings are specified by caller.
         */
        public static async Task Connect(Node input, IMailClient client, ConnectionSettings server)
        {
            // Making sure a [server] override can never be merged with the configured credentials.
            ValidateServerOverride(input);

            // Connecting to server.
            var settings = GetSettings(input, server);
            await client.ConnectAsync(settings.Host, settings.Port, settings.Secure);
        }

        /*
         * Authenticates the client, if we're supposed to authenticate.
         */
        public static async Task Authenticate(Node input, IMailClient client, ConnectionSettings server)
        {
            var settings = GetSettings(input, server);
            if (settings.Username != null || settings.Password != null)
                await client.AuthenticateAsync(settings.Username, settings.Password);
        }

        /*
         * Returns the settings of the caller's [server], or the configured ones if there is no [server].
         *
         * Notice, a [server] argument without a value is NOT replaced by the configured value, since that
         * would send the configured credentials to a host of the caller's choosing.
         */
        static (string Host, int Port, bool Secure, string Username, string Password) GetSettings(
            Node input,
            ConnectionSettings server)
        {
            var node = input.Children.FirstOrDefault(x => x.Name == "server");
            if (node == null)
                return (server.Host, server.Port, server.Secure, server.Username, server.Password);

            Node Argument(string name) => node.Children.First(x => x.Name == name);
            return (
                Argument("host").GetEx<string>() ?? throw new HyperlambdaException("The [host] of a [server] override must have a value"),
                Argument("port").GetEx<int>(),
                Argument("secure").GetEx<bool>(),
                Argument("username").GetEx<string>(),
                Argument("password").GetEx<string>());
        }

        /*
         * Refuses partial [server] overrides. If the caller supplies a [server] node, he must
         * supply all of its properties - otherwise the server's configured [username] and
         * [password] could be transmitted to a host of the caller's choosing.
         */
        static void ValidateServerOverride(Node input)
        {
            var server = input.Children.FirstOrDefault(x => x.Name == "server");
            if (server == null)
                return;

            foreach (var required in new[] { "host", "port", "secure", "username", "password" })
            {
                if (!server.Children.Any(x => x.Name == required))
                    throw new HyperlambdaException(
                        $"A [server] override must supply all of [host], [port], [secure], [username] and [password], but [{required}] was not supplied");
            }
        }
    }
}
