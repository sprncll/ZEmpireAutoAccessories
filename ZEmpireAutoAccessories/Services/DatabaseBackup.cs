using System.Text.Json;
using Microsoft.Data.SqlClient;
using ZEmpireAutoAccessories.Models;

namespace ZEmpireAutoAccessories.Services
{
    /// <summary>The "Backup" section of appsettings.json.</summary>
    public class BackupOptions
    {
        /// <summary>Off stops the nightly backup. "Back up now" still works.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>The hour, Philippine time, from which the night's backup is due (0-23).</summary>
        public int Hour { get; set; } = 2;

        /// <summary>
        /// A folder ON THE SQL SERVER machine. Empty uses the server's own
        /// backup folder, which its service account can always write to.
        /// </summary>
        public string? Folder { get; set; }

        /// <summary>Backups older than this are deleted, when the app can see the folder.</summary>
        public int KeepDays { get; set; } = 14;
    }

    public record BackupEntry(DateTime At, bool Ok, string? File, string Message, bool Automatic);

    /// <summary>
    /// Backs the database up to a .bak file with BACKUP DATABASE, and keeps a
    /// short record of each attempt in App_Data/backup-log.json so the page can
    /// show them even where the host does not let the app read msdb.
    ///
    /// BACKUP writes on the machine SQL Server runs on, as SQL Server's own
    /// service account. Locally that is this PC. On shared hosting the
    /// statement is usually refused - the host takes its own backups, from
    /// its control panel - and the page says so rather than failing.
    /// </summary>
    public class DatabaseBackup
    {
        private static readonly SemaphoreSlim Gate = new(1, 1);
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

        private readonly string _connection;
        private readonly string _logFile;
        private readonly ILogger<DatabaseBackup> _log;
        private readonly object _fileLock = new();

        public BackupOptions Options { get; }

        public DatabaseBackup(IConfiguration config, IWebHostEnvironment env, ILogger<DatabaseBackup> log)
        {
            _connection = config.GetConnectionString("DefaultConnection") ?? "";
            Options = config.GetSection("Backup").Get<BackupOptions>() ?? new BackupOptions();
            Options.Hour = Math.Clamp(Options.Hour, 0, 23);
            _logFile = Path.Combine(env.ContentRootPath, "App_Data", "backup-log.json");
            _log = log;
        }

        public string DatabaseName => new SqlConnectionStringBuilder(_connection).InitialCatalog;

        public List<BackupEntry> History()
        {
            lock (_fileLock)
            {
                try
                {
                    if (!File.Exists(_logFile)) return new();
                    return JsonSerializer.Deserialize<List<BackupEntry>>(File.ReadAllText(_logFile)) ?? new();
                }
                catch
                {
                    return new();
                }
            }
        }

        private void Remember(BackupEntry entry)
        {
            lock (_fileLock)
            {
                try
                {
                    var list = History();
                    list.Insert(0, entry);
                    Directory.CreateDirectory(Path.GetDirectoryName(_logFile)!);
                    File.WriteAllText(_logFile, JsonSerializer.Serialize(list.Take(60).ToList(), Json));
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Could not write {File}", _logFile);
                }
            }
        }

        /// <summary>
        /// Whether tonight's backup is still owed: it is past the hour, and
        /// nothing has been tried since the hour last came round. A site that
        /// was asleep at 2am catches up the first time it wakes after.
        /// </summary>
        public bool Due(DateTime nowPh)
        {
            var slot = nowPh.Date.AddHours(Options.Hour);
            if (nowPh < slot) slot = slot.AddDays(-1);
            var last = History().Where(h => h.Automatic).Select(h => (DateTime?)h.At).FirstOrDefault();
            return last == null || last < slot;
        }

        /// <summary>The folder backups go to, as SQL Server sees it.</summary>
        public async Task<string?> Folder(CancellationToken ct = default)
        {
            if (!string.IsNullOrWhiteSpace(Options.Folder)) return Options.Folder.Trim();
            try
            {
                await using var conn = new SqlConnection(_connection);
                await conn.OpenAsync(ct);
                await using var cmd = new SqlCommand("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400))", conn);
                return await cmd.ExecuteScalarAsync(ct) as string;
            }
            catch
            {
                return null;
            }
        }

