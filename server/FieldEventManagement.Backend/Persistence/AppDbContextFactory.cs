using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FieldEventManagement.Backend.Persistence;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var connection = builder.Configuration["Backend:SqlConnectionString"];
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Configure Backend:SqlConnectionString through environment variables or user secrets for EF tooling.");
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection,
            sql => sql.EnableRetryOnFailure(AppDbContext.ExecutionRetryCount)).UseOpenIddict().Options);
    }
}
