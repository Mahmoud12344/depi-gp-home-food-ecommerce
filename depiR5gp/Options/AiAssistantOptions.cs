namespace depiR5gp.Options;

public class AiAssistantOptions
{
    public const string SectionName = "AiAssistant";

    public string ApiKey { get; set; } = string.Empty;
    public string PrimaryModel { get; set; } = "gemini-2.5-flash";
    public string FallbackModel { get; set; } = "gemini-2.0-flash";
    public int DailyRequestLimit { get; set; } = 30;
}
