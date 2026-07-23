// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using Microsoft.Data.Sqlite;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.Database;

/// <summary>
/// 保存每日逻辑卷总量和应用排行。所有数据库访问均串行化，避免定时保存与历史查询冲突。
/// </summary>
public sealed class SqliteStatisticsRepository
{
    private readonly object _syncRoot = new();
    private readonly string _connectionString;

    public SqliteStatisticsRepository(string? databasePath = null)
    {
        DatabasePath = databasePath ?? PortableStorageLayout
            .FromMonitorServiceExecutable(Environment.ProcessPath)
            .DatabasePath;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = false
        }.ToString();
    }

    public string DatabasePath { get; }

    public void Initialize()
    {
        lock (_syncRoot)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA busy_timeout = 5000;

                CREATE TABLE IF NOT EXISTS daily_volume_stats (
                    date TEXT NOT NULL,
                    volume_id TEXT NOT NULL,
                    read_bytes INTEGER NOT NULL,
                    write_bytes INTEGER NOT NULL,
                    updated_at TEXT NOT NULL,
                    disk_name TEXT NULL,
                    temperature_celsius INTEGER NULL,
                    health_state INTEGER NOT NULL DEFAULT 0,
                    media_type TEXT NULL,
                    bus_type TEXT NULL,
                    wear_percent INTEGER NULL,
                    power_on_hours INTEGER NULL,
                    PRIMARY KEY (date, volume_id)
                );

                CREATE TABLE IF NOT EXISTS daily_app_stats (
                    date TEXT NOT NULL,
                    volume_id TEXT NOT NULL,
                    application_key TEXT NOT NULL,
                    application_name TEXT NOT NULL,
                    process_file_name TEXT NOT NULL,
                    executable_path TEXT NULL,
                    read_bytes INTEGER NOT NULL,
                    write_bytes INTEGER NOT NULL,
                    PRIMARY KEY (date, volume_id, application_key)
                );

                CREATE TABLE IF NOT EXISTS hourly_volume_stats (
                    date TEXT NOT NULL,
                    hour INTEGER NOT NULL,
                    volume_id TEXT NOT NULL,
                    read_bytes INTEGER NOT NULL,
                    write_bytes INTEGER NOT NULL,
                    updated_at TEXT NOT NULL,
                    PRIMARY KEY (date, hour, volume_id)
                );

                CREATE TABLE IF NOT EXISTS hourly_app_stats (
                    date TEXT NOT NULL,
                    hour INTEGER NOT NULL,
                    volume_id TEXT NOT NULL,
                    application_key TEXT NOT NULL,
                    application_name TEXT NOT NULL,
                    process_file_name TEXT NOT NULL,
                    executable_path TEXT NULL,
                    read_bytes INTEGER NOT NULL,
                    write_bytes INTEGER NOT NULL,
                    updated_at TEXT NOT NULL,
                    PRIMARY KEY (date, hour, volume_id, application_key)
                );

                CREATE TABLE IF NOT EXISTS daily_runtime_stats (
                    date TEXT NOT NULL PRIMARY KEY,
                    runtime_seconds INTEGER NOT NULL,
                    first_seen_at TEXT NOT NULL,
                    last_seen_at TEXT NOT NULL
                );

                CREATE INDEX IF NOT EXISTS idx_daily_volume_date
                    ON daily_volume_stats(date DESC);
                CREATE INDEX IF NOT EXISTS idx_hourly_app_lookup
                    ON hourly_app_stats(date DESC, hour DESC, volume_id ASC);
                """;
            command.ExecuteNonQuery();

            // 0.4.0 已创建的数据库会在这里原位升级，不删除用户历史数据。
            EnsureColumn(connection, "disk_name", "TEXT NULL");
            EnsureColumn(connection, "temperature_celsius", "INTEGER NULL");
            EnsureColumn(connection, "health_state", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumn(connection, "media_type", "TEXT NULL");
            EnsureColumn(connection, "bus_type", "TEXT NULL");
            EnsureColumn(connection, "wear_percent", "INTEGER NULL");
            EnsureColumn(connection, "power_on_hours", "INTEGER NULL");
        }
    }

    public void SaveSnapshot(
        MonitorSnapshot snapshot,
        IReadOnlyList<HourlyVolumeSnapshot>? hourlySnapshots = null)
    {
        lock (_syncRoot)
        {
            using var connection = OpenConnection();
            using var transaction = connection.BeginTransaction();
            var date = snapshot.LocalDate.ToString("yyyy-MM-dd");
            var updatedAt = snapshot.CapturedAt.ToUniversalTime().ToString("O");

            foreach (var volume in snapshot.Volumes)
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO daily_volume_stats
                        (date, volume_id, read_bytes, write_bytes, updated_at,
                         disk_name, temperature_celsius, health_state, media_type,
                         bus_type, wear_percent, power_on_hours)
                    VALUES
                        ($date, $volume, $read, $write, $updated,
                         $diskName, $temperature, $health, $mediaType,
                         $busType, $wear, $powerOnHours)
                    ON CONFLICT(date, volume_id) DO UPDATE SET
                        read_bytes = MAX(daily_volume_stats.read_bytes, excluded.read_bytes),
                        write_bytes = MAX(daily_volume_stats.write_bytes, excluded.write_bytes),
                        updated_at = excluded.updated_at,
                        disk_name = excluded.disk_name,
                        temperature_celsius = excluded.temperature_celsius,
                        health_state = excluded.health_state,
                        media_type = excluded.media_type,
                        bus_type = excluded.bus_type,
                        wear_percent = excluded.wear_percent,
                        power_on_hours = excluded.power_on_hours;
                    """;
                var disk = volume.PhysicalDisk;
                command.Parameters.AddWithValue("$date", date);
                command.Parameters.AddWithValue("$volume", volume.VolumeId);
                command.Parameters.AddWithValue("$read", volume.ReadBytes);
                command.Parameters.AddWithValue("$write", volume.WriteBytes);
                command.Parameters.AddWithValue("$updated", updatedAt);
                command.Parameters.AddWithValue("$diskName", (object?)disk?.Model ?? DBNull.Value);
                command.Parameters.AddWithValue(
                    "$temperature",
                    (object?)disk?.TemperatureCelsius ?? DBNull.Value);
                command.Parameters.AddWithValue("$health", (int)(disk?.HealthState ?? DiskHealthState.Unknown));
                command.Parameters.AddWithValue("$mediaType", (object?)disk?.MediaType ?? DBNull.Value);
                command.Parameters.AddWithValue("$busType", (object?)disk?.BusType ?? DBNull.Value);
                command.Parameters.AddWithValue("$wear", (object?)disk?.WearPercent ?? DBNull.Value);
                command.Parameters.AddWithValue(
                    "$powerOnHours",
                    (object?)disk?.PowerOnHours ?? DBNull.Value);
                command.ExecuteNonQuery();
            }

            foreach (var volume in snapshot.Volumes)
            {
                foreach (var application in volume.Applications)
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = """
                        INSERT INTO daily_app_stats
                            (date, volume_id, application_key, application_name,
                             process_file_name, executable_path, read_bytes, write_bytes)
                        VALUES
                            ($date, $volume, $key, $name, $file, $path, $read, $write)
                        ON CONFLICT(date, volume_id, application_key) DO UPDATE SET
                            application_name = excluded.application_name,
                            process_file_name = excluded.process_file_name,
                            executable_path = excluded.executable_path,
                            read_bytes = MAX(daily_app_stats.read_bytes, excluded.read_bytes),
                            write_bytes = MAX(daily_app_stats.write_bytes, excluded.write_bytes);
                        """;
                    command.Parameters.AddWithValue("$date", date);
                    command.Parameters.AddWithValue("$volume", volume.VolumeId);
                    command.Parameters.AddWithValue("$key", application.ApplicationKey);
                    command.Parameters.AddWithValue("$name", application.ApplicationName);
                    command.Parameters.AddWithValue("$file", application.ProcessFileName);
                    command.Parameters.AddWithValue(
                        "$path",
                        (object?)application.ExecutablePath ?? DBNull.Value);
                    command.Parameters.AddWithValue("$read", application.ReadBytes);
                    command.Parameters.AddWithValue("$write", application.WriteBytes);
                    command.ExecuteNonQuery();
                }
            }

            foreach (var hourlyVolume in hourlySnapshots ?? Array.Empty<HourlyVolumeSnapshot>())
            {
                if (hourlyVolume.Date != snapshot.LocalDate || hourlyVolume.Hour is < 0 or > 23)
                {
                    continue;
                }

                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = """
                        INSERT INTO hourly_volume_stats
                            (date, hour, volume_id, read_bytes, write_bytes, updated_at)
                        VALUES
                            ($date, $hour, $volume, $read, $write, $updated)
                        ON CONFLICT(date, hour, volume_id) DO UPDATE SET
                            read_bytes = MAX(hourly_volume_stats.read_bytes, excluded.read_bytes),
                            write_bytes = MAX(hourly_volume_stats.write_bytes, excluded.write_bytes),
                            updated_at = excluded.updated_at;
                        """;
                    command.Parameters.AddWithValue("$date", date);
                    command.Parameters.AddWithValue("$hour", hourlyVolume.Hour);
                    command.Parameters.AddWithValue("$volume", hourlyVolume.VolumeId);
                    command.Parameters.AddWithValue("$read", hourlyVolume.ReadBytes);
                    command.Parameters.AddWithValue("$write", hourlyVolume.WriteBytes);
                    command.Parameters.AddWithValue("$updated", updatedAt);
                    command.ExecuteNonQuery();
                }

                foreach (var application in hourlyVolume.Applications)
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = """
                        INSERT INTO hourly_app_stats
                            (date, hour, volume_id, application_key, application_name,
                             process_file_name, executable_path, read_bytes, write_bytes, updated_at)
                        VALUES
                            ($date, $hour, $volume, $key, $name,
                             $file, $path, $read, $write, $updated)
                        ON CONFLICT(date, hour, volume_id, application_key) DO UPDATE SET
                            application_name = excluded.application_name,
                            process_file_name = excluded.process_file_name,
                            executable_path = excluded.executable_path,
                            read_bytes = MAX(hourly_app_stats.read_bytes, excluded.read_bytes),
                            write_bytes = MAX(hourly_app_stats.write_bytes, excluded.write_bytes),
                            updated_at = excluded.updated_at;
                        """;
                    command.Parameters.AddWithValue("$date", date);
                    command.Parameters.AddWithValue("$hour", hourlyVolume.Hour);
                    command.Parameters.AddWithValue("$volume", hourlyVolume.VolumeId);
                    command.Parameters.AddWithValue("$key", application.ApplicationKey);
                    command.Parameters.AddWithValue("$name", application.ApplicationName);
                    command.Parameters.AddWithValue("$file", application.ProcessFileName);
                    command.Parameters.AddWithValue(
                        "$path",
                        (object?)application.ExecutablePath ?? DBNull.Value);
                    command.Parameters.AddWithValue("$read", application.ReadBytes);
                    command.Parameters.AddWithValue("$write", application.WriteBytes);
                    command.Parameters.AddWithValue("$updated", updatedAt);
                    command.ExecuteNonQuery();
                }
            }

            transaction.Commit();
        }
    }

    public MonitorSnapshot? LoadToday()
    {
        lock (_syncRoot)
        {
            using var connection = OpenConnection();
            var date = BeijingTime.Today;
            var dateText = date.ToString("yyyy-MM-dd");
            var volumes = new Dictionary<string, MutableVolume>(StringComparer.OrdinalIgnoreCase);

            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT volume_id, read_bytes, write_bytes
                    FROM daily_volume_stats
                    WHERE date = $date;
                    """;
                command.Parameters.AddWithValue("$date", dateText);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    volumes[reader.GetString(0)] = new MutableVolume(
                        reader.GetString(0),
                        reader.GetInt64(1),
                        reader.GetInt64(2));
                }
            }

            if (volumes.Count == 0)
            {
                return null;
            }

            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT volume_id, application_key, application_name,
                           process_file_name, executable_path, read_bytes, write_bytes
                    FROM daily_app_stats
                    WHERE date = $date;
                    """;
                command.Parameters.AddWithValue("$date", dateText);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var volumeId = reader.GetString(0);
                    if (!volumes.TryGetValue(volumeId, out var volume))
                    {
                        continue;
                    }

                    volume.Applications.Add(new ApplicationIoSnapshot(
                        reader.GetString(1),
                        reader.GetString(2),
                        reader.GetString(3),
                        reader.IsDBNull(4) ? null : reader.GetString(4),
                        reader.GetInt64(5),
                        reader.GetInt64(6)));
                }
            }

            return new MonitorSnapshot(
                BeijingTime.Now,
                date,
                false,
                "restored",
                "已从 SQLite 恢复今日累计数据",
                volumes.Values
                    .OrderBy(item => item.VolumeId, StringComparer.OrdinalIgnoreCase)
                    .Select(item => new VolumeIoSnapshot(
                        item.VolumeId,
                        item.ReadBytes,
                        item.WriteBytes,
                        item.Applications))
                    .ToArray());
        }
    }

    public IReadOnlyList<HourlyVolumeSnapshot> LoadHourly(DateOnly date)
    {
        lock (_syncRoot)
        {
            using var connection = OpenConnection();
            var dateText = date.ToString("yyyy-MM-dd");
            var volumes = new Dictionary<(int Hour, string VolumeId), MutableHourlyVolume>();

            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT hour, volume_id, read_bytes, write_bytes
                    FROM hourly_volume_stats
                    WHERE date = $date;
                    """;
                command.Parameters.AddWithValue("$date", dateText);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var hour = reader.GetInt32(0);
                    var volumeId = reader.GetString(1);
                    volumes[(hour, volumeId.ToUpperInvariant())] = new MutableHourlyVolume(
                        hour,
                        volumeId,
                        reader.GetInt64(2),
                        reader.GetInt64(3));
                }
            }

            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT hour, volume_id, application_key, application_name,
                           process_file_name, executable_path, read_bytes, write_bytes
                    FROM hourly_app_stats
                    WHERE date = $date;
                    """;
                command.Parameters.AddWithValue("$date", dateText);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var key = (reader.GetInt32(0), reader.GetString(1).ToUpperInvariant());
                    if (!volumes.TryGetValue(key, out var volume))
                    {
                        continue;
                    }

                    volume.Applications.Add(new ApplicationIoSnapshot(
                        reader.GetString(2),
                        reader.GetString(3),
                        reader.GetString(4),
                        reader.IsDBNull(5) ? null : reader.GetString(5),
                        reader.GetInt64(6),
                        reader.GetInt64(7)));
                }
            }

            return volumes.Values
                .OrderBy(item => item.Hour)
                .ThenBy(item => item.VolumeId, StringComparer.OrdinalIgnoreCase)
                .Select(item => new HourlyVolumeSnapshot(
                    date,
                    item.Hour,
                    item.VolumeId,
                    item.ReadBytes,
                    item.WriteBytes,
                    item.Applications))
                .ToArray();
        }
    }

    public IReadOnlyList<DailyVolumeHistory> GetHistory(int days)
    {
        lock (_syncRoot)
        {
            var safeDays = Math.Clamp(days, 1, 3650);
            var cutoff = BeijingTime.Today
                .AddDays(-(safeDays - 1))
                .ToString("yyyy-MM-dd");
            var result = new List<DailyVolumeHistory>();

            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT date, volume_id, read_bytes, write_bytes, updated_at,
                       disk_name, temperature_celsius, health_state,
                       media_type, bus_type, wear_percent, power_on_hours
                FROM daily_volume_stats
                WHERE date >= $cutoff
                ORDER BY date DESC, volume_id ASC;
                """;
            command.Parameters.AddWithValue("$cutoff", cutoff);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (!DateOnly.TryParse(reader.GetString(0), out var date) ||
                    !DateTimeOffset.TryParse(reader.GetString(4), out var updatedAt))
                {
                    continue;
                }

                result.Add(new DailyVolumeHistory(
                    date,
                    reader.GetString(1),
                    reader.GetInt64(2),
                    reader.GetInt64(3),
                    updatedAt,
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    reader.IsDBNull(7)
                        ? DiskHealthState.Unknown
                        : (DiskHealthState)reader.GetInt32(7),
                    reader.IsDBNull(8) ? null : reader.GetString(8),
                    reader.IsDBNull(9) ? null : reader.GetString(9),
                    reader.IsDBNull(10) ? null : reader.GetInt32(10),
                    reader.IsDBNull(11) ? null : reader.GetInt64(11)));
            }

            return result;
        }
    }

    public void AddRuntimeSample(
        DateOnly date,
        DateTimeOffset sampleAt,
        long incrementSeconds)
    {
        lock (_syncRoot)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO daily_runtime_stats
                    (date, runtime_seconds, first_seen_at, last_seen_at)
                VALUES ($date, $seconds, $sample, $sample)
                ON CONFLICT(date) DO UPDATE SET
                    runtime_seconds = daily_runtime_stats.runtime_seconds + excluded.runtime_seconds,
                    last_seen_at = excluded.last_seen_at;
                """;
            command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
            command.Parameters.AddWithValue("$seconds", Math.Max(0, incrementSeconds));
            command.Parameters.AddWithValue(
                "$sample",
                sampleAt.ToUniversalTime().ToString("O"));
            command.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<DailyRuntimeHistory> GetRuntimeHistory(int days)
    {
        lock (_syncRoot)
        {
            var safeDays = Math.Clamp(days, 1, 3650);
            var cutoff = BeijingTime.Today
                .AddDays(-(safeDays - 1))
                .ToString("yyyy-MM-dd");
            var result = new List<DailyRuntimeHistory>();

            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT date, runtime_seconds, first_seen_at, last_seen_at
                FROM daily_runtime_stats
                WHERE date >= $cutoff
                ORDER BY date DESC;
                """;
            command.Parameters.AddWithValue("$cutoff", cutoff);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (!DateOnly.TryParse(reader.GetString(0), out var date) ||
                    !DateTimeOffset.TryParse(reader.GetString(2), out var firstSeen) ||
                    !DateTimeOffset.TryParse(reader.GetString(3), out var lastSeen))
                {
                    continue;
                }

                result.Add(new DailyRuntimeHistory(
                    date,
                    Math.Max(0, reader.GetInt64(1)),
                    firstSeen,
                    lastSeen));
            }

            return result;
        }
    }

    public IReadOnlyList<DailyApplicationHistory> GetDailyApplicationHistory(DateOnly date)
    {
        lock (_syncRoot)
        {
            var result = new List<DailyApplicationHistory>();
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT volume_id, application_key, application_name,
                       process_file_name, executable_path, read_bytes, write_bytes
                FROM daily_app_stats
                WHERE date = $date
                ORDER BY volume_id ASC, (read_bytes + write_bytes) DESC, application_name ASC;
                """;
            command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new DailyApplicationHistory(
                    date,
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.GetInt64(5),
                    reader.GetInt64(6)));
            }

            return result;
        }
    }

    public IReadOnlyList<HourlyApplicationHistory> GetHourlyApplicationHistory(int days)
    {
        lock (_syncRoot)
        {
            var safeDays = Math.Clamp(days, 1, 3650);
            var cutoff = BeijingTime.Today
                .AddDays(-(safeDays - 1))
                .ToString("yyyy-MM-dd");
            var result = new List<HourlyApplicationHistory>();

            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT date, hour, volume_id, application_key, application_name,
                       process_file_name, executable_path, read_bytes, write_bytes, updated_at
                FROM hourly_app_stats
                WHERE date >= $cutoff
                ORDER BY date DESC, hour DESC, volume_id ASC,
                         (read_bytes + write_bytes) DESC, application_name ASC;
                """;
            command.Parameters.AddWithValue("$cutoff", cutoff);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (!DateOnly.TryParse(reader.GetString(0), out var date) ||
                    !DateTimeOffset.TryParse(reader.GetString(9), out var updatedAt))
                {
                    continue;
                }

                result.Add(new HourlyApplicationHistory(
                    date,
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.GetInt64(7),
                    reader.GetInt64(8),
                    updatedAt));
            }

            return result;
        }
    }

    /// <summary>
    /// 返回指定日期之前的累计值；当天数据由实时聚合器叠加，避免重复计算。
    /// </summary>
    public IReadOnlyList<VolumeCumulativeTotals> GetCumulativeTotalsBefore(DateOnly date)
    {
        lock (_syncRoot)
        {
            var result = new List<VolumeCumulativeTotals>();
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT volume_id, SUM(read_bytes), SUM(write_bytes)
                FROM daily_volume_stats
                WHERE date < $date
                GROUP BY volume_id
                ORDER BY volume_id ASC;
                """;
            command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new VolumeCumulativeTotals(
                    reader.GetString(0),
                    reader.IsDBNull(1) ? 0 : reader.GetInt64(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt64(2)));
            }

            return result;
        }
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static void EnsureColumn(
        SqliteConnection connection,
        string columnName,
        string declaration)
    {
        using var inspect = connection.CreateCommand();
        inspect.CommandText = "PRAGMA table_info(daily_volume_stats);";
        using var reader = inspect.ExecuteReader();
        var exists = false;
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                exists = true;
                break;
            }
        }

        reader.Close();
        if (exists)
        {
            return;
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE daily_volume_stats ADD COLUMN {columnName} {declaration};";
        alter.ExecuteNonQuery();
    }

    private sealed class MutableVolume(string volumeId, long readBytes, long writeBytes)
    {
        public string VolumeId { get; } = volumeId;

        public long ReadBytes { get; } = readBytes;

        public long WriteBytes { get; } = writeBytes;

        public List<ApplicationIoSnapshot> Applications { get; } = [];
    }

    private sealed class MutableHourlyVolume(
        int hour,
        string volumeId,
        long readBytes,
        long writeBytes)
    {
        public int Hour { get; } = hour;

        public string VolumeId { get; } = volumeId;

        public long ReadBytes { get; } = readBytes;

        public long WriteBytes { get; } = writeBytes;

        public List<ApplicationIoSnapshot> Applications { get; } = [];
    }
}
