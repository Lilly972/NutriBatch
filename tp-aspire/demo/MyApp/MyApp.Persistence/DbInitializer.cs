using System.Text;
using Microsoft.EntityFrameworkCore;

namespace MyApp.Persistence;

public static class DbInitializer
{
    public static async Task InitializeAsync(TodoDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);
        var catalog = BuildCatalog();
        if (await db.Recipes.AnyAsync(cancellationToken))
        {
            var demoOrigins = catalog.Recipes.ToDictionary(
                recipe => recipe.Name,
                recipe => recipe.OriginCountry,
                StringComparer.OrdinalIgnoreCase);
            var demoRecipeNames = demoOrigins.Keys.ToArray();
            var existingDemoRecipes = await db.Recipes
                .Where(recipe =>
                    recipe.OriginCountry == "International" &&
                    demoRecipeNames.Contains(recipe.Name))
                .ToListAsync(cancellationToken);

            foreach (var recipe in existingDemoRecipes)
                recipe.OriginCountry = demoOrigins[recipe.Name];

            if (existingDemoRecipes.Count > 0)
                await db.SaveChangesAsync(cancellationToken);
            return;
        }

        db.Recipes.AddRange(catalog.Recipes);
        await db.SaveChangesAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        db.MealPlans.AddRange(
            DemoMeal(catalog.Recipes[0], "Camille", today.AddDays(-1), "Dîner", 5, "#e7a54a"),
            DemoMeal(catalog.Recipes[1], "Thomas", today.AddDays(-2), "Déjeuner", 4, "#3b9b89"),
            DemoMeal(catalog.Recipes[2], "Lina", today.AddDays(-3), "Dîner", 5, "#7b9b58"));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static (List<Recipe> Recipes, List<Ingredient> Ingredients) BuildCatalog()
    {
        var ingredients = new Dictionary<string, Ingredient>(StringComparer.OrdinalIgnoreCase);
        Ingredient Get(string name, string category, string unit)
        {
            if (!ingredients.TryGetValue(name, out var ingredient))
            {
                ingredient = new Ingredient { Name = name, Category = category, Unit = unit };
                ingredients.Add(name, ingredient);
            }

            return ingredient;
        }

        Recipe Make(
            string name, string description, string category, string originCountry, int time, int calories,
            int proteins, int carbs, int fats, string tint,
            params (string Name, string Category, string Unit, double Quantity)[] items)
        {
            var recipe = new Recipe
            {
                Name = name,
                Description = description,
                Category = category,
                OriginCountry = originCountry,
                PrepTimeMinutes = time,
                Calories = calories,
                Proteins = proteins,
                Carbs = carbs,
                Fats = fats,
                ReferenceImageUrl = Illustration(name, tint)
            };
            foreach (var item in items)
                recipe.RecipeIngredients.Add(new RecipeIngredient
                {
                    Ingredient = Get(item.Name, item.Category, item.Unit),
                    Quantity = item.Quantity
                });
            return recipe;
        }

        var recipes = new List<Recipe>
        {
            Make("Curry de poulet au lait de coco", "Poulet tendre, lait de coco et riz parfumé au curry.", "Protéiné", "Inde", 35, 560, 42, 58, 18, "#e9a43c",
                ("Poulet", "Protéines", "g", 150), ("Riz basmati", "Féculents", "g", 80), ("Lait de coco", "Épicerie & Produits laitiers", "ml", 100), ("Oignon", "Légumes", "pièce(s)", 0.5), ("Pâte de curry", "Épicerie & Produits laitiers", "g", 15)),
            Make("Bowl saumon avocat et riz vinaigré", "Un bowl frais au saumon, avocat mûr et riz vinaigré.", "Équilibré", "Japon", 30, 610, 35, 64, 24, "#e47e61",
                ("Saumon", "Protéines", "g", 130), ("Riz à sushi", "Féculents", "g", 75), ("Avocat", "Légumes", "pièce(s)", 0.5), ("Concombre", "Légumes", "g", 60), ("Vinaigre de riz", "Épicerie & Produits laitiers", "ml", 15)),
            Make("Poêlée de légumes croquants et tofu grillé", "Des légumes colorés sautés avec du tofu doré et une touche de soja.", "Végétarien", "Chine", 25, 430, 27, 44, 16, "#68a77c",
                ("Tofu ferme", "Protéines", "g", 150), ("Brocoli", "Légumes", "g", 100), ("Poivron", "Légumes", "pièce(s)", 0.5), ("Nouilles de riz", "Féculents", "g", 60), ("Sauce soja", "Épicerie & Produits laitiers", "ml", 15)),
            Make("Pâtes complètes bolognaise maison", "Une sauce mijotée aux tomates et au bœuf, servie avec des pâtes complètes.", "Protéiné", "Italie", 40, 590, 36, 72, 17, "#bd674d",
                ("Bœuf haché", "Protéines", "g", 120), ("Pâtes complètes", "Féculents", "g", 80), ("Tomates concassées", "Légumes", "g", 150), ("Carotte", "Légumes", "pièce(s)", 0.5), ("Parmesan", "Épicerie & Produits laitiers", "g", 10)),
            Make("Omelette aux champignons et épinards", "Omelette moelleuse aux champignons poêlés et jeunes pousses d'épinards.", "Express", "France", 15, 370, 28, 12, 24, "#8cae63",
                ("Œufs", "Protéines", "pièce(s)", 2), ("Champignons", "Légumes", "g", 100), ("Épinards", "Légumes", "g", 60), ("Emmental", "Épicerie & Produits laitiers", "g", 20), ("Pain complet", "Féculents", "g", 40)),
            Make("Wrap poulet crudités et sauce yaourt", "Un wrap pratique garni de poulet grillé, de crudités et d'une sauce au yaourt.", "Express", "Liban", 20, 480, 38, 48, 14, "#d58a55",
                ("Poulet", "Protéines", "g", 120), ("Tortilla de blé", "Féculents", "pièce(s)", 1), ("Laitue", "Légumes", "g", 30), ("Tomate", "Légumes", "pièce(s)", 0.5), ("Yaourt nature", "Épicerie & Produits laitiers", "g", 40))
        };

        return (recipes, ingredients.Values.ToList());
    }

