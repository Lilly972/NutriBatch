using System.Text.Json;
using MyApp.Contracts;

namespace MyApp.Contracts.Tests;

public class NutritionContractsTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public void CreateMealPlanRequest_round_trips_DateOnly_and_meal_type()
    {
        const string payload = """{"recipeId":4,"date":"2026-03-19","mealType":"Dîner"}""";

        var request = JsonSerializer.Deserialize<CreateMealPlanRequest>(payload, WebJson);

        Assert.NotNull(request);
        Assert.Equal(4, request.RecipeId);
        Assert.Equal(new DateOnly(2026, 3, 19), request.Date);
        Assert.Equal("Dîner", request.MealType);
    }

    [Fact]
    public void RecipeDto_keeps_macros_and_nested_ingredient_contract()
    {
        var recipe = new RecipeDto(
            7, "Bowl", "Description", "Équilibré", "Japon", 20, 510, 32, 54, 18,
            "https://example.test/recipe.jpg",
            [new RecipeIngredientDto("Riz", "Féculents", "g", 80)]);

        var json = JsonSerializer.Serialize(recipe, WebJson);
        var restored = JsonSerializer.Deserialize<RecipeDto>(json, WebJson);

        Assert.NotNull(restored);
        Assert.Equal(510, restored.Calories);
        Assert.Equal(32, restored.Proteins);
        Assert.Equal("Japon", restored.OriginCountry);
        Assert.Equal("Riz", Assert.Single(restored.Ingredients).Name);
        Assert.Equal(80, restored.Ingredients[0].Quantity);
    }
}
