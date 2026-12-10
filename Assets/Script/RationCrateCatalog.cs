using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Purchasable ration crates. Each crate bundles every ingredient a recipe
/// needs, so the market can sell one convenient package per dish instead of
/// making the player collect the individual rows. Entries are built from
/// <see cref="RecipeCatalog"/> so new recipes show up automatically.
/// </summary>
public static class RationCrateCatalog
{
    public sealed class Entry
    {
        public readonly Recipe Recipe;
        public readonly string Name;
        public readonly List<string> Ingredients;
        public readonly int Price;

        public Entry(Recipe recipe, List<string> ingredients)
        {
            Recipe = recipe;
            Name = recipe != null && !string.IsNullOrEmpty(recipe.recipeName)
                ? recipe.recipeName
                : "Ration crate";
            Ingredients = ingredients;

            int total = 0;
            foreach (string ingredient in ingredients)
                total += IngredientCatalog.BuyPriceOf(ingredient);
            Price = total;
        }

        public int IngredientCount => Ingredients != null ? Ingredients.Count : 0;

        public string Contents
        {
            get
            {
                if (Ingredients == null || Ingredients.Count == 0)
                    return "No ingredients";

                return string.Join(" · ", Ingredients);
            }
        }

        public Color Color
        {
            get
            {
                if (Ingredients == null || Ingredients.Count == 0)
                    return new Color(0.55f, 0.58f, 0.62f, 1f);

                return IngredientCatalog.ColorOf(Ingredients[0]);
            }
        }
    }

    private static List<Entry> entries;

    /// <summary>One crate per recipe, sorted by dish name by RecipeCatalog.</summary>
    public static List<Entry> All
    {
        get
        {
            if (entries == null) Build();
            return entries;
        }
    }

    public static Entry ForRecipe(Recipe recipe)
    {
        if (recipe == null) return null;

        foreach (Entry entry in All)
        {
            if (entry.Recipe == recipe) return entry;
        }

        return null;
    }

    private static void Build()
    {
        entries = new List<Entry>();

        foreach (Recipe recipe in RecipeCatalog.GetAll())
        {
            if (recipe == null || recipe.requiredIngredients == null) continue;

            List<string> ingredients = new List<string>();
            foreach (string raw in recipe.requiredIngredients)
            {
                string canonical = IngredientCatalog.Canonical(raw);
                if (canonical.Length == 0) continue;
                ingredients.Add(canonical);
            }

            if (ingredients.Count == 0) continue;

            entries.Add(new Entry(recipe, ingredients));
        }
    }
}
