using System.Text.Json.Serialization;

namespace Lib.Dtos.Chat.Messages
{
    public class UserMessage : MessageBase
    {
        [JsonPropertyName("attachments")]
        public List<string>? Attachments { get; set; }
    }
}