namespace depiR5gp.ViewModels;

public class AiAssistantPageVM
{
    public int? ConversationId { get; set; }
    public bool IsAuthenticated { get; set; }
    public string? CustomerArea { get; set; }
    public string? DietaryPreferences { get; set; }
    public string? Allergies { get; set; }
    public int RemainingQuota { get; set; }
    public int DailyLimit { get; set; }
    public List<AiChatTurnVM> Messages { get; set; } = [];
    public List<AiRecommendedDishVM> FeaturedDishes { get; set; } = [];
    public List<AiModelOptionVM> AvailableModels { get; set; } = [];
    public List<AiConversationSummaryVM> RecentConversations { get; set; } = [];
}

public class AiConversationSummaryVM
{
    public int Id { get; set; }
    public string Title { get; set; } = "New conversation";
    public DateTime CreatedAt { get; set; }
    public int MessageCount { get; set; }
}

public class AiModelOptionVM
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class AiChatTurnVM
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class AiRecommendedDishVM
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal? OriginalPrice { get; set; }
    public string? ImageUrl { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string CuisineName { get; set; } = string.Empty;
    public double Rating { get; set; }
}

public class AiAskRequestVM
{
    public string Prompt { get; set; } = string.Empty;
    public int? ConversationId { get; set; }
    public bool ThinkEnabled { get; set; } = true;
    public string? Model { get; set; }
    public bool ForceNewConversation { get; set; } = false;
}

public class AiAskResponseVM
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public int? ConversationId { get; set; }
    public string Reply { get; set; } = string.Empty;
    public List<string> ThinkingSteps { get; set; } = [];
    public List<AiRecommendedDishVM> RecommendedDishes { get; set; } = [];
    public int RemainingQuota { get; set; }
    public bool UsedFallback { get; set; }
    public string? ModelUsed { get; set; }
    public List<AiConversationSummaryVM> RecentConversations { get; set; } = [];
}

public sealed record AiStreamEvent(string Type, string? Text = null, AiAskResponseVM? DonePayload = null);
