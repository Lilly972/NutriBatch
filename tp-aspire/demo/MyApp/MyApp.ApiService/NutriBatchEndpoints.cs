using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using MyApp.Contracts;
using MyApp.Persistence;

namespace MyApp.ApiService;

public static class NutriBatchEndpoints
{
    private const int MaxPhotoBytes = 2 * 1024 * 1024;
    private static readonly string[] MealTypes = ["Déjeuner", "Dîner", "Collation"];

    public static IEndpointRouteBuilder MapNutriBatchEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/recipes", async (
            string? search, int? maxCalories, string? country, TodoDbContext db, CancellationToken ct) =>
        {
            var query = db.Recipes.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(recipe => recipe.Name.Contains(term) || recipe.Category.Contains(term));
            }

            if (maxCalories is >= 0)
                query = query.Where(recipe => recipe.Calories <= maxCalories.Value);

            query = query.Where(RecipeCountryFilter.For<Recipe>(recipe => recipe.OriginCountry, country));

            var recipes = await query
                .Include(recipe => recipe.RecipeIngredients)
                .ThenInclude(link => link.Ingredient)
                .OrderBy(recipe => recipe.Name)
                .ToListAsync(ct);
            return Results.Ok(recipes.Select(ToRecipeDto));
        }).AllowAnonymous();

        endpoints.MapGet("/api/recipes/{id:int}", async (int id, TodoDbContext db, CancellationToken ct) =>
        {
            var recipe = await db.Recipes.AsNoTracking()
                .Include(item => item.RecipeIngredients)
                .ThenInclude(link => link.Ingredient)
                .SingleOrDefaultAsync(item => item.Id == id, ct);
            return recipe is null ? Results.NotFound() : Results.Ok(ToRecipeDto(recipe));
        }).AllowAnonymous();

        endpoints.MapGet("/api/community-feed", async (TodoDbContext db, CancellationToken ct) =>
        {
            var meals = await db.MealPlans.AsNoTracking()
                .Where(meal => meal.IsCompleted && meal.UserPhotoBase64 != null)
                .Include(meal => meal.Recipe)
                .OrderByDescending(meal => meal.CompletedAt)
                .ToListAsync(ct);
            return Results.Ok(meals.Select(meal => new CommunityMealDto(
                meal.Id, meal.UserDisplayName, meal.Recipe.Name,
                meal.UserPhotoBase64!, meal.Rating, meal.CompletedAt)));
        }).AllowAnonymous();

        endpoints.MapGet("/api/mealplans", async (ClaimsPrincipal user, TodoDbContext db, CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            if (userId is null)
                return Results.Unauthorized();
            var meals = await db.MealPlans.AsNoTracking()
                .Where(meal => meal.UserId == userId)
                .Include(meal => meal.Recipe)
                .OrderBy(meal => meal.Date)
                .ThenBy(meal => meal.MealType)
                .ToListAsync(ct);
            return Results.Ok(meals.Select(ToMealPlanDto));
        }).RequireAuthorization();

        endpoints.MapPost("/api/mealplans", async (
            CreateMealPlanRequest request, ClaimsPrincipal user, TodoDbContext db, CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            if (userId is null)
                return Results.Unauthorized();
            if (request.Servings is < 1 or > 10)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.Servings)] = ["Le nombre de portions doit être compris entre 1 et 10."]
                });
            if (!MealTypes.Contains(request.MealType, StringComparer.Ordinal))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.MealType)] = ["Choisissez Déjeuner, Dîner ou Collation."]
                });
            var recipe = await db.Recipes.FindAsync([request.RecipeId], ct);
            if (recipe is null)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.RecipeId)] = ["La recette sélectionnée n'existe pas."]
                });

            var meal = new MealPlan
            {
                UserId = userId,
                UserDisplayName = GetDisplayName(user),
                RecipeId = recipe.Id,
                Date = request.Date,
                MealType = request.MealType,
                Servings = request.Servings
            };
            db.MealPlans.Add(meal);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/mealplans/{meal.Id}", new MealPlanDto(
                meal.Id, meal.UserDisplayName, recipe.Id, recipe.Name, recipe.ReferenceImageUrl,
                recipe.Calories, recipe.Proteins, meal.Date, meal.MealType, meal.Servings,
                false, null, null, null));
        }).RequireAuthorization();

        endpoints.MapPost("/api/mealplans/auto-generate", async (
            AutoGenerateWeekRequest request, ClaimsPrincipal user, TodoDbContext db, CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            if (userId is null)
                return Results.Unauthorized();
            if (!IsValidWeekStartDate(request.WeekStartDate))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.WeekStartDate)] = ["La date de début ne permet pas de représenter une semaine complète."]
                });
            if (request.DailyCalorieTarget is < 1 or > 10000)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.DailyCalorieTarget)] = ["L'objectif calorique doit être compris entre 1 et 10 000."]
                });
            if (request.DefaultServings is < 1 or > 10)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.DefaultServings)] = ["Le nombre de portions doit être compris entre 1 et 10."]
                });

            var weekEndDate = request.WeekStartDate.AddDays(7);
            var recipes = await db.Recipes.AsNoTracking()
                .OrderBy(recipe => recipe.Id)
                .Select(recipe => new WeekRecipeCandidate(recipe.Id, recipe.Calories))
                .ToListAsync(ct);
            var existingMeals = await db.MealPlans.AsNoTracking()
                .Where(meal =>
                    meal.UserId == userId &&
                    meal.Date >= request.WeekStartDate &&
                    meal.Date < weekEndDate)
                .Select(meal => new ExistingWeekMeal(
                    meal.Date, meal.MealType, meal.RecipeId, meal.Recipe.Calories))
                .ToListAsync(ct);
            var generatedMeals = MealPlanCalculations.GenerateBalancedWeek(
                recipes,
                request.WeekStartDate,
                request.DailyCalorieTarget,
                existingMeals,
                request.DefaultServings);

            var newMealPlans = generatedMeals.Select(meal => new MealPlan
            {
                UserId = userId,
                UserDisplayName = GetDisplayName(user),
                RecipeId = meal.RecipeId,
                Date = meal.Date,
                MealType = meal.MealType,
                Servings = meal.Servings
            }).ToArray();
            if (newMealPlans.Length > 0)
            {
                db.MealPlans.AddRange(newMealPlans);
                await db.SaveChangesAsync(ct);
            }

            return Results.Ok(new AutoGenerateWeekResult(newMealPlans.Length));
        }).RequireAuthorization();

        endpoints.MapPost("/api/mealplans/duplicate-previous-week", async (
            DuplicatePreviousWeekRequest request, ClaimsPrincipal user, TodoDbContext db, CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            if (userId is null)
                return Results.Unauthorized();
            if (!IsValidWeekStartDate(request.WeekStartDate))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.WeekStartDate)] = ["La date de début ne permet pas de représenter une semaine complète."]
                });

            var previousWeekStart = request.WeekStartDate.AddDays(-7);
            var previousWeekMeals = await db.MealPlans.AsNoTracking()
                .Where(meal =>
                    meal.UserId == userId &&
                    meal.Date >= previousWeekStart &&
                    meal.Date < request.WeekStartDate)
                .OrderBy(meal => meal.Date)
                .ThenBy(meal => meal.MealType)
                .ToListAsync(ct);
            if (previousWeekMeals.Count == 0)
                return Results.Ok(new DuplicatePreviousWeekResult(0, false));

            var targetWeekEnd = request.WeekStartDate.AddDays(7);
            var occupiedSlots = await db.MealPlans.AsNoTracking()
                .Where(meal =>
                    meal.UserId == userId &&
                    meal.Date >= request.WeekStartDate &&
                    meal.Date < targetWeekEnd)
                .Select(meal => new { meal.Date, meal.MealType })
                .ToListAsync(ct);
            var occupiedSlotKeys = occupiedSlots
                .Select(meal => (meal.Date, meal.MealType))
                .ToHashSet();
            var copies = new List<MealPlan>();
            foreach (var meal in previousWeekMeals)
            {
                var targetDate = meal.Date.AddDays(7);
                if (!occupiedSlotKeys.Add((targetDate, meal.MealType)))
                    continue;

                copies.Add(new MealPlan
                {
                    UserId = userId,
                    UserDisplayName = GetDisplayName(user),
                    RecipeId = meal.RecipeId,
                    Date = targetDate,
                    MealType = meal.MealType,
                    Servings = meal.Servings,
                    IsCompleted = false,
                    UserPhotoBase64 = null,
                    Rating = null,
                    CompletedAt = null
                });
            }

            if (copies.Count > 0)
            {
                db.MealPlans.AddRange(copies);
                await db.SaveChangesAsync(ct);
            }

            return Results.Ok(new DuplicatePreviousWeekResult(copies.Count, true));
        }).RequireAuthorization();

        endpoints.MapPost("/api/mealplans/{id:int}/complete", async (
            int id, CompleteMealPlanRequest request, ClaimsPrincipal user, TodoDbContext db,
            IHubContext<CommunityHub> communityHub, CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            if (userId is null)
                return Results.Unauthorized();
            if (request.Rating is < 1 or > 5)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.Rating)] = ["La note doit être comprise entre 1 et 5."]
                });
            if (!IsValidPhotoDataUri(request.UserPhotoBase64))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.UserPhotoBase64)] = ["Une photo valide de 2 Mo maximum est requise."]
                });

            var meal = await db.MealPlans
                .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, ct);
            if (meal is null)
                return Results.NotFound();

            meal.IsCompleted = true;
            meal.UserPhotoBase64 = request.UserPhotoBase64;
            meal.Rating = request.Rating;
            meal.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            await communityHub.Clients.All.SendAsync("MealCompleted", ct);
            return Results.NoContent();
        }).RequireAuthorization();

        endpoints.MapDelete("/api/mealplans/{id:int}", async (
            int id, ClaimsPrincipal user, TodoDbContext db, CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            if (userId is null)
                return Results.Unauthorized();
            var meal = await db.MealPlans
                .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, ct);
            if (meal is null)
                return Results.NotFound();
            db.MealPlans.Remove(meal);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization();

        endpoints.MapGet("/api/shopping-list", async (
            ClaimsPrincipal user, TodoDbContext db, CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            if (userId is null)
                return Results.Unauthorized();
            var plans = await db.MealPlans.AsNoTracking()
                .Where(meal => meal.UserId == userId)
                .Include(meal => meal.Recipe)
                .ThenInclude(recipe => recipe.RecipeIngredients)
                .ThenInclude(link => link.Ingredient)
                .ToListAsync(ct);
            var shoppingList = MealPlanCalculations.CalculateShoppingList(plans.Select(meal =>
                new ShoppingListPlan(
                    meal.IsCompleted,
                    meal.Servings,
                    meal.Recipe.RecipeIngredients.Select(link => new ShoppingListIngredient(
                        link.IngredientId,
                        link.Ingredient.Category,
                        link.Ingredient.Name,
                        link.Ingredient.Unit,
                        link.Quantity)).ToArray())));
            return Results.Ok(shoppingList);
        }).RequireAuthorization();

        endpoints.MapGet("/api/ingredients", async (TodoDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Ingredients.AsNoTracking()
                .OrderBy(ingredient => ingredient.Category)
                .ThenBy(ingredient => ingredient.Name)
                .Select(ingredient => new IngredientDto(ingredient.Id, ingredient.Name, ingredient.Category, ingredient.Unit))
                .ToListAsync(ct)))
            .RequireAuthorization("NutriBatchAdmin");

        endpoints.MapPost("/api/ingredients", async (
            CreateIngredientRequest request, TodoDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.Category) ||
                string.IsNullOrWhiteSpace(request.Unit))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["Ingredient"] = ["Le nom, la catégorie et l'unité sont obligatoires."]
                });
            var name = request.Name.Trim();
            if (await db.Ingredients.AnyAsync(item => item.Name == name, ct))
                return Results.Conflict(new { message = "Cet ingrédient existe déjà." });

            var ingredient = new Ingredient
            {
                Name = name,
                Category = request.Category.Trim(),
                Unit = request.Unit.Trim()
            };
            db.Ingredients.Add(ingredient);
            await db.SaveChangesAsync(ct);
            return Results.Created("/api/ingredients",
                new IngredientDto(ingredient.Id, ingredient.Name, ingredient.Category, ingredient.Unit));
        }).RequireAuthorization("NutriBatchAdmin");

        endpoints.MapPost("/api/recipes", async (
            CreateRecipeRequest request, TodoDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.Category) ||
                string.IsNullOrWhiteSpace(request.OriginCountry) || request.OriginCountry.Trim().Length > 80 ||
                request.PrepTimeMinutes <= 0 ||
                request.Calories < 0 || request.Proteins < 0 || request.Carbs < 0 || request.Fats < 0 ||
                request.Ingredients is null || request.Ingredients.Count == 0 ||
                request.Ingredients.Any(item => item is null || item.Quantity <= 0) ||
                request.Ingredients.Select(item => item.IngredientId).Distinct().Count() != request.Ingredients.Count)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["Recipe"] = ["Vérifiez les champs de la recette et ajoutez des ingrédients avec des quantités positives et uniques."]
                });

            var ingredientIds = request.Ingredients.Select(item => item.IngredientId).ToArray();
            var ingredients = await db.Ingredients
                .Where(item => ingredientIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, ct);
            if (ingredients.Count != ingredientIds.Length)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.Ingredients)] = ["Un ou plusieurs ingrédients n'existent pas."]
                });

            var recipe = new Recipe
            {
                Name = request.Name.Trim(),
                Description = request.Description?.Trim() ?? "",
                Category = request.Category.Trim(),
                OriginCountry = request.OriginCountry.Trim(),
                PrepTimeMinutes = request.PrepTimeMinutes,
                Calories = request.Calories,
                Proteins = request.Proteins,
                Carbs = request.Carbs,
                Fats = request.Fats,
                ReferenceImageUrl = string.IsNullOrWhiteSpace(request.ReferenceImageUrl)
                    ? CreatePlaceholderImage(request.Name.Trim())
                    : request.ReferenceImageUrl.Trim(),
                RecipeIngredients = request.Ingredients.Select(item => new RecipeIngredient
                {
                    IngredientId = item.IngredientId,
                    Quantity = item.Quantity
                }).ToList()
            };
            db.Recipes.Add(recipe);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/recipes/{recipe.Id}", new { recipe.Id, recipe.Name });
        }).RequireAuthorization("NutriBatchAdmin");

        endpoints.MapDelete("/api/recipes/{id:int}", async (
            int id, TodoDbContext db, CancellationToken ct) =>
        {
            var recipe = await db.Recipes
                .Include(item => item.RecipeIngredients)
                .SingleOrDefaultAsync(item => item.Id == id, ct);
            if (recipe is null)
                return Results.NotFound();
            if (await db.MealPlans.AnyAsync(item => item.RecipeId == id, ct))
                return Results.Conflict(new { message = "Impossible de supprimer une recette déjà planifiée." });
            db.Recipes.Remove(recipe);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("NutriBatchAdmin");

        endpoints.MapDelete("/api/admin/mealplans/{id:int}/photo", async (
            int id, TodoDbContext db, IHubContext<CommunityHub> communityHub, CancellationToken ct) =>
        {
            var meal = await db.MealPlans.FindAsync([id], ct);
            if (meal is null)
                return Results.NotFound();
            meal.UserPhotoBase64 = null;
            await db.SaveChangesAsync(ct);
            await communityHub.Clients.All.SendAsync("FeedUpdated", ct);
            return Results.NoContent();
        }).RequireAuthorization("NutriBatchAdmin");

        return endpoints;
    }

    private static string? GetUserId(ClaimsPrincipal user) =>
        user.FindFirstValue("sub") ??
        user.FindFirstValue(ClaimTypes.NameIdentifier) ??
        user.FindFirstValue("preferred_username");

    private static bool IsValidWeekStartDate(DateOnly date) =>
        date >= DateOnly.MinValue.AddDays(7) &&
        date <= DateOnly.MaxValue.AddDays(-7);

    private static string GetDisplayName(ClaimsPrincipal user) =>
        user.FindFirstValue("preferred_username") ??
        user.FindFirstValue(ClaimTypes.Name) ??
        GetUserId(user) ??
        "Membre";

    private static RecipeDto ToRecipeDto(Recipe recipe) => new(
        recipe.Id, recipe.Name, recipe.Description, recipe.Category, recipe.OriginCountry,
        recipe.PrepTimeMinutes, recipe.Calories, recipe.Proteins, recipe.Carbs, recipe.Fats,
        recipe.ReferenceImageUrl,
        recipe.RecipeIngredients
            .OrderBy(link => link.Ingredient.Name)
            .Select(link => new RecipeIngredientDto(
                link.Ingredient.Name, link.Ingredient.Category, link.Ingredient.Unit, link.Quantity))
            .ToList());

    private static MealPlanDto ToMealPlanDto(MealPlan meal) => new(
        meal.Id, meal.UserDisplayName, meal.RecipeId, meal.Recipe.Name, meal.Recipe.ReferenceImageUrl,
        meal.Recipe.Calories, meal.Recipe.Proteins, meal.Date, meal.MealType, meal.Servings,
        meal.IsCompleted, meal.UserPhotoBase64, meal.Rating, meal.CompletedAt);

    private static bool IsValidPhotoDataUri(string? photo)
    {
        if (string.IsNullOrWhiteSpace(photo) || photo.Length > (MaxPhotoBytes * 4 / 3) + 128)
            return false;
        var comma = photo.IndexOf(',');
        if (comma < 0 || !photo.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) ||
            !photo[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
            return false;

        var base64 = photo[(comma + 1)..];
        var buffer = new byte[MaxPhotoBytes + 1];
        return Convert.TryFromBase64String(base64, buffer, out var bytesWritten) &&
            bytesWritten is > 0 and <= MaxPhotoBytes;
    }

    private static string CreatePlaceholderImage(string title)
    {
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"640\" height=\"400\"><rect width=\"100%\" height=\"100%\" fill=\"#d9efe5\"/><text x=\"50%\" y=\"50%\" dominant-baseline=\"middle\" text-anchor=\"middle\" font-family=\"Arial\" font-size=\"24\" fill=\"#214b3a\">{System.Net.WebUtility.HtmlEncode(title)}</text></svg>";
        return $"data:image/svg+xml;base64,{Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(svg))}";
    }
}
