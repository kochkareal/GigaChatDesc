using System.Text.Json.Serialization;

namespace Lib.Dtos.Chat.Messages
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "role")]
    [JsonDerivedType(typeof(SystemMessage), typeDiscriminator: "system")]
    [JsonDerivedType(typeof(UserMessage), typeDiscriminator: "user")]
    [JsonDerivedType(typeof(AssistantMessage), typeDiscriminator: "assistant")]
    [JsonDerivedType(typeof(FunctionMessage), typeDiscriminator: "function")]
    public abstract class MessageBase
    {
        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }
}