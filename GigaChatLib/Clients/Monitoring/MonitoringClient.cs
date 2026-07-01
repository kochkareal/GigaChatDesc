using Lib.Clients.Monitoring;
using Lib.Dtos.Monitoring;
using System.Text.Json;

namespace Lib.Clients.Monitoring
{
    public class MonitoringClient : IMonitoringClient
    {
        private readonly HttpClient _httpClient;

        public MonitoringClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<BalanceResponse> GetBalanceAsync()
        {
            var response = await _httpClient.GetAsync("balance");
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<BalanceResponse>(content)
                   ?? new BalanceResponse();
        }
    }
}