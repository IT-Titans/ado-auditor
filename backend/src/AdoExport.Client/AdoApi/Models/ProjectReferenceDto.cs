using System.Text.Json.Serialization;

namespace AdoExport.Client.AdoApi.Models;

public class ProjectReferenceDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}