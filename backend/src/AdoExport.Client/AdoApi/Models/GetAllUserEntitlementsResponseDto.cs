using System.Text.Json.Serialization;

namespace AdoExport.Client.AdoApi.Models;

public class GetAllUserEntitlementsResponseDto
{
    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("value")]
    public UserEntitlementsDto[]? Value { get; set; }
}