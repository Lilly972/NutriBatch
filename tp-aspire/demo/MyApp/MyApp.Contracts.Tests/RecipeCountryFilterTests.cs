using MyApp.Contracts;

namespace MyApp.Contracts.Tests;

public class RecipeCountryFilterTests
{
    private sealed record RecipeOrigin(string OriginCountry);

    [Theory]
    [InlineData("France", "france", true)]
    [InlineData("Japon", " JAPON ", true)]
    [InlineData("Italie", "France", false)]
    public void Country_filter_matches_without_case_sensitivity(
        string originCountry,
        string country,
        bool expected)
    {
        var predicate = RecipeCountryFilter
            .For<RecipeOrigin>(recipe => recipe.OriginCountry, country)
            .Compile();

        Assert.Equal(expected, predicate(new RecipeOrigin(originCountry)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_country_does_not_filter_recipes(string? country)
    {
        var predicate = RecipeCountryFilter
            .For<RecipeOrigin>(recipe => recipe.OriginCountry, country)
            .Compile();

        Assert.True(predicate(new RecipeOrigin("France")));
    }
}
