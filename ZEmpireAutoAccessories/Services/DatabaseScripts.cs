using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Data;

namespace ZEmpireAutoAccessories.Services
{
    /// <summary>One script in Database/ that changes the schema.</summary>
    /// <param name="File">The file name in Database/.</param>
    /// <param name="Title">What it turns on, in the shop's words.</param>
    /// <param name="Check">A query returning 1 once the script has been run.</param>
    public record SchemaScript(string File, string Title, string Check);

    public record SchemaScriptState(SchemaScript Script, bool? Applied, string? Problem);

    public record ScriptRun(string File, bool Ok, string Output);

    /// <summary>
    /// The schema scripts in Database/, whether each has been run on the
    /// database this app is connected to, and running the ones that have not.
    ///
    /// The scripts are built into the app (see the csproj), so the published
    /// site carries the same scripts as the code it runs, and a script is never
    /// run that the code does not know about. Each script already checks before
    /// it changes anything, so running one twice does nothing; the check here
    /// only decides what the page shows as missing.
    ///
    /// The seed, audit and find scripts are left out on purpose: they change
    /// prices or only report, and are for a person to read and run by hand.
    /// </summary>
    public class DatabaseScripts
    {
        // In the order they were written: a later one may lean on an earlier.
        public static readonly IReadOnlyList<SchemaScript> All = new SchemaScript[]
        {
            new("AllowDownPayments.sql",
                "Service invoices can hold a down payment (less than the total)",
                // NULL - "cannot tell" - when the login may not read the
                // constraint's text.
                @"SELECT MAX(CASE WHEN definition LIKE N'%CASE%' THEN 1 WHEN definition IS NULL THEN NULL ELSE 0 END)
                  FROM sys.check_constraints
                  WHERE name = N'CK_ServiceInvoice_Math' AND parent_object_id = OBJECT_ID(N'sales.ServiceInvoice')"),
            new("AddPanelToSalesDetail.sql",
                "Counter sales of film priced by vehicle class and panel",
                "SELECT CASE WHEN COL_LENGTH(N'sales.SalesDetail', N'PanelID') IS NULL THEN 0 ELSE 1 END"),
            new("AddShadeToSalesDetail.sql",
                "Counter sales of tint remember the shade sold",
                "SELECT CASE WHEN COL_LENGTH(N'sales.SalesDetail', N'ShadeID') IS NULL THEN 0 ELSE 1 END"),
            new("CreateVehicleModelGuide.sql",
                "Vehicle model guide (which class a brand and model falls under)",
                "SELECT CASE WHEN OBJECT_ID(N'crm.VehicleModelGuide', N'U') IS NULL THEN 0 ELSE 1 END"),
            new("AddInvoicePayments.sql",
                "Each invoice payment recorded on the day it is taken",
                "SELECT CASE WHEN OBJECT_ID(N'sales.ServiceInvoicePayment', N'U') IS NULL THEN 0 ELSE 1 END"),
            new("AddActivityLog.sql",
                "Activity Log: who changed what",
                "SELECT CASE WHEN OBJECT_ID(N'sec.ActivityLog', N'U') IS NULL THEN 0 ELSE 1 END"),
            new("AddReorderLevels.sql",
                "Each product's own low-stock level",
                "SELECT CASE WHEN OBJECT_ID(N'inv.ProductReorderLevel', N'U') IS NULL THEN 0 ELSE 1 END"),
            new("AddChecklistPanels.sql",
                "Vehicle checklist: left and right panels on their own",
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM cat.Panel WHERE PanelName = N'Front Window Left') THEN 1 ELSE 0 END"),
            new("AddStockLedger.sql",
                "Inventory: reasons, unit costs, suppliers and deliveries",
                "SELECT CASE WHEN OBJECT_ID(N'inv.TransactionInfo', N'U') IS NULL THEN 0 ELSE 1 END"),
        };

        // One person at a time: two admins pressing Run together would only
        // race each other through the same checks.
        private static readonly SemaphoreSlim Gate = new(1, 1);

        private readonly ApplicationDbContext _db;
        private readonly SchemaStatus _schema;
        private readonly ILogger<DatabaseScripts> _log;

        public DatabaseScripts(ApplicationDbContext db, SchemaStatus schema, ILogger<DatabaseScripts> log)
        {
            _db = db;
            _schema = schema;
            _log = log;
        }

        public string DatabaseName => _db.Database.GetDbConnection().Database;

        /// <summary>The text of a script as built into the app, or null if it is not there.</summary>
        public static string? Text(string file)
        {
            var asm = typeof(DatabaseScripts).Assembly;
            using var stream = asm.GetManifestResourceStream("Database." + file);
            if (stream == null) return null;
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }

        public async Task<List<SchemaScriptState>> States(CancellationToken ct = default)
        {
            var list = new List<SchemaScriptState>();
            await using var conn = Open();
            try
            {
                await conn.OpenAsync(ct);
            }
            catch (Exception ex)
            {
                return All.Select(s => new SchemaScriptState(s, null, "Cannot reach the database: " + ex.Message)).ToList();
            }

            foreach (var s in All)
            {
                try
                {
                    await using var cmd = new SqlCommand(s.Check, conn);
                    var v = await cmd.ExecuteScalarAsync(ct);
                    list.Add(v is null or DBNull
                        ? new SchemaScriptState(s, null, "This login cannot tell whether it has been run.")
                        : new SchemaScriptState(s, Convert.ToInt32(v) == 1, null));
                }
                catch (SqlException ex)
                {
                    // A check that cannot run usually means the table it looks
                    // in is not there either - which is "not run yet".
                    list.Add(new SchemaScriptState(s, false, ex.Message));
                }
            }
            return list;
        }

        /// <summary>
        /// Splits a script into the batches SSMS would send: GO on a line of
        /// its own ends one. USE lines are dropped, so a script always runs on
        /// the database this app is connected to - the hosted copy has a
        /// different name from the local one.
        /// </summary>
        public static List<string> Batches(string script)
        {
            var batches = new List<string>();
            var current = new StringBuilder();
            foreach (var raw in script.Replace("\r\n", "\n").Split('\n'))
            {
                if (Regex.IsMatch(raw, @"^\s*GO\s*(--.*)?$", RegexOptions.IgnoreCase))
                {
                    Flush();
                    continue;
                }
                if (Regex.IsMatch(raw, @"^\s*USE\s+\[?\w+\]?\s*;?\s*(--.*)?$", RegexOptions.IgnoreCase))
                    continue;
                current.Append(raw).Append('\n');
            }
            Flush();
            return batches;

            void Flush()
            {
                var text = current.ToString();
                if (!string.IsNullOrWhiteSpace(StripComments(text)))
                    batches.Add(text);
                current.Clear();
            }
        }

        private static string StripComments(string sql) =>
            Regex.Replace(Regex.Replace(sql, @"/\*.*?\*/", "", RegexOptions.Singleline), @"--[^\n]*", "");

        /// <summary>Runs one script, batch by batch, stopping at the first error.</summary>
        public async Task<ScriptRun> Run(string file, CancellationToken ct = default)
        {
            if (All.All(s => s.File != file))
                return new ScriptRun(file, false, "Not a schema script this app knows.");

            var text = Text(file);
            if (text == null)
                return new ScriptRun(file, false, "The script is not built into this copy of the app.");

            await Gate.WaitAsync(ct);
            var output = new StringBuilder();
            try
            {
                await using var conn = Open();
                conn.InfoMessage += (_, e) =>
                {
                    foreach (SqlError m in e.Errors) output.AppendLine(m.Message);
                };
                await conn.OpenAsync(ct);

                var batches = Batches(text);
                for (var i = 0; i < batches.Count; i++)
                {
                    await using var cmd = new SqlCommand(batches[i], conn) { CommandTimeout = 300 };
                    // Drain any result sets the script SELECTs for a person
                    // reading it in SSMS; the PRINTs are what is kept.
                    await using var reader = await cmd.ExecuteReaderAsync(ct);
                    while (await reader.NextResultAsync(ct)) { }
                }

                _log.LogInformation("Ran {File} on {Db}", file, conn.Database);
                return new ScriptRun(file, true, output.ToString().Trim());
            }
            catch (SqlException ex)
            {
                _log.LogWarning(ex, "Running {File} failed", file);
                output.AppendLine().Append("Stopped: ").Append(ex.Message);
                return new ScriptRun(file, false, output.ToString().Trim());
            }
            finally
            {
                Gate.Release();
                // The screens that ask whether a table is there ask again now.
                _schema.Forget();
            }
        }

        private SqlConnection Open() => new(_db.Database.GetConnectionString());
    }
}
