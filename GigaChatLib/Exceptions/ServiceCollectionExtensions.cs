using Lib.Auth;
using Lib.Clients;
using Lib.Clients.Chat;
using Lib.Clients.Files;
using Lib.Clients.Models;
using Lib.Clients.Monitoring;
using Lib.Enums;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Lib.Extensions
{
    public static class ServiceCollectionExtensions
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public static IServiceCollection AddGigaChat(
            this IServiceCollection services,
            string authorizationKey,
            ApiScope scope,
            string baseUrl = "https://gigachat.devices.sberbank.ru/api/v1/")
        {
            services.AddSingleton<IGigaChatAuthService>(sp =>
            {
                var factory = sp.GetRequiredService<IHttpClientFactory>();
                var httpClient = factory.CreateClient("GigaChatAuth");
                return new GigaChatAuthService(httpClient, authorizationKey, scope);
            });

            services.AddHttpClient("GigaChatAuth", client =>
            {
                client.BaseAddress = new Uri("https://ngw.devices.sberbank.ru:9443/");
            });

            services.AddHttpClient<IGigaChatClient, GigaChatClient>(client =>
            {
                client.BaseAddress = new Uri(baseUrl);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            .AddHttpMessageHandler<BearerTokenHandler>();

            services.AddTransient<BearerTokenHandler>();
            services.AddTransient<IChatClient, ChatClient>();
            services.AddTransient<IFilesClient, FilesClient>();
            services.AddTransient<IModelsClient, ModelsClient>();
            services.AddTransient<IMonitoringClient, MonitoringClient>();

            return services;
        }
    }

    public class BearerTokenHandler : DelegatingHandler
    {
        private readonly IGigaChatAuthService _authService;
        private readonly object _lock = new();
        private string _currentToken = string.Empty;
        private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

        public BearerTokenHandler(IGigaChatAuthService authService)
        {
            _authService = authService;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (DateTimeOffset.UtcNow >= _expiresAt)
            {
                await RefreshTokenAsync(cancellationToken);
            }

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _currentToken);
            return await base.SendAsync(request, cancellationToken);
        }

        private async Task RefreshTokenAsync(CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                if (DateTimeOffset.UtcNow < _expiresAt) return;
            }

            var tokenResponse = await _authService.GetTokenAsync();

            lock (_lock)
            {
                if (DateTimeOffset.UtcNow < _expiresAt) return;
                _currentToken = tokenResponse.AccessToken ?? throw new InvalidOperationException("Access token is null.");
                _expiresAt = DateTimeOffset.FromUnixTimeMilliseconds(tokenResponse.ExpiresAt).AddMinutes(-1);
            }
        }
    }
}