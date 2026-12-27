/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using magic.node;
using magic.node.extensions;
using magic.data.common.contracts;
using magic.node.contracts;
using magic.signals.contracts;

namespace magic.data.common.helpers
{
    /// <summary>
    /// Helper class for creating and parametrizing an SQL command of some type, and
    /// also for traversing records, plus other smaller helper methods, being commonalities
    /// between different database type implementations.
    /// </summary>
    public static class Executor
    {
        const string DatabasePlaceholder = "{database}";
        const string MagicDatabase = "magic";

        /*
         * A database name is a name, never a path and never a connection string. It ends with \z, since $ also matches
         * before a trailing line break, which PostgreSQL's connection string parser then removes from the name.
         */
        readonly static Regex _legalDatabaseName = new Regex(@"^[a-zA-Z0-9_-]+\z", RegexOptions.Compiled, TimeSpan.FromSeconds(1));
        /*
         * Verifies the specified database name is a NAME and not a path or a connection string.
         *
         * Notice, the name is substituted into a connection string template such as
         * "Data Source=files/data/{database}.db", so a name containing a separator would compose a
         * path of the caller's choosing - which is how a wildcard pin such as "test-*" could
         * otherwise be walked out of its folder entirely.
         */
        static string VerifyDatabaseName(ISignaler signaler, string database)
        {
            if (!_legalDatabaseName.IsMatch(database))
                throw new HyperlambdaException($"'{database}' is not a legal database name, legal characters are a-z, A-Z, 0-9, '-' and '_'");

            /*
             * The magic database holds the scheduler's tasks, which run without any whitelist, so sandboxed code
             * that could write to it could run anything. This is decided by the name a pin resolved to, since a
             * prefix pin such as "m*" or "[generic|*" matches it too. Case is ignored, since several servers and
             * file systems ignore it.
             */
            if (signaler.Peek<List<Node>>("whitelist") != null && database.Equals(MagicDatabase, StringComparison.OrdinalIgnoreCase))
                throw new HyperlambdaException("The magic database cannot be used in current scope");
            return database;
        }

        /// <summary>
        /// Throws if sandboxed code is about to use a MySQL or SQL Server database through the data slots.
        /// </summary>
        /// <param name="signaler">Signaler used to find out if the caller is sandboxed.</param>
        /// <param name="databaseType">Type of database the data slot resolved to.</param>
        public static void VerifyWhitelistedDatabaseType(ISignaler signaler, string databaseType)
        {
            /*
             * A data slot signals the database specific slot with the whitelist skipped when the database type comes
             * from configuration. For MySQL and SQL Server a pinned database is no boundary, since a [table] such as
             * 'magic.tasks' or 'magic.dbo.tasks' reaches every other database on the server, hence the data slots
             * refuse them inside a whitelist, the same way their own slots can never be whitelisted.
             */
            if ((databaseType == "mysql" || databaseType == "mssql") && signaler.Peek<List<Node>>("whitelist") != null)
                throw new HyperlambdaException($"The data slots cannot use a {databaseType} database in current scope");
        }

        /// <summary>
        /// Creates a new SQL command of some type, and parametrizes it with each
        /// child node specified in the invocation node as a key/value DB parameter -
        /// For then to invoke the specified functor lambda callback.
        /// </summary>
        /// <param name="input">Node containing SQL and parameters as children.</param>
        /// <param name="connection">Database connection.</param>
        /// <param name="transaction">Database transaction, or null if there are none.</param>
        /// <param name="functor">Lambda function responsible for executing the command somehow.
        /// This will be given the actual DbCommand object, in addition to a maximum number of columns
        /// the lambda should return to caller.</param>
        public static void Execute(
            Node input,
            DbConnection connection,
            Transaction transaction,
            Action<DbCommand, long> functor)
        {
            // Making sure we dispose our command after execution.
            using (var cmd = connection.CreateCommand())
            {
                // Checking if caller supplied a [max] argument, defaulting to -1
                var max = input.Children.FirstOrDefault(x => x.Name == "max")?.GetEx<long>() ?? -1;

                // Parametrizing and decorating command.
                PrepareCommand(cmd, transaction, input);

                // Invoking lambda callback supplied by caller.
                functor(cmd, max);
            }
        }

