using CondoPaymentManager.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CondoPaymentManager.Tests;

internal sealed class TestDatabase(string connectionString) : IAsyncDisposable
{
    internal string ConnectionString => connectionString;

    internal PaymentDbContext Open() => new(new DbContextOptionsBuilder<PaymentDbContext>().UseSqlServer(connectionString).Options);

    internal static async Task<TestDatabase> CreateAsync(string? targetMigration = null)
    {
        var connection = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable(SqlServerFactAttribute.ConnectionVariable))
        {
            InitialCatalog = $"CondoPaymentManager_Test_{Guid.NewGuid():N}",
        };
        var database = new TestDatabase(connection.ConnectionString);

        await using var context = database.Open();
        try
        {
            await context.Database.MigrateAsync(targetMigration);
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }

        return database;
    }

    public async ValueTask DisposeAsync()
    {
        await using var context = Open();
        await context.Database.EnsureDeletedAsync();
    }
}
