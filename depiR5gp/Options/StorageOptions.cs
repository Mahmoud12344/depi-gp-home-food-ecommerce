namespace depiR5gp.Options;

public class StorageOptions
{
    public const string SectionName = "Storage";

    public string? UploadsPath { get; set; }
    public string? DataProtectionKeysPath { get; set; }

    public string ResolveUploadsPath(IWebHostEnvironment env)
    {
        if (!string.IsNullOrWhiteSpace(UploadsPath))
        {
            return Path.GetFullPath(UploadsPath);
        }

        string? azureDataRoot = GetAzurePersistentDataRoot();
        if (azureDataRoot is not null)
        {
            return Path.GetFullPath(Path.Combine(azureDataRoot, "uploads"));
        }

        string webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        return Path.GetFullPath(Path.Combine(webRoot, "uploads"));
    }

    public string ResolveDataProtectionKeysPath(IWebHostEnvironment env)
    {
        if (!string.IsNullOrWhiteSpace(DataProtectionKeysPath))
        {
            return Path.GetFullPath(DataProtectionKeysPath);
        }

        string? azureDataRoot = GetAzurePersistentDataRoot();
        return azureDataRoot is not null
            ? Path.GetFullPath(Path.Combine(azureDataRoot, "dpkeys"))
            : Path.GetFullPath(Path.Combine(env.ContentRootPath, "App_Data", "dpkeys"));
    }

    public static string ResolveChatStoragePath(IConfiguration configuration, IWebHostEnvironment env)
    {
        string? configured = configuration["Chat:StoragePath"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(configured);
        }

        string? azureDataRoot = GetAzurePersistentDataRoot();
        return azureDataRoot is not null
            ? Path.GetFullPath(Path.Combine(azureDataRoot, "chat-uploads"))
            : Path.GetFullPath(Path.Combine(env.ContentRootPath, "App_Data", "chat-uploads"));
    }

    private static string? GetAzurePersistentDataRoot()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME")))
        {
            return null;
        }

        if (OperatingSystem.IsLinux() && Directory.Exists("/home"))
        {
            return "/home/data";
        }

        string? home = Environment.GetEnvironmentVariable("HOME");
        return string.IsNullOrWhiteSpace(home) ? null : Path.Combine(home, "data");
    }
}
