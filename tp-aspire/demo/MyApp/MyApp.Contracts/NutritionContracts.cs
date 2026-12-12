namespace MyApp.Contracts;

public sealed record RecipeIngredientDto(string Name, string Category, string Unit, double Quantity);

public sealed record RecipeDto(
    int Id,
    string Name,
    string Description,
    string Category,
    string OriginCountry,
    int PrepTimeMinutes,
    int Calories,
    int Proteins,
    int Carbs,
    int Fats,
    string ReferenceImageUrl,
    IReadOnlyList<RecipeIngredientDto> Ingredients);

public sealed record MealPlanDto(
    int Id,
    string UserDisplayName,
    int RecipeId,
    string RecipeName,
    string RecipeImageUrl,
    int Calories,
    int Proteins,
    DateOnly Date,
    string MealType,
    int Servings,
    bool IsCompleted,
    string? UserPhotoBase64,
    int? Rating,
    DateTime? CompletedAt);

public sealed record CommunityMealDto(
    int Id,
    string UserDisplayName,
    string RecipeName,
    string Photo,
    int? Rating,
    DateTime? CompletedAt);

public sealed record CreateMealPlanRequest(int RecipeId, DateOnly Date, string MealType, int Servings = 1);
public sealed record AutoGenerateWeekRequest(
    DateOnly WeekStartDate,
    int DailyCalorieTarget = 2000,
    int DefaultServings = 1);
public sealed record DuplicatePreviousWeekRequest(DateOnly WeekStartDate);
public sealed record AutoGenerateWeekResult(int MealsAdded);
public sealed record DuplicatePreviousWeekResult(int MealsAdded, bool PreviousWeekHasMeals);
public sealed record CompleteMealPlanRequest(string? UserPhotoBase64, int? Rating);
public sealed record CreateIngredientRequest(string Name, string Category, string Unit);
public sealed record CreateRecipeIngredientRequest(int IngredientId, double Quantity);
public sealed record CreateRecipeRequest(
    string Name,
    string Description,
    string Category,
    string OriginCountry,
    int PrepTimeMinutes,
    int Calories,
    int Proteins,
    int Carbs,
    int Fats,
    string ReferenceImageUrl,
    IReadOnlyList<CreateRecipeIngredientRequest> Ingredients);
public sealed record ShoppingListItemDto(string Category, string Name, string Unit, double Quantity);
public sealed record IngredientDto(int Id, string Name, string Category, string Unit);