    private static MealPlan DemoMeal(Recipe recipe, string displayName, DateOnly date, string mealType, int rating, string tint) =>
        new()
        {
            Recipe = recipe,
            UserId = $"demo-{displayName.ToLowerInvariant()}",
            UserDisplayName = displayName,
            Date = date,
            MealType = mealType,
            IsCompleted = true,
            Rating = rating,
            CompletedAt = DateTime.UtcNow.AddDays(-(DateTime.UtcNow.Date - date.ToDateTime(TimeOnly.MinValue)).Days),
            UserPhotoBase64 = Illustration($"Cuisiné par {displayName}", tint)
        };

    private static string Illustration(string title, string tint)
    {
        var safeTitle = System.Net.WebUtility.HtmlEncode(title);
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"900\" height=\"560\" viewBox=\"0 0 900 560\"><rect width=\"900\" height=\"560\" fill=\"{tint}\"/><circle cx=\"450\" cy=\"270\" r=\"175\" fill=\"#fff\" opacity=\".88\"/><circle cx=\"450\" cy=\"270\" r=\"140\" fill=\"#f3ead8\"/><path d=\"M340 270c45-80 175-80 220 0-45 80-175 80-220 0\" fill=\"{tint}\" opacity=\".8\"/><text x=\"450\" y=\"500\" text-anchor=\"middle\" font-family=\"Arial\" font-size=\"28\" fill=\"#fff\">{safeTitle}</text></svg>";
        return $"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(svg))}";
    }
}
