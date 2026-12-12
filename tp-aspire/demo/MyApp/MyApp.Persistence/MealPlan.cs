namespace MyApp.Persistence;

public sealed class MealPlan
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public string UserDisplayName { get; set; } = "";
    public int RecipeId { get; set; }
    public Recipe Recipe { get; set; } = null!;
    public DateOnly Date { get; set; }
    public string MealType { get; set; } = "";
    public int Servings { get; set; } = 1;
    public bool IsCompleted { get; set; }
    public string? UserPhotoBase64 { get; set; }
    public int? Rating { get; set; }
    public DateTime? CompletedAt { get; set; }
}
