using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Lib.Dtos.Chat
{
    public class ChatCompletionResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice> Choices { get; set; }

        [JsonPropertyName("created")]
        public long Created { get; set; }

        [JsonPropertyName("model")]
        public string Model { get; set; }

        [JsonPropertyName("object")]
        public string Object { get; set; }

        [JsonPropertyName("usage")]
        public Usage Usage { get; set; }
    }

    public class Choice
    {
        // КЛЮЧЕВОЕ ИЗМЕНЕНИЕ: Используем конкретный класс вместо абстрактного MessageBase
        [JsonPropertyName("message")]
        public ResponseMessage Message { get; set; }

        [JsonPropertyName("index")]
        public int Index { get; set; }

        [JsonPropertyName("finish_reason")]
        public string FinishReason { get; set; }
    }

    // Конкретный класс для безопасной десериализации ответа от API
    public class ResponseMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; }

        [JsonPropertyName("content")]
        public string Content { get; set; }

        [JsonPropertyName("functions_state_id")]
        public string FunctionsStateId { get; set; }

        [JsonPropertyName("function_call")]
        public FunctionCallResponse FunctionCall { get; set; }
    }

    public class FunctionCallResponse
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("arguments")]
        public object Arguments { get; set; }
    }

    public class Usage
    {
        [JsonPropertyName("prompt_tokens")]
        public int PromptTokens { get; set; }

        [JsonPropertyName("completion_tokens")]
        public int CompletionTokens { get; set; }

        [JsonPropertyName("total_tokens")]
        public int TotalTokens { get; set; }

        [JsonPropertyName("precached_prompt_tokens")]
        public int PrecachedPromptTokens { get; set; }
    }
}