namespace depiR5gp.Options;

public class AiAssistantOptions
{
    public const string SectionName = "AiAssistant";

    public string ApiKey { get; set; } = string.Empty;
    public string PrimaryModel { get; set; } = "gemini-3.5-flash-lite";
    public string FallbackModel { get; set; } = "gemini-3.8-flash";
    public int DailyRequestLimit { get; set; } = 30;
}
