using depiR5gp.Data.Seeding;
using depiR5gp.Models.Chefs;
using depiR5gp.Models.Menu;
using depiR5gp.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Data.Seeding.Seeders;

public sealed class DemoDishesSeeder : ISeeder
{
    public SeedTier Tier => SeedTier.Demo;
    public int Order => 20;

    private sealed record DishSeed(
        string Name,
        string Description,
        decimal Price,
        decimal? OriginalPrice,
        string ImageUrl,
        bool IsAvailable,
        string ChefEmailPrefix,
        string KitchenName,
        string CategoryName,
        string CuisineName);

    private static readonly DishSeed[] Dishes =
    [
        // Chef 1: Amina's Heritage Kitchen (Maadi, Cairo)
        new("Baladi Duck with Molokhia & Vermicelli Rice",
            "Half roasted baladi duck served with garlicky green molokhia ta'sheya and buttered vermicelli rice.",
            380m, 420m, "/images/dishes/baladi-duck-molokhia.jpg", true,
            "chef.amina.heritage", "Amina's Heritage Kitchen", "Main Courses", "Egyptian"),
        new("Slow-Braised Oxtail Clay Tagine",
            "Tender beef oxtail slow-cooked for 5 hours in a clay pot with caramelized shallots, tomatoes, and warm Egyptian spices.",
            340m, null, "/images/dishes/oxtail-clay-tagine.jpg", true,
            "chef.amina.heritage", "Amina's Heritage Kitchen", "Clay Tagines", "Egyptian"),
        new("Stuffed Vine Leaves & Zucchini Mahshi",
            "Hand-rolled waraq enab and kousa stuffed with herbed rice, fresh dill, mint, and pomegranate molasses.",
            195m, 220m, "/images/dishes/stuffed-vine-leaves-mahshi.jpg", true,
            "chef.amina.heritage", "Amina's Heritage Kitchen", "Main Courses", "Egyptian"),
        new("Roasted Lamb Fattah with Garlic Vinegar",
            "Crispy baladi bread layered with rice, braised lamb shank, rich tomato salsa, and aromatic khal w toum.",
            360m, null, "/images/dishes/lamb-fattah.jpg", true,
            "chef.amina.heritage", "Amina's Heritage Kitchen", "Main Courses", "Egyptian"),
        new("Creamy Baked Rice (Roz Meammar)",
            "Traditional clay-baked Egyptian rice enriched with fresh buffalo milk, qishta cream, and clarified butter.",
            165m, null, "/images/dishes/roz-meammar.jpg", true,
            "chef.amina.heritage", "Amina's Heritage Kitchen", "Clay Tagines", "Egyptian"),

        // Chef 2: Tarek's Alexandria Seafood (Dokki, Giza)
        new("Alexandrian Sayadeya Sea Bass",
            "Pan-seared sea bass fillet over deeply caramelized onion brown rice with toasted pine nuts and tahini.",
            320m, 350m, "/images/dishes/alexandrian-sayadeya-seabass.jpg", true,
            "chef.tarek", "Tarek's Alexandria Seafood", "Seafood", "Alexandrian"),
        new("Jumbo Shrimp & Calamari Clay Tagine",
            "Fresh jumbo shrimp and tender calamari baked in a spiced tomato, bell pepper, and celery clay pot.",
            345m, null, "/images/dishes/shrimp-calamari-tagine.jpg", true,
            "chef.tarek", "Tarek's Alexandria Seafood", "Clay Tagines", "Alexandrian"),
        new("Garlic Butter Baked Denis (Bream)",
            "Whole oven-roasted sea bream stuffed with lemon slices, fresh coriander, cumin, and roasted garlic.",
            290m, null, "/images/dishes/garlic-butter-denis.jpg", true,
            "chef.tarek", "Tarek's Alexandria Seafood", "Seafood", "Mediterranean"),
        new("Crispy Alexandrian Calamari & Shrimp Box",
            "Lightly battered golden shrimp and calamari rings served with homemade dill tartar and lemon wedges.",
            275m, 310m, "/images/dishes/crispy-calamari-shrimp-box.jpg", true,
            "chef.tarek", "Tarek's Alexandria Seafood", "Seafood", "Alexandrian"),
        new("Creamy Seafood Soup with Dill",
            "Velvety coastal bisque loaded with shrimp, calamari, and white fish fillets finished with fresh dill.",
            155m, null, "/images/dishes/creamy-seafood-soup.jpg", true,
            "chef.tarek", "Tarek's Alexandria Seafood", "Seafood", "Alexandrian"),

        // Chef 3: Layla's Artisanal Patisserie (Zamalek, Cairo)
        new("Pistachio & Ashta Kunafa Tray",
            "Crisp golden shredded kunafa layered with rich fresh ashta cream, roasted pistachios, and orange-blossom syrup.",
            240m, 270m, "/images/dishes/pistachio-ashta-kunafa.jpg", true,
            "chef.layla", "Layla's Artisanal Patisserie", "Desserts", "Oriental Patisserie"),
        new("Warm Om Ali with Roasted Nuts",
            "Flaky puff pastry baked in sweetened milk, clotted cream, raisins, coconut, and toasted hazelnuts.",
            135m, null, "/images/dishes/warm-om-ali.jpg", true,
            "chef.layla", "Layla's Artisanal Patisserie", "Desserts", "Egyptian"),
        new("Honey & Semolina Basbousa with Clotted Cream",
            "Melt-in-your-mouth golden semolina cake soaked in light blossom syrup and topped with fresh baladi qishta.",
            150m, null, "/images/dishes/semolina-basbousa-qishta.jpg", true,
            "chef.layla", "Layla's Artisanal Patisserie", "Desserts", "Oriental Patisserie"),
        new("Flaky Layered Feteer Meshaltet",
            "Hand-stretched multi-layered peasant pie brushed with pure baladi ghee, served with black honey and mish.",
            190m, 215m, "/images/dishes/feteer-meshaltet.jpg", true,
            "chef.layla", "Layla's Artisanal Patisserie", "Artisan Bakery", "Egyptian"),
        new("Date & Cardamom Brioche Babka",
            "Soft braided butter brioche swirled with Siwa date paste, freshly ground cardamom, and toasted sesame.",
            175m, null, "/images/dishes/date-cardamom-babka.jpg", true,
            "chef.layla", "Layla's Artisanal Patisserie", "Artisan Bakery", "International"),

        // Chef 4: Mona's Green Table (New Cairo - 5th Settlement)
        new("Grilled Herb Chicken & Quinoa Power Bowl",
            "Lemon-oregano chicken breast over fluffy tri-color quinoa, roasted sweet potato, avocado, and tahini drizzle.",
            210m, null, "/images/dishes/herb-chicken-quinoa-bowl.jpg", true,
            "chef.mona", "Mona's Green Table", "Healthy & Vegan", "Mediterranean"),
        new("Roasted Eggplant & Chickpea Moussaka (Vegan)",
            "Oven-baked eggplant, chickpeas, and sweet peppers simmered in spiced tomato-garlic sauce — 100% plant-based.",
            145m, 165m, "/images/dishes/vegan-eggplant-moussaka.jpg", true,
            "chef.mona", "Mona's Green Table", "Healthy & Vegan", "Egyptian"),
        new("Mediterranean Lentil & Pomegranate Salad",
            "Black lentils tossed with baby spinach, ruby pomegranate seeds, walnuts, mint, and olive oil-sumac dressing.",
            125m, null, "/images/dishes/lentil-pomegranate-salad.jpg", true,
            "chef.mona", "Mona's Green Table", "Healthy & Vegan", "Mediterranean"),
        new("Baked Salmon with Herbed Freekeh",
            "Honey-mustard glazed Atlantic salmon served over smoky roasted green freekeh and steamed broccoli.",
            350m, 385m, "/images/dishes/baked-salmon-freekeh.jpg", true,
            "chef.mona", "Mona's Green Table", "Seafood", "Mediterranean"),
        new("Sugar-Free Dark Chocolate & Date Energy Bites",
            "Box of 8 fudgy vegan bites made with Medjool dates, raw cacao, roasted almonds, and sea salt.",
            110m, null, "/images/dishes/dark-chocolate-date-bites.jpg", true,
            "chef.mona", "Mona's Green Table", "Desserts", "International"),

        // Chef 5: Hassan's Charcoal & Oven (Heliopolis, Cairo)
        new("Charcoal-Grilled Beef Kofta & Shish Tawook",
            "Juicy spiced beef kofta skewers and yogurt-marinated chicken tawook served with grilled tomatoes and garlic dip.",
            295m, 330m, "/images/dishes/beef-kofta-shish-tawook.jpg", true,
            "chef.hassan", "Hassan's Charcoal & Oven", "Main Courses", "Egyptian"),
        new("Hawawshi Baladi with Melted Mozzarella",
            "Crispy oven-baked baladi bread stuffed with seasoned minced beef, sweet peppers, and stretchy mozzarella.",
            160m, null, "/images/dishes/hawawshi-mozzarella.jpg", true,
            "chef.hassan", "Hassan's Charcoal & Oven", "Artisan Bakery", "Egyptian"),
        new("Chicken Musakhan Rolls with Sumac",
            "Crisp saj bread rolls filled with shredded roasted chicken, caramelized onions, tangy sumac, and pine nuts.",
            215m, null, "/images/dishes/chicken-musakhan-rolls.jpg", true,
            "chef.hassan", "Hassan's Charcoal & Oven", "Main Courses", "Mediterranean"),
        new("Beef & Bechamel Baked Macarona",
            "Classic Egyptian baked penne layered with spiced minced beef ragu and golden nutmeg-infused bechamel.",
            185m, 210m, "/images/dishes/macarona-bechamel.jpg", true,
            "chef.hassan", "Hassan's Charcoal & Oven", "Main Courses", "Egyptian"),
        new("Cheese & Za'atar Manakish Trio",
            "Three freshly baked flatbreads topped with akkawi cheese, wild thyme za'atar, and spicy muhammara.",
            130m, null, "/images/dishes/zaatar-cheese-manakish.jpg", true,
            "chef.hassan", "Hassan's Charcoal & Oven", "Artisan Bakery", "Mediterranean"),

        // Additional dishes with local three-image galleries
        new("Spicy Penne Arrabbiata",
            "Penne pasta tossed in a bold tomato, garlic, chili, and basil sauce.",
            175m, null, "/images/dishes/spicy-penne-arrabbiata.jpg", true,
            "chef.mona", "Mona's Green Table", "Main Courses", "Italian"),
        new("Classic Italian Tiramisu",
            "Layers of espresso-soaked ladyfingers, mascarpone cream, and cocoa.",
            145m, null, "/images/dishes/classic-italian-tiramisu.jpg", true,
            "chef.layla", "Layla's Artisanal Patisserie", "Desserts", "Italian"),
        new("Teriyaki Chicken Rice Bowl",
            "Glazed teriyaki chicken served over steamed rice with crisp seasonal vegetables.",
            220m, null, "/images/dishes/teriyaki-chicken-rice-bowl.jpg", true,
            "chef.mona", "Mona's Green Table", "Main Courses", "Japanese"),
        new("Tokyo-Style Ramen Bowl",
            "Comforting ramen noodles in a savory broth with egg, greens, and aromatic toppings.",
            195m, null, "/images/dishes/tokyo-style-ramen-bowl.jpg", true,
            "chef.tarek", "Tarek's Alexandria Seafood", "Main Courses", "Japanese"),
        new("Chef's Sushi Selection",
            "A balanced selection of fresh nigiri, maki, and colorful sushi rolls.",
            310m, 340m, "/images/dishes/chef-sushi-selection.jpg", true,
            "chef.tarek", "Tarek's Alexandria Seafood", "Seafood", "Japanese"),
        new("Thai Green Curry",
            "Fragrant green curry with coconut milk, herbs, vegetables, and tender protein.",
            205m, null, "/images/dishes/thai-green-curry.jpg", true,
            "chef.amina.heritage", "Amina's Heritage Kitchen", "Main Courses", "Thai"),
        new("Handmade Dumpling Trio",
            "Three styles of handmade dumplings with dipping sauce and fresh herbs.",
            165m, null, "/images/dishes/handmade-dumpling-trio.jpg", true,
            "chef.layla", "Layla's Artisanal Patisserie", "Main Courses", "Asian"),
        new("Classic Beef Burger",
            "Juicy grilled beef burger with lettuce, tomato, cheese, and house sauce.",
            225m, null, "/images/dishes/classic-beef-burger.jpg", true,
            "chef.hassan", "Hassan's Charcoal & Oven", "Main Courses", "American"),
        new("Crispy Chicken Burger",
            "Crispy chicken fillet burger with lettuce, pickles, and creamy sauce.",
            195m, null, "/images/dishes/crispy-chicken-burger.jpg", true,
            "chef.hassan", "Hassan's Charcoal & Oven", "Main Courses", "American"),
        new("Seasoned French Fries",
            "Golden fries seasoned with a savory house spice blend.",
            75m, null, "/images/dishes/seasoned-french-fries.jpg", true,
            "chef.amina.heritage", "Amina's Heritage Kitchen", "Sides", "International")
    ];

