using Lib.Dtos.Models;
using System.Text.Json;

namespace Lib.Clients.Models
{
    public class ModelsClient : IModelsClient
    {
        private readonly HttpClient _httpClient;

        public ModelsClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<ModelsListResponse> GetModelsAsync()
        {
            var response = await _httpClient.GetAsync("models");
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<ModelsListResponse>(content);
        }
    }
}