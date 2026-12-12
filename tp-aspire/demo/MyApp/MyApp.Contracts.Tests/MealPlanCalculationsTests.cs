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
            new ShoppingListPlan(false, [Ingredient(firstQuantity)]),
            new ShoppingListPlan(false, [Ingredient(secondQuantity)])
        };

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
            new ShoppingListPlan(true, [Ingredient(completedQuantity)]),
            new ShoppingListPlan(false, [Ingredient(plannedQuantity)])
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

    private static ShoppingListIngredient Ingredient(double quantity) =>
        new(1, "Féculents", "Riz", "g", quantity);
}
