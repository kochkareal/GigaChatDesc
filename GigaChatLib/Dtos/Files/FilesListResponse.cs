using System.Text.Json.Serialization;

namespace Lib.Dtos.Files
{
    public class FilesListResponse
    {
        [JsonPropertyName("data")]
        public List<FileObject> Data { get; set; }
    }
}