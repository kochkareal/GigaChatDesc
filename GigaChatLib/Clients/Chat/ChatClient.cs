using Lib.Dtos.Chat;
using Lib.Clients.Chat;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Lib.Clients.Chat
{
    public class ChatClient : IChatClient
    {
        private readonly HttpClient _httpClient;

        public ChatClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<ChatCompletionResponse> CreateCompletionAsync(ChatCompletionRequest request)
        {
            var json = JsonSerializer.Serialize(request);
            var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("chat/completions", httpContent);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<ChatCompletionResponse>(responseContent);
        }
    }
}