namespace MyApp.Contracts;

public sealed record ShoppingListPlan(
    bool IsCompleted,
    int Servings,
    IReadOnlyCollection<ShoppingListIngredient> Ingredients);

public sealed record ShoppingListIngredient(
    int IngredientId,
    string Category,
    string Name,
    string Unit,
    double Quantity);

public sealed record MealNutrition(DateOnly Date, int Calories);

public sealed record WeekRecipeCandidate(int RecipeId, int Calories);

public sealed record ExistingWeekMeal(DateOnly Date, string MealType, int RecipeId, int Calories);

public sealed record GeneratedWeekMeal(
    DateOnly Date,
    string MealType,
    int RecipeId,
    int Calories,
    int Servings);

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
            .SelectMany(plan => plan.Ingredients.Select(ingredient =>
                ingredient with { Quantity = ingredient.Quantity * plan.Servings }))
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

    public static IReadOnlyList<GeneratedWeekMeal> GenerateBalancedWeek(
        IEnumerable<WeekRecipeCandidate> recipes,
        DateOnly weekStartDate,
        int dailyCalorieTarget,
        IEnumerable<ExistingWeekMeal> existingMeals,
        int defaultServings = 1)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(existingMeals);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dailyCalorieTarget);
        if (defaultServings is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(defaultServings));

        var candidates = recipes
            .Where(recipe => recipe.RecipeId > 0 && recipe.Calories >= 0)
            .GroupBy(recipe => recipe.RecipeId)
            .Select(group => group.First())
            .OrderBy(recipe => recipe.RecipeId)
            .ToArray();
        var weekEndDate = weekStartDate.AddDays(7);
        var existing = existingMeals
            .Where(meal => meal.Date >= weekStartDate && meal.Date < weekEndDate)
            .ToArray();
        var recipeUseCounts = existing
            .GroupBy(meal => meal.RecipeId)
            .ToDictionary(group => group.Key, group => group.Count());
        var generated = new List<GeneratedWeekMeal>();
        var mealTypes = new[] { "Déjeuner", "Dîner" };

        for (var dayOffset = 0; dayOffset < 7; dayOffset++)
        {
            var date = weekStartDate.AddDays(dayOffset);
            var dayMeals = existing.Where(meal => meal.Date == date).ToArray();
            var remainingCalories = (long)dailyCalorieTarget -
                dayMeals.Sum(meal => (long)meal.Calories);
            if (remainingCalories < 0)
                continue;

            var openMealTypes = mealTypes
                .Where(mealType => !dayMeals.Any(meal =>
                    string.Equals(meal.MealType, mealType, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
            if (openMealTypes.Length == 0 || candidates.Length == 0)
                continue;

            var selections = GetCandidateSelections(candidates, openMealTypes.Length);
            var selection = selections
                .Where(option => option.Sum(recipe => (long)recipe.Calories) <= remainingCalories)
                .OrderByDescending(option => option.Length)
                .ThenByDescending(option => option.Select(recipe => recipe.RecipeId).Distinct().Count())
                .ThenBy(option => option.Max(recipe => recipeUseCounts.GetValueOrDefault(recipe.RecipeId)))
                .ThenBy(option => option.Sum(recipe => recipeUseCounts.GetValueOrDefault(recipe.RecipeId)))
                .ThenByDescending(option => option.Sum(recipe => (long)recipe.Calories))
                .ThenBy(option => option[0].RecipeId)
                .ThenBy(option => option.Length > 1 ? option[1].RecipeId : 0)
                .FirstOrDefault();

            if (selection is null)
                continue;

            for (var slot = 0; slot < selection.Length; slot++)
            {
                var recipe = selection[slot];
                generated.Add(new GeneratedWeekMeal(
                    date, openMealTypes[slot], recipe.RecipeId, recipe.Calories, defaultServings));
                recipeUseCounts[recipe.RecipeId] = recipeUseCounts.GetValueOrDefault(recipe.RecipeId) + 1;
            }
        }

        return generated;
    }

    private static IEnumerable<WeekRecipeCandidate[]> GetCandidateSelections(
        IReadOnlyList<WeekRecipeCandidate> recipes,
        int slotCount)
    {
        var singleSelections = recipes.Select(recipe => new[] { recipe });
        if (slotCount == 1)
            return singleSelections;

        var pairSelections =
            from first in recipes
            from second in recipes
            select new[] { first, second };
        return singleSelections.Concat(pairSelections);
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
