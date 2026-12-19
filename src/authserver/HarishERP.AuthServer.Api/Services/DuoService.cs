using DuoUniversal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HarishERP.AuthServer.Services;

public interface IDuoService
{
    bool IsConfigured { get; }
    string GenerateAuthUri(string username, out string state);
    Task<IdToken> ExchangeCodeAsync(string duoCode, string username);
    string GenerateState();
}

public class DuoService : IDuoService
{
    private readonly IConfiguration _config;
    private readonly ILogger<DuoService> _logger;
    private readonly DuoUniversal.Client? _client;

    public DuoService(IConfiguration config, ILogger<DuoService> logger)
    {
        _config = config;
        _logger = logger;

        var clientId = _config["Duo:ClientId"];
        var clientSecret = _config["Duo:ClientSecret"];
        var apiHost = _config["Duo:ApiHost"];
        var redirectUri = _config["Duo:RedirectUri"];

        static bool IsSet(string? value) =>
            !string.IsNullOrWhiteSpace(value) && !value.StartsWith("REPLACE_", StringComparison.Ordinal);

        if (IsSet(clientId) && IsSet(clientSecret) && IsSet(apiHost) && IsSet(redirectUri))
        {
            try
            {
                var builder = new DuoUniversal.ClientBuilder(clientId!, clientSecret!, apiHost!, redirectUri!);
                _client = builder.Build();
                _logger.LogInformation("Duo Universal client initialized successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize Duo client");
                _client = null;
            }
        }
        else
        {
            _logger.LogWarning("Duo not configured. Set Duo:ClientId, Duo:ClientSecret, and Duo:ApiHost in appsettings.");
        }
    }

    public bool IsConfigured => _client != null;

    public string GenerateState() => DuoUniversal.Client.GenerateState();

    public string GenerateAuthUri(string username, out string state)
    {
        state = GenerateState();
        if (_client == null)
            throw new InvalidOperationException("Duo is not configured");
        return _client.GenerateAuthUri(username, state);
    }

    public async Task<DuoUniversal.IdToken> ExchangeCodeAsync(string duoCode, string username)
    {
        if (_client == null)
            throw new InvalidOperationException("Duo is not configured");
        return await _client.ExchangeAuthorizationCodeFor2faResult(duoCode, username);
    }
}