using System.Text.Json.Serialization;

namespace Lib.Dtos.Monitoring
{
    public class BalanceResponse
    {
        [JsonPropertyName("balance")]
        public List<BalanceItem>? Balance { get; set; }
    }

    public class BalanceItem
    {
        [JsonPropertyName("usage")]
        public string? Usage { get; set; }

        [JsonPropertyName("value")]
        public long Value { get; set; }
    }
}