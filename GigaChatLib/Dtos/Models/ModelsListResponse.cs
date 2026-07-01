using System.Text.Json.Serialization;

namespace Lib.Dtos.Models
{
    public class ModelsListResponse
    {
        [JsonPropertyName("data")]
        public List<ModelObject> Data { get; set; }

        [JsonPropertyName("object")]
        public string Object { get; set; }
    }
}