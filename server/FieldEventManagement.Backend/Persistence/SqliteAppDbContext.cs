using System.Security.Cryptography;
using FieldEventManagement.Backend.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FieldEventManagement.Backend.Persistence;

/// <summary>Independent SQLite migrations/model for the standalone POC; SQL Server remains the default.</summary>
public sealed class SqliteAppDbContext(DbContextOptions<SqliteAppDbContext> options) : AppDbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<BackendUtcTicksConverter>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        foreach (var entity in builder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties()) ConfigureProperty(property);
    }

    private static void ConfigureProperty(IMutableProperty property)
    {
        if (property.GetCollation() is not null) property.SetCollation("BINARY");
        if (property.GetDefaultValueSql() == "NEWID()") property.SetDefaultValueSql(null);
        if (property.Name != "RowVersion" || property.ClrType != typeof(byte[])) return;
        property.ValueGenerated = ValueGenerated.Never;
        property.IsConcurrencyToken = true;
    }

    private void AdvanceVersions()
    {
        foreach (var entry in ChangeTracker.Entries().Where(value => value.State is EntityState.Added or EntityState.Modified))
        {
            var version = entry.Metadata.FindProperty("RowVersion");
            if (version?.ClrType == typeof(byte[])) entry.Property("RowVersion").CurrentValue = RandomNumberGenerator.GetBytes(EventLimits.RowVersionBytes);
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AdvanceVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AdvanceVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}

public sealed class BackendUtcTicksConverter() : ValueConverter<DateTimeOffset, long>(
    value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero));

public sealed class SqliteAppDbContextFactory : IDesignTimeDbContextFactory<SqliteAppDbContext>
{
    public SqliteAppDbContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var connection = builder.Configuration["Backend:SqliteConnectionString"];
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Configure Backend:SqliteConnectionString for SQLite EF tooling.");
        return new SqliteAppDbContext(new DbContextOptionsBuilder<SqliteAppDbContext>().UseSqlite(connection).UseOpenIddict().Options);
    }
}
