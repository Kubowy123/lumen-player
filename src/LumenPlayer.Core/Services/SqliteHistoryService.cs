using LumenPlayer.Core.Models;
using Microsoft.Data.Sqlite;

namespace LumenPlayer.Core.Services;

public interface IHistoryService
{
    Task InitializeAsync();
    Task RecordStartAsync(string path, string title, double duration);
    Task SavePositionAsync(string path, string title, double position, double duration);
    Task<HistoryEntry?> GetAsync(string path);
    Task<IReadOnlyList<HistoryEntry>> GetRecentAsync(int limit = 100);
    Task RemoveAsync(string path);
    Task ClearAsync();
}

public sealed class SqliteHistoryService : IHistoryService, IDisposable
{
    private readonly string _databasePath;
    private readonly IAppLogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;

    public SqliteHistoryService(string databasePath, IAppLogger logger)
    {
        _databasePath = databasePath;
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_initialized) return;
            Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
            await using var connection = CreateConnection();
            await connection.OpenAsync().ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                PRAGMA journal_mode=WAL;
                CREATE TABLE IF NOT EXISTS history (
                    path         TEXT PRIMARY KEY COLLATE NOCASE,
                    title        TEXT NOT NULL,
                    position     REAL NOT NULL DEFAULT 0,
                    duration     REAL NOT NULL DEFAULT 0,
                    last_played  TEXT NOT NULL,
                    play_count   INTEGER NOT NULL DEFAULT 0
                );
                CREATE INDEX IF NOT EXISTS ix_history_last_played ON history(last_played DESC);
                """;
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            _initialized = true;
            _logger.Info("Baza historii odtwarzania jest gotowa.");
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się zainicjalizować bazy historii.", ex);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RecordStartAsync(string path, string title, double duration)
    {
        await ExecuteAsync(async connection =>
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO history(path, title, position, duration, last_played, play_count)
                VALUES($path, $title, 0, $duration, $last, 1)
                ON CONFLICT(path) DO UPDATE SET
                    title = excluded.title,
                    duration = excluded.duration,
                    last_played = excluded.last_played,
                    play_count = history.play_count + 1;
                """;
            command.Parameters.AddWithValue("$path", path);
            command.Parameters.AddWithValue("$title", title);
            command.Parameters.AddWithValue("$duration", duration);
            command.Parameters.AddWithValue("$last", DateTime.UtcNow.ToString("O"));
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task SavePositionAsync(string path, string title, double position, double duration)
    {
        await ExecuteAsync(async connection =>
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO history(path, title, position, duration, last_played, play_count)
                VALUES($path, $title, $position, $duration, $last, 0)
                ON CONFLICT(path) DO UPDATE SET
                    title = excluded.title,
                    position = excluded.position,
                    duration = excluded.duration,
                    last_played = excluded.last_played;
                """;
            command.Parameters.AddWithValue("$path", path);
            command.Parameters.AddWithValue("$title", title);
            command.Parameters.AddWithValue("$position", Math.Max(0, position));
            command.Parameters.AddWithValue("$duration", Math.Max(0, duration));
            command.Parameters.AddWithValue("$last", DateTime.UtcNow.ToString("O"));
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task<HistoryEntry?> GetAsync(string path)
    {
        return await QuerySingleAsync(connection =>
        {
            var command = connection.CreateCommand();
            command.CommandText = "SELECT path, title, position, duration, last_played, play_count FROM history WHERE path = $path LIMIT 1;";
            command.Parameters.AddWithValue("$path", path);
            return command;
        }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<HistoryEntry>> GetRecentAsync(int limit = 100)
    {
        var result = new List<HistoryEntry>();
        try
        {
            await InitializeAsync().ConfigureAwait(false);
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                await using var connection = CreateConnection();
                await connection.OpenAsync().ConfigureAwait(false);
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT path, title, position, duration, last_played, play_count
                    FROM history
                    ORDER BY last_played DESC
                    LIMIT $limit;
                    """;
                command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 2000));
                await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    result.Add(ReadEntry(reader));
                }
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się odczytać historii odtwarzania.", ex);
        }

        return result;
    }

    public async Task RemoveAsync(string path)
    {
        await ExecuteAsync(async connection =>
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM history WHERE path = $path;";
            command.Parameters.AddWithValue("$path", path);
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task ClearAsync()
    {
        await ExecuteAsync(async connection =>
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM history;";
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private async Task ExecuteAsync(Func<SqliteConnection, Task> action)
    {
        try
        {
            await InitializeAsync().ConfigureAwait(false);
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                await using var connection = CreateConnection();
                await connection.OpenAsync().ConfigureAwait(false);
                await action(connection).ConfigureAwait(false);
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Operacja na bazie historii nie powiodła się.", ex);
        }
    }

    private async Task<HistoryEntry?> QuerySingleAsync(Func<SqliteConnection, SqliteCommand> commandFactory)
    {
        try
        {
            await InitializeAsync().ConfigureAwait(false);
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                await using var connection = CreateConnection();
                await connection.OpenAsync().ConfigureAwait(false);
                await using var command = commandFactory(connection);
                await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
                return await reader.ReadAsync().ConfigureAwait(false) ? ReadEntry(reader) : null;
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się odczytać wpisu historii.", ex);
            return null;
        }
    }

    private static HistoryEntry ReadEntry(SqliteDataReader reader) => new()
    {
        Path = reader.GetString(0),
        Title = reader.GetString(1),
        Position = reader.GetDouble(2),
        Duration = reader.GetDouble(3),
        LastPlayedUtc = DateTime.TryParse(reader.GetString(4), null, System.Globalization.DateTimeStyles.RoundtripKind, out var date)
            ? date
            : DateTime.UtcNow,
        PlayCount = reader.GetInt32(5)
    };

    private SqliteConnection CreateConnection()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        };
        return new SqliteConnection(builder.ToString());
    }

    public void Dispose() => _gate.Dispose();
}
