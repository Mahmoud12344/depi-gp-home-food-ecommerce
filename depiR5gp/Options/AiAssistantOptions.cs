namespace depiR5gp.Options;

public class AiAssistantOptions
{
    public const string SectionName = "AiAssistant";

    public string ApiKey { get; set; } = string.Empty;
    public string PrimaryModel { get; set; } = "gemini-3.5-flash-lite";
    public string FallbackModel { get; set; } = "gemini-3.8-flash";
    public int DailyRequestLimit { get; set; } = 30;

    public List<AiModelConfig> AvailableModels { get; set; } =
    [
        new("gemini-3.5-flash-lite", "Gemini 3.5 Flash-Lite", "Fastest · Best for quick dish lookup"),
        new("gemini-3.6-flash", "Gemini 3.6 Flash", "Balanced speed & culinary reasoning"),
        new("gemini-3.8-flash", "Gemini 3.8 Flash", "Richest meal planning & nuance")
    ];
}

public class AiModelConfig
{
    public AiModelConfig() { }

    public AiModelConfig(string id, string label, string description)
    {
        Id = id;
        Label = label;
        Description = description;
    }

    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
