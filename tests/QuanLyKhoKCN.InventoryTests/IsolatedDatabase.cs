using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

internal sealed class IsolatedDatabase
{
    internal const string Prefix = "QuanLyKhoKCN_InventoryTests_";
    internal string Name { get; } = Prefix + Guid.NewGuid().ToString("N");
    internal string ConnectionString { get; }
    private readonly string masterConnection;
    private bool created;

    internal IsolatedDatabase(string configuredConnection)
    {
        var original = new SqlConnectionStringBuilder(configuredConnection);
        var source = original.DataSource;
        var host = source.Split('\\', ',')[0];
        if (!original.IntegratedSecurity || original.UserID.Length > 0 || original.Password.Length > 0 || original.AttachDBFilename.Length > 0
            || !(host.Equals(".", StringComparison.OrdinalIgnoreCase)
                || host.Equals("(local)", StringComparison.OrdinalIgnoreCase)
                || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase)))
            throw new AuthTestFailure("Chỉ chạy kiểm thử trên SQL Server cục bộ dùng Windows Authentication.");
        original.InitialCatalog = Name;
        ConnectionString = original.ConnectionString;
        original.InitialCatalog = "master";
        masterConnection = original.ConnectionString;
        AssertExactName();
    }

    internal async Task CreateAsync()
    {
        AssertExactName();
        await using var connection = new SqlConnection(masterConnection);
        await connection.OpenAsync();
        await using var exists = connection.CreateCommand();
        exists.CommandText = "SELECT DB_ID(@databaseName);";
        exists.Parameters.AddWithValue("@databaseName", Name);
        if (await exists.ExecuteScalarAsync() is not DBNull)
            throw new AuthTestFailure("Tên database kiểm thử đã tồn tại; dừng để tránh thay đổi database hiện hữu.");
        await using var command = connection.CreateCommand();
        using var identifiers = new SqlCommandBuilder();
        command.CommandText = $"CREATE DATABASE {identifiers.QuoteIdentifier(Name)};";
        await command.ExecuteNonQueryAsync();
        created = true;
    }

    internal async Task DropAsync()
    {
        if (!created) return;
        AssertExactName();
        SqlConnection.ClearAllPools();
        await using var connection = new SqlConnection(masterConnection);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        using var identifiers = new SqlCommandBuilder();
        var name = identifiers.QuoteIdentifier(Name);
        command.CommandText = $"ALTER DATABASE {name} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {name};";
        await command.ExecuteNonQueryAsync();
        created = false;
    }

    private void AssertExactName()
    {
        if (!Regex.IsMatch(Name, "^QuanLyKhoKCN_InventoryTests_[a-fA-F0-9]{32}$", RegexOptions.CultureInvariant)
            || new SqlConnectionStringBuilder(masterConnection).InitialCatalog != "master"
            || new SqlConnectionStringBuilder(ConnectionString).InitialCatalog != Name
            || Name.Equals("QuanLyKhoKCN", StringComparison.OrdinalIgnoreCase))
            throw new AuthTestFailure("Tên database kiểm thử không qua kiểm tra an toàn.");
    }
}
