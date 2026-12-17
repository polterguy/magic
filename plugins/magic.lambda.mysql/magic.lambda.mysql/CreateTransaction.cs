/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Threading.Tasks;
using magic.node;
using magic.signals.contracts;
using magic.lambda.mysql.helpers;
using Help = magic.data.common.helpers;

namespace magic.lambda.mysql
{
    /// <summary>
    /// [mysql.transaction.create] slot for creating a new MySQL database transaction.
    /// </summary>
    [Slot(
        Name = "mysql.transaction.create",
        Whitelistable = false,
        Description = "Creates a MySQL transaction",
        ReturnsMode = SlotReturnsMode.None,
        RequiresScope = "mysql.connection",
        ScopeDescription = "Requires an open MySQL connection created by [mysql.connect]",
        ProvidesScope = "mysql.transaction",
        ScopeRequiresStrictExit = true,
        SignatureType = typeof(global::magic.data.common.signatures.DbConnectSignature))]
    public class CreateTransaction : ISlotAsync
    {
        /// <summary>
        /// Handles the signal for the class.
        /// </summary>
        /// <param name="signaler">Signaler used to signal the slot.</param>
        /// <param name="input">Root node for invocation.</param>
        /// <returns>An awaitable task.</returns>
        public async Task SignalAsync(ISignaler signaler, Node input)
        {
            await signaler.ScopeAsync(
                "mysql.transaction",
                new Help.Transaction(signaler, signaler.Peek<MySqlConnectionWrapper>("mysql.connect").Connection),
                async () => await signaler.SignalAsync("eval", input, skipWhitelist: true));
        }
    }
}
