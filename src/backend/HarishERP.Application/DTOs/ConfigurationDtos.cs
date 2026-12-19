using System.Text.Json;

namespace HarishERP.Application.DTOs;

public sealed record ConfigurationSectionPreviewDto(JsonElement Template, JsonElement Tenant, bool Matches);

public sealed record EffectiveConfigurationPreviewDto(
    string? TenantKey,
    string TemplateKey,
    string TemplateVersion,
    string TenantConfigurationVersion,
    string PackageKey,
    ConfigurationSectionPreviewDto Modules,
    ConfigurationSectionPreviewDto Settings,
    IReadOnlyList<string> Differences);
