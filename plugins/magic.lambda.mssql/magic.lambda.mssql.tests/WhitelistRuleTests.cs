/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System.Linq;
using Xunit;
using magic.signals.services;
using magic.signals.contracts;
using magic.lambda.mssql;

namespace magic.lambda.mssql.tests
{
    public class WhitelistRuleTests
    {
        /*
         * A pinned database is no boundary for SQL Server, since a [table] can name another database on the same server,
         * such as the magic database and its tasks table. Hence a [whitelist] can never grant any of its slots.
         */
        [Fact]
        public void NoSlotCanBeWhitelisted()
        {
            var types = typeof(Connect).Assembly.GetTypes();
            var signals = new SignalsProvider(types);
            var names = types
                .SelectMany(x => x.GetCustomAttributes(typeof(SlotAttribute), false).OfType<SlotAttribute>())
                .Select(x => x.Name)
                .Where(x => x.StartsWith("mssql."))
                .ToList();

            Assert.Contains("mssql.connect", names);
            Assert.Contains("mssql.update", names);
            Assert.All(names, x => Assert.False(signals.IsWhitelistable(x), $"[{x}] can be whitelisted"));
        }
    }
}
