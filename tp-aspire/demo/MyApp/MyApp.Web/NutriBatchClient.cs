using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Authorization;
using MyApp.Contracts;

namespace MyApp.Web;

public sealed class NutriBatchClient(
    HttpClient http,
    AuthenticationStateProvider authenticationStateProvider)
{
    public Task<List<RecipeDto>> GetRecipesAsync(
        string? search, int? maxCalories, string? country = null, CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        if (maxCalories is > 0)
            query.Add($"maxCalories={maxCalories.Value}");
        if (!string.IsNullOrWhiteSpace(country))
            query.Add($"country={Uri.EscapeDataString(country.Trim())}");
        var suffix = query.Count == 0 ? "" : $"?{string.Join("&", query)}";
        return GetAsync<List<RecipeDto>>($"/api/recipes{suffix}", false, cancellationToken);
    }

    public Task<List<CommunityMealDto>> GetCommunityFeedAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<CommunityMealDto>>("/api/community-feed", false, cancellationToken);

    public Task<List<MealPlanDto>> GetMealPlansAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<MealPlanDto>>("/api/mealplans", true, cancellationToken);

    public Task AddMealPlanAsync(CreateMealPlanRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Post, "/api/mealplans", request, true, cancellationToken);

    public Task<AutoGenerateWeekResult> AutoGenerateWeekAsync(
        AutoGenerateWeekRequest request, CancellationToken cancellationToken = default) =>
        SendForResultAsync<AutoGenerateWeekResult>(
            "/api/mealplans/auto-generate", request, cancellationToken);

    public Task<DuplicatePreviousWeekResult> DuplicatePreviousWeekAsync(
        DuplicatePreviousWeekRequest request, CancellationToken cancellationToken = default) =>
        SendForResultAsync<DuplicatePreviousWeekResult>(
            "/api/mealplans/duplicate-previous-week", request, cancellationToken);

    public Task CompleteMealPlanAsync(
        int id, CompleteMealPlanRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Post, $"/api/mealplans/{id}/complete", request, true, cancellationToken);

    public Task DeleteMealPlanAsync(int id, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"/api/mealplans/{id}", null, true, cancellationToken);

    public Task<List<ShoppingListItemDto>> GetShoppingListAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<ShoppingListItemDto>>("/api/shopping-list", true, cancellationToken);

    public Task<List<IngredientDto>> GetIngredientsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<IngredientDto>>("/api/ingredients", true, cancellationToken);

    public Task AddIngredientAsync(CreateIngredientRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Post, "/api/ingredients", request, true, cancellationToken);

    public Task AddRecipeAsync(CreateRecipeRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Post, "/api/recipes", request, true, cancellationToken);

    public Task DeleteRecipeAsync(int id, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"/api/recipes/{id}", null, true, cancellationToken);

    public Task DeletePhotoAsync(int id, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"/api/admin/mealplans/{id}/photo", null, true, cancellationToken);

    private async Task<T> GetAsync<T>(string uri, bool authorized, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (authorized)
            request.Headers.Authorization = await GetAuthorizationHeaderAsync();
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new InvalidOperationException($"La réponse de {uri} est vide.");
    }

    private async Task SendAsync(
        HttpMethod method, string uri, object? body, bool authorized, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, uri);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (authorized)
            request.Headers.Authorization = await GetAuthorizationHeaderAsync();
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<T> SendForResultAsync<T>(
        string uri, object body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = await GetAuthorizationHeaderAsync();
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new InvalidOperationException($"La réponse de {uri} est vide.");
    }

    private async Task<AuthenticationHeaderValue> GetAuthorizationHeaderAsync()
    {
        var state = await authenticationStateProvider.GetAuthenticationStateAsync();
        var token = state.User.FindFirst("nutribatch_access_token")?.Value;
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Jeton d'accès absent. Reconnectez-vous.");
        return new AuthenticationHeaderValue("Bearer", token);
    }
}
