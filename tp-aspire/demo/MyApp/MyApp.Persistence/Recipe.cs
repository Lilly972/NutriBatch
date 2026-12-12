namespace MyApp.Persistence;

public sealed class Recipe
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public string OriginCountry { get; set; } = "International";
    public int PrepTimeMinutes { get; set; }
    public int Calories { get; set; }
    public int Proteins { get; set; }
    public int Carbs { get; set; }
    public int Fats { get; set; }
    public string ReferenceImageUrl { get; set; } = "";
    public ICollection<RecipeIngredient> RecipeIngredients { get; set; } = new List<RecipeIngredient>();
    public ICollection<MealPlan> MealPlans { get; set; } = new List<MealPlan>();
}
