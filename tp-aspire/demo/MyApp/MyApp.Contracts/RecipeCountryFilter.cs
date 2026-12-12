using System.Linq.Expressions;

namespace MyApp.Contracts;

public static class RecipeCountryFilter
{
    public static Expression<Func<T, bool>> For<T>(
        Expression<Func<T, string>> originCountrySelector,
        string? country)
    {
        if (string.IsNullOrWhiteSpace(country))
            return _ => true;

        var toLower = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;
        var normalizedCountry = Expression.Call(originCountrySelector.Body, toLower);
        var requestedCountry = Expression.Constant(country.Trim().ToLowerInvariant());
        var match = Expression.Equal(normalizedCountry, requestedCountry);

        return Expression.Lambda<Func<T, bool>>(match, originCountrySelector.Parameters);
    }
}
