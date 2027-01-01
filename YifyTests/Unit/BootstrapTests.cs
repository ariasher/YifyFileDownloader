using Microsoft.Data.Sqlite;
using YifyApi.Extensions;
using YifyCommon.Persistence;

namespace YifyTests.Unit;

public class BootstrapTests
{
    [Fact]
    public void ExplicitPath_WinsAndReadWriteModeIsEnforced()
    {
        var path = Path.Combine(Path.GetTempPath(), "explicit-yify.sqlite");
        var other = Path.Combine(Path.GetTempPath(), "ignored-yify.sqlite");
        var configured = new SqliteConnectionStringBuilder { DataSource = other }.ToString();
        var connection = new SqliteConnectionStringBuilder(DatabaseBootstrap.ResolveConnectionString(configured, path));

        Assert.Equal(Path.GetFullPath(path), connection.DataSource);
        Assert.Equal(SqliteOpenMode.ReadWrite, connection.Mode);
        Assert.True(connection.ForeignKeys == true);
    }

    [Fact]
    public void DefaultDatabasePath_IsSameForBothHosts()
    {
        var first = DatabaseBootstrap.ResolveConnectionString(null, null);
        var second = DatabaseBootstrap.ResolveConnectionString("", "");
        Assert.Equal(first, second);
        Assert.True(Path.IsPathFullyQualified(new SqliteConnectionStringBuilder(first).DataSource));
        Assert.Throws<InvalidOperationException>(() => DatabaseBootstrap.ResolveConnectionString("Data Source=relative.db", null));
    }

    [Fact]
    public async Task MissingDatabase_IsNotCreatedAtRuntime()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "missing.sqlite");
        try
        {
            await using var connection = new SqliteConnection(DatabaseBootstrap.ResolveConnectionString(null, path));
            await Assert.ThrowsAsync<SqliteException>(() => connection.OpenAsync());
            Assert.False(File.Exists(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("http://localhost:5219")]
    [InlineData("https://127.0.0.1:7079;http://localhost:5219")]
    [InlineData("http://[::1]:5219")]
    public void LoopbackUrls_AreAllowed(string urls) => Assert.NotEmpty(LocalApiBinding.ResolveUrls(urls));

    [Theory]
    [InlineData("http://0.0.0.0:5219")]
    [InlineData("http://*:5219")]
    [InlineData("http://192.168.1.5:5219")]
    [InlineData("http://example.invalid:5219")]
    [InlineData("http://localhost:5219;http://0.0.0.0:5219")]
    public void NonLoopbackUrls_AreRejected(string urls) =>
        Assert.Throws<InvalidOperationException>(() => LocalApiBinding.ResolveUrls(urls));
}
