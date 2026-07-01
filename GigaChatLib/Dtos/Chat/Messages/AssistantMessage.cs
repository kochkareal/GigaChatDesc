using System.Text.Json.Serialization;

namespace Lib.Dtos.Chat.Messages
{
    public class AssistantMessage : MessageBase
    {
        [JsonPropertyName("functions_state_id")]
        public string? FunctionsStateId { get; set; }
    }
}