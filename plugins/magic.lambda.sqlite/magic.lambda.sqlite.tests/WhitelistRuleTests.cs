/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using Xunit;
using magic.signals.services;
using magic.signals.contracts;
using magic.lambda.sqlite;

namespace magic.lambda.sqlite.tests
{
    public class WhitelistRuleTests
    {
        /*
         * The database is the boundary of a [whitelist], so a vocabulary has to pin [sqlite.connect] to one, since an
         * entry without a value would grant every database, the magic database included.
         */
        [Fact]
        public void ConnectMustBePinned()
        {
            var signals = new SignalsProvider(typeof(Connect).Assembly.GetTypes());
            Assert.True(signals.IsWhitelistable("sqlite.connect"));
            Assert.True(signals.RequiresPin("sqlite.connect"));
        }
    }
}
