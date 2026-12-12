using MyApp.Contracts;
using Xunit;

namespace MyApp.Contracts.Tests;

public class MealPlanCalculationsTests
{
    [Theory]
    [InlineData(80d, 120d, 200d)]
    [InlineData(1.25d, 2.75d, 4d)]
    public void Shopping_list_accumulates_matching_ingredient_quantities(
        double firstQuantity,
        double secondQuantity,
        double expectedQuantity)
    {
        var plans = new[]
        {
            new ShoppingListPlan(false, 1, [Ingredient(firstQuantity)]),
            new ShoppingListPlan(false, 1, [Ingredient(secondQuantity)])
        };

        var items = MealPlanCalculations.CalculateShoppingList(plans);

        Assert.Single(items);
        Assert.Equal(expectedQuantity, items[0].Quantity);
    }

    [Theory]
    [InlineData(1, 80d)]
    [InlineData(2, 160d)]
    [InlineData(4, 320d)]
    public void Shopping_list_scales_quantities_by_servings(int servings, double expectedQuantity)
    {
        var plans = new[] { new ShoppingListPlan(false, servings, [Ingredient(80)]) };

        var items = MealPlanCalculations.CalculateShoppingList(plans);

        Assert.Single(items);
        Assert.Equal(expectedQuantity, items[0].Quantity);
    }

    [Theory]
    [InlineData(100d, 25d)]
    public void Shopping_list_ignores_completed_meals(
        double completedQuantity,
        double plannedQuantity)
    {
        var plans = new[]
        {
            new ShoppingListPlan(true, 4, [Ingredient(completedQuantity)]),
            new ShoppingListPlan(false, 1, [Ingredient(plannedQuantity)])
        };

        var items = MealPlanCalculations.CalculateShoppingList(plans);

        Assert.Single(items);
        Assert.Equal(plannedQuantity, items[0].Quantity);
    }

    [Theory]
    [InlineData(1200, 500, 1500, 1200, false)]
    [InlineData(1800, 300, 1500, 1800, true)]
    [InlineData(0, 800, 1500, 0, false)]
    public void Calorie_summary_filters_by_day_and_reports_goal_overrun(
        int todayCalories,
        int otherDayCalories,
        int goal,
        int expectedCalories,
        bool expectedOverrun)
    {
        var today = new DateOnly(2026, 12, 12);
        var summary = MealPlanCalculations.CalculateCalorieSummary(
            [
                new MealNutrition(today, todayCalories),
                new MealNutrition(today.AddDays(-1), otherDayCalories)
            ],
            today,
            goal);

        Assert.Equal(expectedCalories, summary.CaloriesConsumed);
        Assert.Equal(expectedOverrun, summary.ExceedsGoal);
    }

    [Theory]
    [InlineData(1500, 1000)]
    [InlineData(1200, 700)]
    public void Week_generation_respects_daily_target_and_keeps_occupied_slots(
        int dailyCalorieTarget,
        int occupiedMealCalories)
    {
        var weekStart = new DateOnly(2026, 12, 14);
        var recipes = new[]
        {
            new WeekRecipeCandidate(1, 600),
            new WeekRecipeCandidate(2, 500),
            new WeekRecipeCandidate(3, 400),
            new WeekRecipeCandidate(4, 370)
        };
        var existingMeals = new[]
        {
            new ExistingWeekMeal(weekStart, "Déjeuner", 99, occupiedMealCalories)
        };

        var generated = MealPlanCalculations.GenerateBalancedWeek(
            recipes, weekStart, dailyCalorieTarget, existingMeals, defaultServings: 3);

        Assert.DoesNotContain(generated, meal =>
            meal.Date == weekStart && meal.MealType == "Déjeuner");
        Assert.Contains(generated, meal =>
            meal.Date == weekStart && meal.MealType == "Dîner");
        Assert.All(Enumerable.Range(0, 7), offset =>
        {
            var date = weekStart.AddDays(offset);
            var totalCalories = existingMeals
                .Where(meal => meal.Date == date)
                .Sum(meal => meal.Calories) +
                generated.Where(meal => meal.Date == date).Sum(meal => meal.Calories);

            Assert.True(totalCalories <= dailyCalorieTarget);
        });
        Assert.All(generated, meal => Assert.Equal(3, meal.Servings));
        Assert.True(generated.Select(meal => meal.RecipeId).Distinct().Count() > 1);
    }

    private static ShoppingListIngredient Ingredient(double quantity) =>
        new(1, "Féculents", "Riz", "g", quantity);
}
