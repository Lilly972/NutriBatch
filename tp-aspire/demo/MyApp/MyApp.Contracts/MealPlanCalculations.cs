namespace MyApp.Contracts;

public sealed record ShoppingListPlan(
    bool IsCompleted,
    IReadOnlyCollection<ShoppingListIngredient> Ingredients);

public sealed record ShoppingListIngredient(
    int IngredientId,
    string Category,
    string Name,
    string Unit,
    double Quantity);

public sealed record MealNutrition(DateOnly Date, int Calories);

public sealed record CalorieSummary(int CaloriesConsumed, int CalorieGoal)
{
    public bool ExceedsGoal => CaloriesConsumed > CalorieGoal;
}

public static class MealPlanCalculations
{
    public static IReadOnlyList<ShoppingListItemDto> CalculateShoppingList(
        IEnumerable<ShoppingListPlan> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);

        return plans
            .Where(plan => !plan.IsCompleted)
            .SelectMany(plan => plan.Ingredients)
            .GroupBy(ingredient => new
            {
                ingredient.IngredientId,
                ingredient.Category,
                ingredient.Name,
                ingredient.Unit
            })
            .Select(group => new ShoppingListItemDto(
                group.Key.Category,
                group.Key.Name,
                group.Key.Unit,
                group.Sum(ingredient => ingredient.Quantity)))
            .OrderBy(item => item.Category)
            .ThenBy(item => item.Name)
            .ToArray();
    }

    public static CalorieSummary CalculateCalorieSummary(
        IEnumerable<MealNutrition> meals,
        DateOnly date,
        int calorieGoal)
    {
        ArgumentNullException.ThrowIfNull(meals);

        var caloriesConsumed = meals
            .Where(meal => meal.Date == date)
            .Sum(meal => meal.Calories);

        return new CalorieSummary(caloriesConsumed, calorieGoal);
    }
}
