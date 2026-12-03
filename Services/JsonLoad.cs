using System.Text.Json.Serialization;

public class Root
{
    [JsonPropertyName("elements")]
    public List<WayElement> Elements { get; set; } = new();
}

public class WayElement
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "";

    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("lat")]
    public double? Lat { get; set; }

    [JsonPropertyName("lon")]
    public double? Lon { get; set; }

    [JsonPropertyName("nodes")]
    public List<long>? Nodes { get; set; }

/*
    [JsonPropertyName("members")]
    public List<Member>? Members { get; set; }

    [JsonPropertyName("ref")]
    public long? Ref { get; set; }  // ref は node や relation の一部にも出てくるので nullable

    [JsonPropertyName("role")]
    public string? Role { get; set; }

    */

    [JsonPropertyName("tags")]
    public Dictionary<string, string>? Tags { get; set; }
}

/*
public class Member
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "";

    [JsonPropertyName("ref")]
    public long Ref { get; set; }

    [JsonPropertyName("role")]
    public string Role { get; set; } = "";
}
*/
