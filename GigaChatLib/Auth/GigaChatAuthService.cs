using Lib.Dtos.Auth;
using Lib.Enums;
using Lib.Exceptions;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Lib.Auth
{
    public class GigaChatAuthService : IGigaChatAuthService
    {
        private readonly HttpClient _httpClient;
        private readonly string _authorizationKey;
        private readonly ApiScope _scope;
        private const string AuthUrl = "https://ngw.devices.sberbank.ru:9443/api/v2/oauth";

        public GigaChatAuthService(HttpClient httpClient, string authorizationKey, ApiScope scope)
        {
            _httpClient = httpClient;
            _authorizationKey = authorizationKey;
            _scope = scope;
        }

        public async Task<TokenResponse> GetTokenAsync()
        {
            var request = new HttpRequestMessage(HttpMethod.Post, AuthUrl);

            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", _authorizationKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Add("RqUID", Guid.NewGuid().ToString());

            var requestDto = new TokenRequest { Scope = _scope };
            request.Content = requestDto.ToFormContent();

            var response = await _httpClient.SendAsync(request);
            var content = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                string? errorCode = null;
                string errorMessage = content;

                try
                {
                    var errorResponse = JsonSerializer.Deserialize<JsonElement>(content);
                    if (errorResponse.TryGetProperty("code", out var codeElement) &&
                        codeElement.ValueKind == JsonValueKind.Number)
                    {
                        errorCode = codeElement.GetInt32().ToString();
                    }
                    if (errorResponse.TryGetProperty("message", out var messageElement) &&
                        messageElement.ValueKind == JsonValueKind.String)
                    {
                        errorMessage = messageElement.GetString() ?? content;
                    }
                }
                catch
                {
                    // Если не удалось распарсить JSON, используем исходный контент
                }

                throw new GigaChatApiException(
                    (int)response.StatusCode,
                    $"Auth failed: {errorMessage}",
                    errorCode
                );
            }

            return JsonSerializer.Deserialize<TokenResponse>(content)
                   ?? throw new GigaChatApiException(500, "Failed to deserialize token response");
        }
    }
}