    public async Task SeedAsync(SeedContext context)
    {
        var curatedNames = Dishes.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Remove or archive any old/test dishes outside the curated showcase list.
        var legacyDishes = await context.DbContext.Dishes
            .Where(d => !curatedNames.Contains(d.Name))
            .ToListAsync(context.CancellationToken);

        if (legacyDishes.Count > 0)
        {
            var legacyIds = legacyDishes.Select(d => d.Id).ToList();
            var referencedInOrders = (await context.DbContext.OrderItems
                .AsNoTracking()
                .Where(oi => legacyIds.Contains(oi.DishId))
                .Select(oi => oi.DishId)
                .Distinct()
                .ToListAsync(context.CancellationToken))
                .ToHashSet();

            var staleCartItems = await context.DbContext.CartItems
                .Where(ci => legacyIds.Contains(ci.DishId))
                .ToListAsync(context.CancellationToken);
            if (staleCartItems.Count > 0)
            {
                context.DbContext.CartItems.RemoveRange(staleCartItems);
            }

            var staleFavorites = await context.DbContext.Favorites
                .Where(f => f.DishId.HasValue && legacyIds.Contains(f.DishId.Value))
                .ToListAsync(context.CancellationToken);
            if (staleFavorites.Count > 0)
            {
                context.DbContext.Favorites.RemoveRange(staleFavorites);
            }

            foreach (var oldDish in legacyDishes)
            {
                if (referencedInOrders.Contains(oldDish.Id))
                {
                    // Preserve FK integrity for historical orders, but hide completely from storefront & AI
                    oldDish.IsArchived = true;
                    oldDish.IsAvailable = false;
                }
                else
                {
                    context.DbContext.Dishes.Remove(oldDish);
                }
            }

            await context.DbContext.SaveChangesAsync(context.CancellationToken);
            context.Logger.LogInformation("Cleaned up {Count} non-curated dishes so only the {ShowcaseDishCount} showcase dishes are active.", legacyDishes.Count, Dishes.Length);
        }

        foreach (DishSeed seed in Dishes)
        {
            var existing = await context.DbContext.Dishes
                .FirstOrDefaultAsync(dish => dish.Name == seed.Name, context.CancellationToken);

            if (existing is not null)
            {
                if (string.IsNullOrWhiteSpace(existing.ImageUrl) || existing.ImageUrl.StartsWith("/icons/", StringComparison.OrdinalIgnoreCase))
                {
                    existing.ImageUrl = seed.ImageUrl;
                }
                existing.OriginalPrice ??= seed.OriginalPrice;
                continue;
            }

            AppUser? chefUser = await context.UserManager.FindByEmailAsync($"{seed.ChefEmailPrefix}@{context.Options.DemoEmailDomain.TrimStart('@')}");
            if (chefUser is null)
            {
                context.Logger.LogWarning("Skipping dish seed {DishName}: chef user {EmailPrefix} was not found.", seed.Name, seed.ChefEmailPrefix);
                continue;
            }

            ChefProfile chef = await GetOrCreateChefAsync(context, seed, chefUser.Id);
            Category category = await GetOrCreateCategoryAsync(context, seed.CategoryName);
            Cuisine cuisine = await GetOrCreateCuisineAsync(context, seed.CuisineName);

            context.DbContext.Dishes.Add(new Dish
            {
                ChefProfileId = chef.Id,
                CategoryId = category.Id,
                CuisineId = cuisine.Id,
                Name = seed.Name,
                Description = seed.Description,
                Price = seed.Price,
                OriginalPrice = seed.OriginalPrice,
                ImageUrl = seed.ImageUrl,
                IsAvailable = seed.IsAvailable,
                IsArchived = false
            });
        }

        await context.DbContext.SaveChangesAsync(context.CancellationToken);
        context.Logger.LogInformation("Ensured {DishCount} development dishes exist.", Dishes.Length);
    }

