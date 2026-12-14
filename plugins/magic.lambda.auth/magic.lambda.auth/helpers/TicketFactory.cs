/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using magic.node;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.auth.contracts;

namespace magic.lambda.auth.helpers
{
    /// <summary>
    /// Helper class for creating, retrieving and verifying a JWT token from a ticket.
    /// </summary>
    public static class TicketFactory
    {
        /// <summary>
        /// Creates a JWT token from the specified ticket.
        /// </summary>
        /// <param name="settings">Configuration settings</param>
        /// <param name="ticket">Existing user ticket, containing username and roles</param>
        /// <param name="privateKey">RSA or elliptic curve private key as PEM, base64 DER or byte[] to sign with using RS256 or ES256/ES384/ES512, or null to sign with HS256 using the auth secret</param>
        /// <returns>A JWT token</returns>
        public static string CreateTicket(
            IAuthSettings settings,
            Ticket ticket,
            object privateKey = null)
        {
            // Creating our token descriptor.
            var tokenHandler = new JwtSecurityTokenHandler();
            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(new Claim[]
                {
                    new(ClaimTypes.Name, ticket.Username),
                }),
                SigningCredentials = AuthSigningKeys.GetSigningCredentials(settings.Secret, privateKey),
            };

            // Setting expiration date of ticket.
            if (ticket.Expires.HasValue)
            {
                // Notice, if expiration date is min value of DateTime we assume caller wants a token that "never expires", hence setting it 5 years into the future!
                if (ticket.Expires.Value != DateTime.MinValue)
                    tokenDescriptor.Expires = ticket.Expires.Value;
                else
                    tokenDescriptor.Expires = DateTime.Now.AddYears(5);
            }
            else
            {
                // Using default expiration value from configuration for JWT ticket.
                var validMinutes = settings.ValidMinutes;
                tokenDescriptor.Expires = DateTime.UtcNow.AddMinutes(validMinutes);
            }

            // Adding all roles.
            tokenDescriptor.Subject.AddClaims(ticket.Roles.Select(x => new Claim(ClaimTypes.Role, x)));

            // Adding all additional claims.
            tokenDescriptor.Subject.AddClaims(ticket.Claims.Select(x => new Claim(x.Name, x.Value)));

            // Creating token and returning to caller.
            var token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }

        /*
         * Roles of a context stored ticket, which has none when the ticket has no [roles] node.
         */
        static IEnumerable<Node> ContextRoles(Node signalerAuth)
        {
            return signalerAuth.Children.FirstOrDefault(x => x.Name == "roles")?.Children ?? Enumerable.Empty<Node>();
        }

        /// <summary>
        /// Verifies that the current user belongs to the specified role.
        /// </summary>
        /// <param name="ticketProvider">Service provider, needed to retrieve the IHttpContextAccessor</param>
        /// <param name="roles"></param>
        public static void VerifyTicket(
            ITicketProvider ticketProvider,
            string roles,
            ISignaler signaler)
        {
            // Checking if we've got a context stored ticket.
            var signalerAuth = signaler.Peek<Node>(".auth.ticket.get");
            if (signalerAuth != null)
            {
                // Retrieving roles from scoped context.
                var userRoles = ContextRoles(signalerAuth);

                // Checking if user is root, at which point user ALWAYS has access, regardless of the role declaration of the lambda object.
                if (userRoles.Any(x => x.Get<string>() == "root"))
                    return;

                /*
                 * Checking if user belongs to at least one of the specified roles.
                 * Notice, an authenticated user lacking a role gets 403, since a 401
                 * means "no valid session" to API clients, which would log a perfectly
                 * valid session out because it asked for something it can't do.
                 */
                if (!string.IsNullOrEmpty(roles) && !roles.Split(',', StringSplitOptions.RemoveEmptyEntries).Any(x => userRoles.Any(x3 => x3.Get<string>() == x)))
                    throw new HyperlambdaException("Access denied", true, 403);

                return; // Success, found at least one roles in context.
            }

            if (ticketProvider == null || !ticketProvider.IsHttp || !ticketProvider.IsAuthenticated())
                throw new HyperlambdaException("Access denied", true, 401);

            // Notice, lack of authentication is 401, while an authenticated user lacking
            // the required roles is 403, such that clients can keep their session alive.
            if (!string.IsNullOrEmpty(roles) && !ticketProvider.InRole("root") && !roles.Split(',', StringSplitOptions.RemoveEmptyEntries).Any(x => ticketProvider.InRole(x)))
                throw new HyperlambdaException("Access denied", true, 403);
        }

        /// <summary>
        /// Returns true if user belongs to any of the specified role(s) supplied as
        /// a comma separated list of values.
        /// </summary>
        /// <param name="ticketProvider">Service provider, needed to retrieve the IHttpContextAccessor</param>
        /// <param name="roles"></param>
        public static bool InRole(
            ITicketProvider ticketProvider,
            string roles,
            ISignaler signaler)
        {
            /*
             * Parsing the roles once for both ticket sources, such that the same list gives the same answer
             * in an HTTP request and in a [fork] or task carrying a context ticket. No roles means no match.
             */
            var required = (roles ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (required.Length == 0)
                return false;

            // Checking if we've got a context stored ticket.
            var signalerAuth = signaler.Peek<Node>(".auth.ticket.get");
            if (signalerAuth != null)
            {
                var userRoles = ContextRoles(signalerAuth);
                return required.Any(x => userRoles.Any(x3 => x3.Get<string>() == x));
            }

            if (ticketProvider == null || !ticketProvider.IsHttp || !ticketProvider.IsAuthenticated())
                return false;

            return required.Any(ticketProvider.InRole);
        }

        /// <summary>
        /// Returns the ticket belonging to the specified user.
        /// </summary>
        /// <param name="ticketProvider">Service provider, necessary to retrieve the IHttpContextAccessor</param>
        /// <returns></returns>
        public static Ticket GetTicket(ITicketProvider ticketProvider, ISignaler signaler)
        {
            var signalerAuth = signaler.Peek<Node>(".auth.ticket.get");
            if (signalerAuth != null)
            {
                return new Ticket(
                    signalerAuth.Get<string>(),
                    signalerAuth.Children.FirstOrDefault(x => x.Name == "roles")?.Children.Select(x => x.Get<string>()) ?? [],
                    signalerAuth.Children.FirstOrDefault(x => x.Name == "claims")?.Children.Select(x => {
                        return (x.Name, Value: x.Get<string>());
                    }) ?? []);
            }

            if (ticketProvider == null || !ticketProvider.IsHttp)
                return null;

            return new Ticket(ticketProvider.Username, ticketProvider.Roles, ticketProvider.Claims);
        }
    }
}
