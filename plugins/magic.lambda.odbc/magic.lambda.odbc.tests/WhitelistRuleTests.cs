/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using Xunit;
using magic.signals.services;
using magic.signals.contracts;
using magic.lambda.odbc;

namespace magic.lambda.odbc.tests
{
    public class WhitelistRuleTests
    {
        /*
         * The database is the boundary of a [whitelist], so a vocabulary has to pin [odbc.connect] to one, since an
         * entry without a value would grant every database, the magic database included.
         */
        [Fact]
        public void ConnectMustBePinned()
        {
            var signals = new SignalsProvider(typeof(Connect).Assembly.GetTypes());
            Assert.True(signals.IsWhitelistable("odbc.connect"));
            Assert.True(signals.RequiresPin("odbc.connect"));
        }
    }
}
