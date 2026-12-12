using Microsoft.EntityFrameworkCore;

namespace MyApp.Persistence;

public sealed class TodoItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public bool IsCompleted { get; set; }
}

public sealed class TodoDbContext(DbContextOptions<TodoDbContext> options)
    : DbContext(options)
{
    public DbSet<TodoItem> Todos => Set<TodoItem>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<MealPlan> MealPlans => Set<MealPlan>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TodoItem>()
            .Property(todo => todo.Title)
            .HasMaxLength(100)
            .IsRequired();

        modelBuilder.Entity<Recipe>(entity =>
        {
            entity.Property(recipe => recipe.Name).HasMaxLength(160).IsRequired();
            entity.Property(recipe => recipe.Description).HasMaxLength(2000).IsRequired();
            entity.Property(recipe => recipe.Category).HasMaxLength(80).IsRequired();
            entity.Property(recipe => recipe.OriginCountry)
                .HasMaxLength(80)
                .HasDefaultValue("International")
                .IsRequired();
            entity.Property(recipe => recipe.ReferenceImageUrl).HasMaxLength(2000).IsRequired();
        });

        modelBuilder.Entity<Ingredient>(entity =>
        {
            entity.Property(ingredient => ingredient.Name).HasMaxLength(120).IsRequired();
            entity.Property(ingredient => ingredient.Category).HasMaxLength(80).IsRequired();
            entity.Property(ingredient => ingredient.Unit).HasMaxLength(20).IsRequired();
            entity.HasIndex(ingredient => ingredient.Name).IsUnique();
        });

        modelBuilder.Entity<RecipeIngredient>(entity =>
        {
            entity.HasIndex(link => new { link.RecipeId, link.IngredientId }).IsUnique();
            entity.HasOne(link => link.Recipe)
                .WithMany(recipe => recipe.RecipeIngredients)
                .HasForeignKey(link => link.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(link => link.Ingredient)
                .WithMany(ingredient => ingredient.RecipeIngredients)
                .HasForeignKey(link => link.IngredientId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MealPlan>(entity =>
        {
            entity.Property(meal => meal.UserId).HasMaxLength(200).IsRequired();
            entity.Property(meal => meal.UserDisplayName).HasMaxLength(200).IsRequired();
            entity.Property(meal => meal.MealType).HasMaxLength(40).IsRequired();
            entity.Property(meal => meal.Servings).HasDefaultValue(1).IsRequired();
            entity.Property(meal => meal.UserPhotoBase64).HasMaxLength(3_000_000);
            entity.HasIndex(meal => new { meal.UserId, meal.Date });
            entity.HasOne(meal => meal.Recipe)
                .WithMany(recipe => recipe.MealPlans)
                .HasForeignKey(meal => meal.RecipeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