    private static async Task<ChefProfile> GetOrCreateChefAsync(SeedContext context, DishSeed seed, int userId)
    {
        ChefProfile? chef = await context.DbContext.ChefProfiles.SingleOrDefaultAsync(profile => profile.UserId == userId, context.CancellationToken);
        if (chef is not null)
        {
            return chef;
        }

        chef = new ChefProfile
        {
            UserId = userId,
            KitchenName = seed.KitchenName,
            Bio = $"Local development kitchen for {seed.KitchenName}.",
            Address = "Cairo, Egypt",
            Status = "Approved",
            HasAcceptedTerms = true
        };
        context.DbContext.ChefProfiles.Add(chef);
        await context.DbContext.SaveChangesAsync(context.CancellationToken);
        return chef;
    }

    private static async Task<Category> GetOrCreateCategoryAsync(SeedContext context, string name)
    {
        Category? category = await context.DbContext.Categories.SingleOrDefaultAsync(c => c.Name == name, context.CancellationToken);
        if (category is not null) return category;

        category = new Category { Name = name };
        context.DbContext.Categories.Add(category);
        await context.DbContext.SaveChangesAsync(context.CancellationToken);
        return category;
    }

    private static async Task<Cuisine> GetOrCreateCuisineAsync(SeedContext context, string name)
    {
        Cuisine? cuisine = await context.DbContext.Cuisines.SingleOrDefaultAsync(c => c.Name == name, context.CancellationToken);
        if (cuisine is not null) return cuisine;

        cuisine = new Cuisine { Name = name };
        context.DbContext.Cuisines.Add(cuisine);
        await context.DbContext.SaveChangesAsync(context.CancellationToken);
        return cuisine;
    }
}
