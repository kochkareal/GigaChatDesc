using System.Text.Json.Serialization;

namespace Lib.Dtos.Files
{
    public class FileObject
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("bytes")]
        public long Bytes { get; set; }

        [JsonPropertyName("created_at")]
        public long CreatedAt { get; set; }

        [JsonPropertyName("filename")]
        public string Filename { get; set; }

        [JsonPropertyName("object")]
        public string Object { get; set; }

        [JsonPropertyName("purpose")]
        public string Purpose { get; set; }

        [JsonPropertyName("access_policy")]
        public string AccessPolicy { get; set; }
    }
}