using Microsoft.AspNetCore.Http;

namespace SupportPilot.WebAPI.Security;

public sealed class CookieSettings
{
    public const string SectionName = "Security";

    public CookieSecurePolicy CookieSecurePolicy { get; set; }
        = CookieSecurePolicy.Always;
}
