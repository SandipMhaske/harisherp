using System.Text.Json;
using HarishERP.Application.DTOs;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;

namespace HarishERP.Api.Services;

public interface IEffectiveConfigurationService
{
    Task<EffectiveConfigurationPreviewDto?> GetPreviewAsync(CancellationToken ct);
}

public sealed class EffectiveConfigurationService(
    IConfiguration configuration,
    ITenantContext tenants) : IEffectiveConfigurationService
{
    public static EffectiveConfigurationPreviewDto Compare(
        string? tenantKey,
        string templateKey,
        string templateVersion,
        string tenantConfigurationVersion,
        string packageKey,
        string templateModulesJson,
        string templateSettingsJson,
        string tenantModulesJson,
        string tenantSettingsJson)
    {
        var modules = new ConfigurationSectionPreviewDto(
            Parse(templateModulesJson, JsonValueKind.Array),
            Parse(tenantModulesJson, JsonValueKind.Array),
            false);
        var settings = new ConfigurationSectionPreviewDto(
            Parse(templateSettingsJson, JsonValueKind.Object),
            Parse(tenantSettingsJson, JsonValueKind.Object),
            false);
        modules = modules with { Matches = JsonElement.DeepEquals(modules.Template, modules.Tenant) };
        settings = settings with { Matches = JsonElement.DeepEquals(settings.Template, settings.Tenant) };

        var differences = new List<string>(2);
        if (!modules.Matches) differences.Add("modules");
        if (!settings.Matches) differences.Add("settings");
        return new EffectiveConfigurationPreviewDto(
            tenantKey, templateKey, templateVersion, tenantConfigurationVersion, packageKey,
            modules, settings, differences);
    }

    private static JsonElement Parse(string? json, JsonValueKind expected)
    {
        var empty = expected == JsonValueKind.Array ? "[]" : "{}";
        try
        {
            var value = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? empty : json).RootElement.Clone();
            return value.ValueKind == expected ? value : JsonDocument.Parse(empty).RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonDocument.Parse(empty).RootElement.Clone();
        }
    }

    public async Task<EffectiveConfigurationPreviewDto?> GetPreviewAsync(CancellationToken ct)
    {
        var tenantKey = tenants.TenantKey;
        var connectionString = configuration.GetConnectionString("Platform");
        if (string.IsNullOrWhiteSpace(tenantKey) || string.IsNullOrWhiteSpace(connectionString)) return null;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP 1 i.[Key], i.[Version], i.[ModuleKeysJson], i.[DefaultSettingsJson],
                   c.[PackageKey], c.[EnabledModulesJson], c.[SettingsJson], c.[Version]
            FROM [dbo].[Tenants] t
            JOIN [dbo].[TenantConfigurations] c ON c.[TenantId] = t.[Id]
            JOIN [dbo].[IndustryTemplates] i ON i.[Key] = c.[IndustryTemplateKey] AND i.[IsActive] = 1
            WHERE t.[Key] = @key
            """;
        command.Parameters.AddWithValue("@key", tenantKey);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;

        return Compare(
            tenantKey,
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(7),
            reader.GetString(4),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(5),
            reader.GetString(6));
    }
}
