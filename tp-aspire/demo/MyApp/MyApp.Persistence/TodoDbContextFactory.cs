using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MyApp.Persistence;

public sealed class TodoDbContextFactory : IDesignTimeDbContextFactory<TodoDbContext>
{
    public TodoDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__nutribatch")
            ?? "Server=localhost;Database=NutriBatch;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<TodoDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new TodoDbContext(options);
    }
}