        /// <summary>
        /// Creates a new SQL command of some type, and parametrizes it with each
        /// child node specified in the invocation node as a key/value DB parameter -
        /// For then to invoke the specified functor lambda callback.
        /// </summary>
        /// <param name="input">Node containing SQL and parameters as children.</param>
        /// <param name="connection">Database connection.</param>
        /// <param name="transaction">Database transaction, or null if there are none.</param>
        /// <param name="functor">Lambda function responsible for executing the command somehow.
        /// This will be given the actual DbCommand object, in addition to a maximum number of columns
        /// the lambda should return to caller.</param>
        /// <returns>An awaitable task.</returns>
        public static async Task ExecuteAsync(
            Node input,
            DbConnection connection,
            Transaction transaction,
            Func<DbCommand, long, Task> functor,
            CancellationToken cancellationToken = default)
        {
            using (var cmd = connection.CreateCommand())
            {
                // Checking if caller supplied a [max] argument, defaulting to -1
                var maxNode = input.Children.FirstOrDefault(x => x.Name == "max");
                var max = maxNode?.GetEx<long>() ?? -1;
                maxNode?.UnTie();

                // Parametrizing and decorating command.
                PrepareCommand(cmd, transaction, input);

                // Invoking lambda callback supplied by caller.
                CancellationTokenRegistration registration = default;
                if (cancellationToken.CanBeCanceled)
                {
                    registration = cancellationToken.Register(() =>
                    {
                        try
                        {
                            cmd.Cancel();
                        }
                        catch
                        {
                            // Best effort provider cancellation.
                        }
                    });
                }
                using var _ = registration;
                cancellationToken.ThrowIfCancellationRequested();
                await functor(cmd, max);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        /// <summary>
        /// Creates a connection string according to the arguments provided,
        /// and returns to caller.
        /// </summary>
        /// <param name="input">Node containing value trying to connect to a database</param>
        /// <param name="databaseType">Type of database adapter</param>
        /// <param name="defaultCatalogue">The default catalogue to use if no explicit database was specified</param>
        /// <param name="settings">Configuration object from where to retrieve connection string templates</param>
        /// <returns>Connection string</returns>
        public static string GetConnectionString(
            ISignaler signaler,
            IRootResolver resolver,
            Node input,
            string databaseType,
            string defaultCatalogue,
            IDataSettings settings)
        {
            var connectionString = input.Value == null ? null : input.GetEx<string>();

            // Checking if this is a "generic connection string".
            if (string.IsNullOrEmpty(connectionString))
            {
                var generic = settings.ConnectionString("generic", databaseType);
                connectionString = generic.Replace(DatabasePlaceholder, defaultCatalogue);
            }
            else if (connectionString.StartsWith('[') && connectionString.EndsWith(']'))
            {
                connectionString = connectionString.Substring(1, connectionString.Length - 2);
                if (connectionString.Contains('|'))
                {
                    var segments = connectionString.Split('|');
                    if (segments.Length != 2)
                        throw new HyperlambdaException($"I don't understand '{connectionString}' as a connection string");
                    var generic = settings.ConnectionString(segments[0], databaseType);
                    connectionString = generic.Replace(DatabasePlaceholder, VerifyDatabaseName(signaler, segments[1]));
                }
                else
                {
                    var generic = settings.ConnectionString("generic", databaseType);
                    connectionString = generic.Replace(DatabasePlaceholder, VerifyDatabaseName(signaler, connectionString));
                }
            }
            else if (!connectionString.Contains(';') && !connectionString.Contains(':'))
            {
                var generic = settings.ConnectionString("generic", databaseType);
                connectionString = generic.Replace(DatabasePlaceholder, VerifyDatabaseName(signaler, connectionString));
            }
            else if (signaler.Peek<List<Node>>("whitelist") != null)
            {
                /*
                 * A value containing ';' or ':' is a RAW connection string, used verbatim, which
                 * would let sandboxed code reach any server or any file on disk regardless of how
                 * its pin was written. Sandboxed code may name a database, never supply a
                 * connection string.
                 */
                throw new HyperlambdaException("A connection string is not a legal database name in current scope");
            }
            if (databaseType == "sqlite")
                connectionString = connectionString.Replace("files/data/", resolver.DynamicFiles + "data/");
            return connectionString;
        }

        /// <summary>
        /// Returns true if invocation wants to retrieve multiple result sets.
        /// </summary>
        /// <param name="input">Node containing value trying to connect to a database</param>
        /// <returns>True if caller wants to have multiple result sets returned</returns>
        public static bool HasMultipleResultSets(Node input)
        {
            var mrsNode = input.Children.FirstOrDefault(x => x.Name == "multiple-result-sets");
            var multipleResultSets = mrsNode?.GetEx<bool>() ?? false;
            mrsNode?.UnTie();
            return multipleResultSets;
        }

        /// <summary>
        /// Builds one result record and puts into specified parentNode from data reader
        /// </summary>
        /// <param name="reader">Data reader to retrieve fields from</param>
        /// <param name="parentNode">Node where to return result</param>
        /// <param name="max">Maximum number of records to return</param>
        /// <param name="converter">Optional method to convert individual values</param>
        /// <returns>True if we should continue building the next result, false otherwise</returns>
        public static bool BuildResultRow(DbDataReader reader, Node parentNode, ref long max, Func<object, object> converter = null)
        {
            if (max != -1 && max-- == 0)
                return false; // Reached maximum limit

            var rowNode = new Node();
            for (var idxCol = 0; idxCol < reader.FieldCount; idxCol++)
            {
                var colNode = new Node(
                    reader.GetName(idxCol),
                    converter == null ? Converter.GetValue(reader[idxCol]) : converter(reader[idxCol]));
                rowNode.Add(colNode);
            }
            parentNode.Add(rowNode);
            return true;
        }

        #region [ -- Private helper methods -- ]

        /*
         * Helper method to parametrize command with SQL parameters, in addition to
         * decorating command with the specified transaction, if any.
         */
        static void PrepareCommand(
            DbCommand cmd, 
            Transaction transaction, 
            Node input)
        {
            // Associating transaction with command.
            if (transaction != null)
                cmd.Transaction = transaction.Value;

            // Retrieves the command text.
            cmd.CommandText = input.GetEx<string>();

            // Applying "generous" timeout. (5 minutes!)
            cmd.CommandTimeout = 300;

            // Applies the parameters, if any.
            foreach (var idxPar in input.Children)
            {
                var par = cmd.CreateParameter();
                par.ParameterName = idxPar.Name;
                par.Value = idxPar.GetEx<object>() ?? DBNull.Value;
                cmd.Parameters.Add(par);
            }

            // Making sure we clean nodes before invoking lambda callback.
            input.Value = null;
            input.Clear();
        }

        #endregion
    }
}
