using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FieldEventManagement.Agent.Persistence;

/// <summary>Regular Agent SQL Server store; AgentDbContext retains the POC SQLite migration history.</summary>
public sealed class SqlServerAgentDbContext(DbContextOptions<SqlServerAgentDbContext> options) : AgentDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
                if (property.GetCollation() == "BINARY") property.SetCollation("Latin1_General_100_BIN2");
        modelBuilder.Entity<IngestionReceipt>().ToTable("IngestionReceipts", table =>
        {
            table.HasCheckConstraint("CK_Receipt_Source", $"LEN(SourceId) BETWEEN 1 AND {IngestionLimits.SourceId} AND DATALENGTH(SourceId) = DATALENGTH(TRIM(SourceId))");
            table.HasCheckConstraint("CK_Receipt_External", $"LEN(ExternalEventId) BETWEEN 1 AND {IngestionLimits.ExternalEventId} AND DATALENGTH(ExternalEventId) = DATALENGTH(TRIM(ExternalEventId))");
            table.HasCheckConstraint("CK_Receipt_Hash", $"LEN(PayloadHash) = {IngestionLimits.Hash}");
        });
        modelBuilder.Entity<QueuedEvent>().ToTable("QueuedEvents", table =>
            table.HasCheckConstraint("CK_Queue_Payload", "PayloadBytes > 0 AND PayloadBytes = DATALENGTH(CONVERT(varchar(max), PayloadJson COLLATE Latin1_General_100_BIN2_UTF8))"));
    }
}

public sealed class SqlServerAgentDbContextFactory : IDesignTimeDbContextFactory<SqlServerAgentDbContext>
{
    public SqlServerAgentDbContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var connection = builder.Configuration.GetConnectionString("AgentDatabase")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:AgentDatabase for SQL Server EF tooling.");
        var options = new DbContextOptionsBuilder<SqlServerAgentDbContext>();
        AgentStorage.ConfigureSqlServer(options, connection);
        return new(options.Options);
    }
}
