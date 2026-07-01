using System.Text.Json.Serialization;

namespace Lib.Dtos.Models
{
    public class ModelObject
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("object")]
        public string Object { get; set; }

        [JsonPropertyName("owned_by")]
        public string OwnedBy { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; }
    }
}