using System.ComponentModel.DataAnnotations;

namespace depiR5gp.Options;

public class StripeOptions
{
    public const string SectionName = "Stripe";

    [Required(ErrorMessage = "Stripe:SecretKey is required. Set it via dotnet user-secrets locally or Stripe__SecretKey in Azure App Service.")]
    public string SecretKey { get; set; } = string.Empty;

    [Required(ErrorMessage = "Stripe:WebhookSecret is required. Set it via dotnet user-secrets locally or Stripe__WebhookSecret in Azure App Service.")]
    public string WebhookSecret { get; set; } = string.Empty;
}

public class AppUrlOptions
{
    public const string SectionName = "App";

    [Required(ErrorMessage = "App:BaseUrl is required. Set it via dotnet user-secrets locally or App__BaseUrl in Azure App Service.")]
    public string BaseUrl { get; set; } = string.Empty;

    public string GetNormalizedBaseUrl() => BaseUrl.Trim().TrimEnd('/');
}
