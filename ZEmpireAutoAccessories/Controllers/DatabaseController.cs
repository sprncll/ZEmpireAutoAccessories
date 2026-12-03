using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZEmpireAutoAccessories.Services;

namespace ZEmpireAutoAccessories.Controllers
{
    /// <summary>
    /// Administration -> Database: which schema scripts this database still
    /// needs, running them, and its backups. Admin only - it changes the
    /// database itself.
    /// </summary>
    [Authorize(Roles = "Admin")]
    public class DatabaseController : Controller
    {
        private readonly DatabaseScripts _scripts;
        private readonly DatabaseBackup _backup;

        public DatabaseController(DatabaseScripts scripts, DatabaseBackup backup)
        {
            _scripts = scripts;
            _backup = backup;
        }

        public class DatabasePage
        {
            public string DatabaseName { get; set; } = "";
            public List<SchemaScriptState> Scripts { get; set; } = new();
            public List<ScriptRun> Ran { get; set; } = new();
            public BackupOptions Backup { get; set; } = new();
            public string? BackupFolder { get; set; }
            public List<BackupEntry> Backups { get; set; } = new();
        }

        // GET: Database
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var page = new DatabasePage
            {
                DatabaseName = _scripts.DatabaseName,
                Scripts = await _scripts.States(ct),
                Backup = _backup.Options,
                BackupFolder = await _backup.Folder(ct),
                Backups = _backup.History(),
            };
            if (TempData["Ran"] is string ran)
                page.Ran = System.Text.Json.JsonSerializer.Deserialize<List<ScriptRun>>(ran) ?? new();
            return View(page);
        }

        // GET: Database/Script?file=AddStockLedger.sql - read before running.
        public IActionResult Script(string file)
        {
            if (DatabaseScripts.All.All(s => s.File != file)) return NotFound();
            var text = DatabaseScripts.Text(file);
            if (text == null) return NotFound();
            return Content(text, "text/plain; charset=utf-8");
        }

        // POST: Database/Run - one script, or every missing one when file is empty.
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Run(string? file, CancellationToken ct)
        {
            var runs = new List<ScriptRun>();
            if (!string.IsNullOrEmpty(file))
            {
                runs.Add(await _scripts.Run(file, ct));
            }
            else
            {
                foreach (var s in (await _scripts.States(ct)).Where(s => s.Applied == false))
                {
                    var r = await _scripts.Run(s.Script.File, ct);
                    runs.Add(r);
                    // Later scripts may lean on this one: stop rather than
                    // pile errors on top of the first.
                    if (!r.Ok) break;
                }
            }

            // TempData rides in a cookie: keep the end of long output, where
            // an error would be.
            TempData["Ran"] = System.Text.Json.JsonSerializer.Serialize(runs.Select(r =>
                r with { Output = r.Output.Length > 1200 ? "…" + r.Output[^1200..] : r.Output }).ToList());
            return RedirectToAction(nameof(Index));
        }

        // POST: Database/Backup
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Backup(CancellationToken ct)
        {
            await _backup.Run(automatic: false, ct);
            return RedirectToAction(nameof(Index), null, "backups");
        }
    }
}
