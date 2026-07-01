using Lib.Dtos.Chat;

namespace Lib.Clients.Chat
{
    public interface IChatClient
    {
        Task<ChatCompletionResponse> CreateCompletionAsync(ChatCompletionRequest request);
    }
}