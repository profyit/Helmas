using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FieldEventManagement.Agent.Persistence;

public sealed class AgentDbContextFactory : IDesignTimeDbContextFactory<AgentDbContext>
{
    public AgentDbContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        return new AgentDbContext(new DbContextOptionsBuilder<AgentDbContext>()
            .UseSqlite(builder.Configuration.GetConnectionString("AgentDatabase")
                ?? throw new InvalidOperationException("Configure ConnectionStrings:AgentDatabase for EF tooling.")).Options);
    }
}
