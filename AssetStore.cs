using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TrackDeck;

internal sealed record Asset(string Tag, string Name, string Category, string Location,
    string AssignedTo = "", string RepairNote = "", Dictionary<string, string>? Labels = null)
{
    public string Status => RepairNote.Length > 0 ? "Under maintenance"
        : AssignedTo.Length > 0 ? "Assigned" : "Available";
}

internal sealed class AssetStore(string directory, TrackDeckClock clock, string? legacyDirectory = null)
{
    private bool _initialized;
    private string Legacy => legacyDirectory ?? directory;

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(directory);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "trackdeck.db"), ForeignKeys = true, DefaultTimeout = 3
        }.ToString());
        try
        {
            connection.Open();
            if (!_initialized)
            {
                using var transaction = connection.BeginTransaction(deferred: false);
                using var version = connection.CreateCommand();
                version.Transaction = transaction;
                version.CommandText = "PRAGMA user_version";
                long current = (long)version.ExecuteScalar()!;
                if (current == 0)
                {
                    using var schema = typeof(AssetStore).Assembly.GetManifestResourceStream("TrackDeck.schema.sql")!;
                    using var reader = new StreamReader(schema);
                    new Session(connection, transaction).Run(reader.ReadToEnd());
                    Import(new Session(connection, transaction));
                }
                else if (current != 1)
                    throw new InvalidOperationException("This database version is not supported.");
                transaction.Commit();
                _initialized = true;
            }
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private void Import(Session db)
    {
        string assetsPath = Path.Combine(Legacy, "assets.json");
        bool hasLegacy = File.Exists(assetsPath);
        Asset[] assets = hasLegacy
            ? JsonSerializer.Deserialize<Asset[]>(File.ReadAllText(assetsPath)) ?? throw new JsonException("Invalid assets file.")
            :
            [
                new("AST-0017", "Dell Latitude 5420", "Computer", "Workshop", RepairNote: "Battery replacement"),
                new("AST-0042", "Epson EB-X06", "Projector", "Lab B", "Media Team"),
                new("AST-0009", "Office Router", "Network equipment", "Storage"),
                new("AST-0115", "Logitech C920", "Peripheral", "Lab A")
            ];
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var asset in assets)
        {
            if (asset is null || string.IsNullOrWhiteSpace(asset.Tag) || asset.Name is null || asset.Category is null
                || asset.Location is null || asset.AssignedTo is null || asset.RepairNote is null
                || !tags.Add(asset.Tag.Trim()) || asset.Labels?.Any(pair => pair.Value is null) == true)
                throw new JsonException("Invalid assets file.");

            long id = InsertAsset(db, asset);
            if (!string.IsNullOrWhiteSpace(asset.AssignedTo)) InsertAssignment(db, id, asset.AssignedTo);
            if (!string.IsNullOrWhiteSpace(asset.RepairNote)) InsertRepair(db, id, asset.RepairNote);
            Log(db, id, "imported", hasLegacy ? "Imported from JSON" : "Added sample asset");
        }
        string accountPath = Path.Combine(Legacy, "account.json");
        if (File.Exists(accountPath))
        {
            var credentials = JsonSerializer.Deserialize<LocalAccount.Credentials>(File.ReadAllText(accountPath));
            if (!LocalAccount.Valid(credentials)) throw new JsonException("Invalid account file.");
            InsertAccount(db, credentials!);
        }
    }

    public IReadOnlyList<Asset> Assets
    {
        get
        {
            using var connection = Open();
            var db = new Session(connection);
            var fields = db.Read("SELECT v.asset_id, f.name, v.value FROM asset_field_values v JOIN field_definitions f ON f.id=v.field_id",
                row => (Id: row.GetInt64(0), Name: row.GetString(1), Value: row.GetString(2)))
                .GroupBy(field => field.Id).ToDictionary(group => group.Key,
                    group => group.ToDictionary(field => field.Name, field => field.Value, StringComparer.OrdinalIgnoreCase));
            return db.Read("SELECT id, tag, name, asset_type, location, coalesce(assignee,''), coalesce(repair_note,'') FROM current_assets ORDER BY tag",
                row => new Asset(row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4),
                    row.GetString(5), row.GetString(6), fields.GetValueOrDefault(row.GetInt64(0))));
        }
    }

    public void Add(string tag, string name, string category, string location,
        IReadOnlyDictionary<string, string>? labels = null) => Write(db =>
    {
        tag = Required(tag, "Asset tag", 40).ToUpperInvariant();
        if (db.Scalar("SELECT id FROM assets WHERE tag=$p0", tag) is not null)
            throw new InvalidOperationException("That asset tag already exists.");
        long id = InsertAsset(db, new Asset(tag, name, category, location, Labels: labels is null ? null : new(labels)));
        Log(db, id, "registered", "Registered asset");
    });

    public void Move(string tag, string location) => Change(tag, "moved", db =>
    {
        long locationId = Lookup(db.Session, "locations", Required(location, "Location", 80));
        return db.Session.Run("UPDATE assets SET location_id=$p1 WHERE id=$p0 AND location_id<>$p1", db.Id, locationId);
    });

    public void Assign(string tag, string name) => Change(tag, "assigned", db =>
    {
        if (db.Session.Scalar("SELECT id FROM repairs WHERE asset_id=$p0 AND closed_at IS NULL", db.Id) is not null)
            throw new InvalidOperationException("Close the repair before assigning this asset.");
        var assignee = Required(name, "Assignee", 100);
        if (Equals(db.Session.Scalar("SELECT assignee FROM assignments WHERE asset_id=$p0 AND returned_at IS NULL", db.Id), assignee))
            return 0;
        ReturnAssignment(db.Session, db.Id);
        InsertAssignment(db.Session, db.Id, assignee);
        return 1;
    });

    public void Return(string tag) => Change(tag, "returned", db => ReturnAssignment(db.Session, db.Id));

    public void StartRepair(string tag, string note) => Change(tag, "repair_opened", db =>
    {
        if (db.Session.Scalar("SELECT id FROM repairs WHERE asset_id=$p0 AND closed_at IS NULL", db.Id) is not null)
            throw new InvalidOperationException("This asset already has an open repair.");
        return InsertRepair(db.Session, db.Id, note);
    });

    public void CloseRepair(string tag) => Change(tag, "repair_closed", db =>
        db.Session.Run("UPDATE repairs SET closed_at=max(recorded_at,$p1) WHERE asset_id=$p0 AND closed_at IS NULL",
            db.Id, Stamp(clock.Read().Utc)));

    private void Change(string tag, string type, Func<(Session Session, long Id), int> update) => Write(db =>
    {
        if (db.Scalar("SELECT id FROM assets WHERE tag=$p0", tag) is not long id)
            throw new InvalidOperationException("Select an asset first.");
        if (update((db, id)) > 0) Log(db, id, type, type.Replace('_', ' '));
    });

    internal LocalAccount.Credentials? ReadAccount()
    {
        using var connection = Open();
        return new Session(connection).Read("SELECT username, salt, password_hash FROM local_accounts WHERE id=1",
            row => new LocalAccount.Credentials(row.GetString(0), (byte[])row[1], (byte[])row[2])).SingleOrDefault();
    }

    internal void CreateAccount(LocalAccount.Credentials credentials) => Write(db =>
    {
        InsertAccount(db, credentials);
        WriteTime(db, "account_created");
    });

    internal void LogTime(string type) => Write(db => WriteTime(db, type));

    internal (long Total, long Available, long Assigned, long Repair) Counts()
    {
        using var connection = Open();
        return new Session(connection).Read("SELECT total,available,assigned,under_maintenance FROM dashboard_counts",
            row => (row.GetInt64(0), row.GetInt64(1), row.GetInt64(2), row.GetInt64(3))).Single();
    }

    internal string[] ActiveAssignees()
    {
        using var connection = Open();
        return new Session(connection).Read("""
            SELECT assignee, count(*) FROM assignments WHERE returned_at IS NULL
            GROUP BY assignee COLLATE NOCASE ORDER BY assignee COLLATE NOCASE
            """, row => $"{row.GetString(0)}  ·  {row.GetInt64(1)} assigned").ToArray();
    }

    private void WriteTime(Session db, string type)
    {
        var time = clock.Read();
        db.Run("INSERT INTO time_log(event,occurred_at,source) VALUES ($p0,$p1,$p2)", type, Stamp(time.Utc), time.Source);
    }

    internal string[] RecentActivity()
    {
        using var connection = Open();
        return new Session(connection).Read("""
            SELECT occurred_at, tag, summary FROM asset_activity JOIN assets ON assets.id=asset_id
            UNION ALL SELECT occurred_at, source, replace(event,'_',' ') FROM time_log
            ORDER BY occurred_at DESC LIMIT 8
            """, row => DateTimeOffset.Parse(row.GetString(0), CultureInfo.InvariantCulture).ToLocalTime().ToString("g")
                + "   ·   " + row.GetString(1) + "   ·   " + row.GetString(2)).ToArray();
    }

    private void Write(Action<Session> action)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        action(new Session(connection, transaction));
        transaction.Commit();
    }

    private long InsertAsset(Session db, Asset asset)
    {
        var type = Lookup(db, "asset_types", Required(asset.Category, "Asset type", 60));
        var location = Lookup(db, "locations", Required(asset.Location, "Location", 80));
        long id = (long)db.Scalar("INSERT INTO assets(tag,name,type_id,location_id,recorded_at) VALUES ($p0,$p1,$p2,$p3,$p4) RETURNING id",
            Required(asset.Tag, "Asset tag", 40).ToUpperInvariant(), Required(asset.Name, "Name", 100), type, location, Stamp(clock.Read().Utc))!;
        if (asset.Labels is not null)
            foreach (var field in asset.Labels)
                db.Run("INSERT INTO asset_field_values VALUES ($p0,$p1,$p2)", id,
                    Lookup(db, "field_definitions", Required(field.Key, "Field name", 40)), Required(field.Value, "Field value", 120));
        return id;
    }

    private static long Lookup(Session db, string table, string name)
    {
        db.Run($"INSERT INTO {table}(name) VALUES ($p0) ON CONFLICT(name) DO NOTHING", name);
        return (long)db.Scalar($"SELECT id FROM {table} WHERE name=$p0", name)!;
    }

    private int InsertAssignment(Session db, long id, string assignee) =>
        db.Run("INSERT INTO assignments(asset_id,assignee,recorded_at) VALUES ($p0,$p1,$p2)",
            id, Required(assignee, "Assignee", 100), Stamp(clock.Read().Utc));

    private int ReturnAssignment(Session db, long id) =>
        db.Run("UPDATE assignments SET returned_at=max(recorded_at,$p1) WHERE asset_id=$p0 AND returned_at IS NULL",
            id, Stamp(clock.Read().Utc));

    private int InsertRepair(Session db, long id, string note) =>
        db.Run("INSERT INTO repairs(asset_id,note,recorded_at) VALUES ($p0,$p1,$p2)",
            id, Required(note, "Repair note", 300), Stamp(clock.Read().Utc));

    private void InsertAccount(Session db, LocalAccount.Credentials account) =>
        db.Run("INSERT INTO local_accounts(id,username,iterations,salt,password_hash,recorded_at) VALUES (1,$p0,$p1,$p2,$p3,$p4)",
            account.Username, LocalAccount.Iterations, account.Salt, account.Hash, Stamp(clock.Read().Utc));

    private void Log(Session db, long id, string type, string summary) =>
        db.Run("INSERT INTO asset_activity(asset_id,actor_id,event_type,summary,occurred_at) VALUES ($p0,(SELECT id FROM local_accounts WHERE id=1),$p1,$p2,$p3)",
            id, type, summary, Stamp(clock.Read().Utc));

    private static string Stamp(DateTimeOffset utc) =>
        utc.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static string Required(string value, string label, int limit)
    {
        value = value.Trim();
        if (value.Length == 0) throw new InvalidOperationException(label + " is required.");
        if (value.Length > limit) throw new InvalidOperationException($"{label} can be up to {limit} characters.");
        return value;
    }

    private sealed class Session(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        private SqliteCommand Command(string sql, object[] args)
        {
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            for (int index = 0; index < args.Length; index++) command.Parameters.AddWithValue("$p" + index, args[index]);
            return command;
        }

        public int Run(string sql, params object[] args)
        {
            using var command = Command(sql, args);
            return command.ExecuteNonQuery();
        }

        public object? Scalar(string sql, params object[] args)
        {
            using var command = Command(sql, args);
            return command.ExecuteScalar();
        }

        public List<T> Read<T>(string sql, Func<SqliteDataReader, T> map)
        {
            using var command = Command(sql, []);
            using var reader = command.ExecuteReader();
            var items = new List<T>();
            while (reader.Read()) items.Add(map(reader));
            return items;
        }
    }
}
