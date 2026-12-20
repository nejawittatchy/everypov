using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EveryPOV.Infrastructure.Persistence;

public sealed class EveryPovDbContextFactory : IDesignTimeDbContextFactory<EveryPovDbContext>
{
    public EveryPovDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<EveryPovDbContext>();
        optionsBuilder.UseNpgsql(
            "Host=localhost;Port=5432;Database=everypov;Username=everypov;Password=everypov_dev_password",
            npgsql => npgsql.MigrationsAssembly(typeof(EveryPovDbContext).Assembly.FullName));

        return new EveryPovDbContext(optionsBuilder.Options);
    }
}
