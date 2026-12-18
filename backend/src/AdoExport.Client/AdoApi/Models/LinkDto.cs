using System.Text.Json.Serialization;

namespace AdoExport.Client.AdoApi.Models;

public class LinkDto
{
    [JsonPropertyName("href")]
    public string? Href { get; set; }
}