        public async Task<BackupEntry> Run(bool automatic, CancellationToken ct = default)
        {
            if (!await Gate.WaitAsync(0, ct))
                return new BackupEntry(PhTime.Now, false, null, "A backup is already running.", automatic);

            try
            {
                var db = DatabaseName;
                var folder = await Folder(ct);
                if (string.IsNullOrWhiteSpace(folder))
                {
                    var none = new BackupEntry(PhTime.Now, false, null,
                        "No backup folder: set Backup:Folder in appsettings.json.", automatic);
                    Remember(none);
                    return none;
                }

                var sep = folder.Contains('\\') ? '\\' : '/';
                var file = folder.TrimEnd('\\', '/') + sep + $"{db}_{PhTime.Now:yyyyMMdd_HHmm}.bak";

                await using var conn = new SqlConnection(_connection);
                await conn.OpenAsync(ct);
                // A full copy, overwriting a file of the same minute. No
                // COMPRESSION: SQL Express refuses it.
                await using var cmd = new SqlCommand(
                    "BACKUP DATABASE @db TO DISK = @file WITH INIT, CHECKSUM, NAME = @name", conn)
                { CommandTimeout = 900 };
                cmd.Parameters.AddWithValue("@db", db);
                cmd.Parameters.AddWithValue("@file", file);
                cmd.Parameters.AddWithValue("@name", (automatic ? "Nightly" : "Manual") + " backup from the app");
                await cmd.ExecuteNonQueryAsync(ct);

                var pruned = Prune(folder, db);
                var ok = new BackupEntry(PhTime.Now, true, file,
                    pruned > 0 ? $"Done. Removed {pruned} older than {Options.KeepDays} days." : "Done.", automatic);
                Remember(ok);
                _log.LogInformation("Backed up {Db} to {File}", db, file);
                return ok;
            }
            catch (Exception ex) when (ex is SqlException or InvalidOperationException)
            {
                var msg = ex is SqlException { Number: 262 or 3201 or 15247 }
                    ? "SQL Server refused: " + ex.Message +
                      " On shared hosting, use the host's own database backup in its control panel."
                    : ex.Message;
                var failed = new BackupEntry(PhTime.Now, false, null, msg, automatic);
                Remember(failed);
                _log.LogWarning(ex, "Backup failed");
                return failed;
            }
            finally
            {
                Gate.Release();
            }
        }

        /// <summary>
        /// Deletes this database's old backups, when SQL Server and this app
        /// are on the same machine and the app can see the folder. Otherwise
        /// it leaves them: it cannot reach them.
        /// </summary>
        private int Prune(string folder, string db)
        {
            if (Options.KeepDays <= 0) return 0;
            try
            {
                if (!Directory.Exists(folder)) return 0;
                var cutoff = DateTime.Now.AddDays(-Options.KeepDays);
                var n = 0;
                foreach (var f in Directory.EnumerateFiles(folder, db + "_*.bak"))
                {
                    if (File.GetLastWriteTime(f) < cutoff)
                    {
                        File.Delete(f);
                        n++;
                    }
                }
                return n;
            }
            catch (Exception ex)
            {
                _log.LogInformation(ex, "Could not prune old backups in {Folder}", folder);
                return 0;
            }
        }
    }

    /// <summary>Takes the nightly backup. Checks every quarter hour whether one is owed.</summary>
    public class NightlyBackup : BackgroundService
    {
        private readonly DatabaseBackup _backup;
        private readonly ILogger<NightlyBackup> _log;

        public NightlyBackup(DatabaseBackup backup, ILogger<NightlyBackup> log)
        {
            _backup = backup;
            _log = log;
        }

        protected override async Task ExecuteAsync(CancellationToken stopping)
        {
            if (!_backup.Options.Enabled) return;

            try { await Task.Delay(TimeSpan.FromMinutes(1), stopping); }
            catch (OperationCanceledException) { return; }

            while (!stopping.IsCancellationRequested)
            {
                try
                {
                    // Failed attempts count too: a host that refuses BACKUP is
                    // asked once a night, not every quarter hour.
                    if (_backup.Due(PhTime.Now))
                        await _backup.Run(automatic: true, stopping);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _log.LogWarning(ex, "Nightly backup check failed");
                }

                try { await Task.Delay(TimeSpan.FromMinutes(15), stopping); }
                catch (OperationCanceledException) { return; }
            }
        }
    }
}
