/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Threading.Tasks;
using magic.node;
using magic.signals.contracts;
using magic.data.common.helpers;
using magic.lambda.odbc.helpers;
using magic.data.common.contracts;

namespace magic.lambda.odbc
{
    /// <summary>
    /// [odbc.connect] slot for connecting to an ODBC database server instance.
    /// </summary>
    [Slot(
        Name = "odbc.connect",
        // The database is the boundary of a [whitelist], so an entry without one would grant every database, the magic database included.
        PinRequired = true,
        Description = "Opens a ODBC connection",
        ValueKind = "connection-string",
        ValueDescription = "Optional ODBC connection string override; ODBC does not use the database-name shorthand supported by other database providers",
        ValueRequired = false,
        ValueMode = SlotValueMode.ValueOrExpression,
        ReturnsMode = SlotReturnsMode.None,
        ProvidesScope = "odbc.connection",
        ScopeDescription = "Creates an open ODBC connection scope for odbc.* slots",
        SignatureType = typeof(global::magic.data.common.signatures.DbConnectSignature))]
    public class Connect : ISlotAsync
    {
        readonly IDataSettings _settings;

        /// <summary>
        /// Creates a new instance of your class.
        /// </summary>
        /// <param name="settings">Configuration object.</param>
        public Connect(IDataSettings settings)
        {
            _settings = settings;
        }

        /// <summary>
        /// Handles the signal for the class.
        /// </summary>
        /// <param name="signaler">Signaler used to signal the slot.</param>
        /// <param name="input">Root node for invocation.</param>
        /// <returns>An awaitable task.</returns>
        public async Task SignalAsync(ISignaler signaler, Node input)
        {
            using (var connection = new OdbcConnectionWrapper(
                Executor.GetConnectionString(
                        signaler,
                    null,
                    input,
                    "odbc",
                    null,
                    _settings)))
            {
                await signaler.ScopeAsync(
                    "odbc.connect",
                    connection,
                    async () => await signaler.SignalAsync("eval", input, skipWhitelist: true));
                input.Value = null;
            }
        }
    }
}
