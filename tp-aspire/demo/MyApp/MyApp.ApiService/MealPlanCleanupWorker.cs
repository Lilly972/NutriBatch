using Microsoft.EntityFrameworkCore;
using MyApp.Persistence;

namespace MyApp.ApiService;

public sealed class MealPlanCleanupWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<MealPlanCleanupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CleanupInterval);
        do
        {
            await DeleteExpiredMealPlansAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DeleteExpiredMealPlansAsync(CancellationToken cancellationToken)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TodoDbContext>();
        var deletedCount = await db.MealPlans
            .Where(meal => !meal.IsCompleted && meal.Date < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        logger.LogInformation(
            "Nettoyage des repas planifiés expirés terminé : {DeletedCount} repas supprimés avant le {Cutoff}.",
            deletedCount,
            cutoff);
    }
}
