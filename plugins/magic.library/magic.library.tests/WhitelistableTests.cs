/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;
using magic.signals.contracts;

namespace magic.library.tests
{
    /*
     * magic.library references every plugin, which makes it the one place the slots declaring that a [whitelist] can
     * never name them can be checked together. A new slot is whitelistable unless its author says otherwise, so
     * whoever adds a slot that hands a sandboxed caller the host itself, and whoever removes such a declaration,
     * has to change this list on purpose. Every git slot is on it, since the ones that talk to a remote take caller-supplied remotes, refspecs, branches and URLs,
     * which git reads as options, and [--upload-pack] and [--receive-pack] run a command, and the rest read or rewrite any repository the server can reach,
     * and so are the GitHub slots, which act with the server's token. The slots that read the server's log can't be granted either, since a log can carry stack traces and context
     * that only the host should see. The [io] slots that change the file system are on it too, since a sandbox that has to
     * write a file executes a file that does, pinned by name, rather than being handed the ability itself. The same goes for every [tasks] slot, since a task is code the server runs later. So are the raw SQL slots, [select], [scalar] and [execute] for [data] and every dialect, since a pinned [data.connect] only picks the database the connection opens, while SQL text reaches every other database the login can, through ATTACH, cross-database names or the engine's own functions - a sandbox gets [data.read], [data.create], [data.update] and [data.delete] instead, which build their own SQL. Every [mysql] and [mssql] slot is on it too, since a [table] such as 'magic.tasks' reaches another database on the same server, so a pinned connect is no boundary for them. The [cache] slots are on it too, since there is one cache for the whole server, and it holds other users' AI chat sessions and logins in progress. So is [auth.token.verify], since it fetches keys from whatever issuer the caller's token names, which makes the server request any URL, and [execution.throttle.create] and [execution.kill], since they replace or delete the server's own throttles, such as the login rate limits, and cancel any execution on the server. [sqlite.backup] is on it since it overwrites any file in the data folder, the magic database included. Notice, [python.execute] is also never whitelistable, but the python
     * plugin is referenced by the backend and not by magic.library, so it can't be checked here.
     */
    public class WhitelistableTests
    {
        static readonly string[] NeverWhitelistable =
        [
            "auth.ticket.create",
            "auth.token.verify",
            "cache.clear",
            "cache.count",
            "cache.get",
            "cache.list",
            "cache.set",
            "cache.try-get",
            "config.get",
            "config.load",
            "config.save",
            "config.section",
            "data.execute",
            "data.scalar",
            "data.select",
            "execution.kill",
            "execution.throttle.create",
            "function",
            "git.branch.list",
            "git.checkout",
            "git.clone-repo",
            "git.commit",
            "git.create-repo",
            "git.delete-repo",
            "git.diff",
            "git.fetch",
            "git.log",
            "git.merge",
            "git.pull",
            "git.push",
            "git.remote.add",
            "git.restore",
            "git.status",
            "github.repo.create",
            "github.repo.delete",
            "github.repo.list",
            "io.file.copy",
            "io.file.delete",
            "io.file.move",
            "io.file.patch",
            "io.file.save",
            "io.file.save.binary",
            "io.file.unzip",
            "io.folder.copy",
            "io.folder.create",
            "io.folder.delete",
            "io.folder.move",
            "io.stream.save-file",
            "log.capabilities",
            "log.count",
            "log.get",
            "log.query",
            "log.timeshift",
            "mssql.connect",
            "mssql.create",
            "mssql.delete",
            "mssql.execute",
            "mssql.execute-batch",
            "mssql.read",
            "mssql.scalar",
            "mssql.select",
            "mssql.transaction.commit",
            "mssql.transaction.create",
            "mssql.transaction.rollback",
            "mssql.update",
            "mysql.connect",
            "mysql.create",
            "mysql.delete",
            "mysql.execute",
            "mysql.read",
            "mysql.scalar",
            "mysql.select",
            "mysql.transaction.commit",
            "mysql.transaction.create",
            "mysql.transaction.rollback",
            "mysql.update",
            "odbc.execute",
            "odbc.scalar",
            "odbc.select",
            "pgsql.execute",
            "pgsql.scalar",
            "pgsql.select",
            "puppeteer.click",
            "puppeteer.close",
            "puppeteer.connect",
            "puppeteer.content",
            "puppeteer.evaluate",
            "puppeteer.fill",
            "puppeteer.goto",
            "puppeteer.press",
            "puppeteer.screenshot",
            "puppeteer.select",
            "puppeteer.title",
            "puppeteer.type",
            "puppeteer.url",
            "puppeteer.wait-for-selector",
            "puppeteer.wait-for-url",
            "save-file",
            "slots.create",
            "slots.delete",
            "sqlite.backup",
            "sqlite.execute",
            "sqlite.load-extension",
            "sqlite.scalar",
            "sqlite.select",
            "system.compile",
            "system.execute",
            "system.plugin.execute",
            "system.plugin.list",
            "system.plugin.load",
            "system.plugin.unload",
            "tasks.count",
            "tasks.create",
            "tasks.delete",
            "tasks.execute",
            "tasks.get",
            "tasks.list",
            "tasks.schedule",
            "tasks.schedule.delete",
            "tasks.update",
        ];

        /*
         * The slots a [whitelist] can only name with a pin, since their argument is their security boundary and an
         * entry without a value grants them for every argument. The file and folder reading slots are on it since
         * the path they read is their security boundary, the [http] verbs since a URL pin is theirs, and the database connect slots since the database is theirs.
         */
        static readonly string[] MustBePinned =
        [
            "data.connect",
            "execute-file",
            "http.delete",
            "http.get",
            "http.patch",
            "http.post",
            "http.put",
            "io.file.execute",
            "io.file.exists",
            "io.file.list",
            "io.file.list-recursively",
            "io.file.load",
            "io.file.load-recursively",
            "io.file.load.binary",
            "io.file.mixin",
            "io.file.search",
            "io.folder.exists",
            "io.folder.list",
            "io.folder.list-recursively",
            "io.stream.open-file",
            "load-file",
            "odbc.connect",
            "pgsql.connect",
            "sqlite.connect",
        ];

        static string[] Declaring(Func<SlotAttribute, bool> declares)
        {
            // Plugins are only loaded once something needs them, so loading them all, the way Magic does at startup.
            var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(x => x.Location).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var idx in Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "magic.*.dll").Where(x => !loaded.Contains(x)))
            {
                Assembly.LoadFrom(idx);
            }
            return AppDomain.CurrentDomain.GetAssemblies()
                .Where(x => !x.IsDynamic && x.FullName.StartsWith("magic.", StringComparison.Ordinal) && !x.FullName.Contains(".tests"))
                .SelectMany(x => x.GetTypes())
                .SelectMany(x => x.GetCustomAttributes(true).OfType<SlotAttribute>())
                .Where(declares)
                .Select(x => x.Name)
                .Order(StringComparer.Ordinal)
                .ToArray();
        }

        [Fact]
        public void OnlyTheExpectedSlotsDeclareThemselvesNotWhitelistable()
        {
            Assert.Equal(NeverWhitelistable, Declaring(x => !x.Whitelistable));
        }

        [Fact]
        public void OnlyTheExpectedSlotsDeclareThatTheyMustBePinned()
        {
            Assert.Equal(MustBePinned, Declaring(x => x.PinRequired));
        }
    }
}
