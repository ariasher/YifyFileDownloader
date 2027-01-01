using Microsoft.Data.Sqlite;

namespace YifyCommon.Persistence;

public static class DatabaseBootstrap
{
    public const string DatabasePathVariable = "YIFY_DB_PATH";

    public static string DefaultDataDirectory
    {
        get
        {
            var directory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(directory))
                directory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!Path.IsPathFullyQualified(directory))
                throw new InvalidOperationException("No per-user local data directory is available.");

            return Path.Combine(directory, "YifyFileDownloader");
        }
    }

    // Both application hosts use this same precedence. Runtime never creates a new file.
    public static string ResolveConnectionString(string? configuredConnectionString, string? explicitPath)
    {
        var connection = string.IsNullOrWhiteSpace(explicitPath) &&
            !string.IsNullOrWhiteSpace(configuredConnectionString)
            ? new SqliteConnectionStringBuilder(configuredConnectionString)
            : new SqliteConnectionStringBuilder
            {
                DataSource = string.IsNullOrWhiteSpace(explicitPath)
                    ? Path.Combine(DefaultDataDirectory, "ytsdb.db")
                    : explicitPath
            };

        if (string.IsNullOrWhiteSpace(connection.DataSource) ||
            !Path.IsPathFullyQualified(connection.DataSource))
        {
            throw new InvalidOperationException("Configure an absolute SQLite database file path.");
        }

        connection.DataSource = Path.GetFullPath(connection.DataSource);
        connection.Mode = SqliteOpenMode.ReadWrite;
        connection.ForeignKeys = true;
        return connection.ToString();
    }

    public static string DefaultLogPath(string host) =>
        Path.Combine(DefaultDataDirectory, "Logs", host + ".log");
}
