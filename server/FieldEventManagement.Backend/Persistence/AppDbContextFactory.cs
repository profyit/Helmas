using FieldEventManagement.Backend.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FieldEventManagement.Backend.Persistence;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var settings = builder.Configuration.GetSection(BackendOptions.SectionName).Get<BackendOptions>() ?? new BackendOptions();
        var connection = settings.SqlConnectionString;
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Configure Backend:SqlConnectionString through environment variables or user secrets for EF tooling.");
        if (settings.SqlRetryCount < 0) throw new InvalidOperationException("Backend:SqlRetryCount cannot be negative.");
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection,
            sql => sql.EnableRetryOnFailure(settings.SqlRetryCount)).UseOpenIddict().Options);
    }
}
