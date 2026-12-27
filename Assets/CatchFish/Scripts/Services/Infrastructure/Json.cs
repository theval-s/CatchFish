using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

/// <summary>Shared JSON format for bundled content, local saves and legacy HTTP messages.</summary>
public static class Json
{
    private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
    {
        // Replace starter equipment collections instead of appending to them on every load.
        ObjectCreationHandling = ObjectCreationHandling.Replace,
        // Dictionary keys are ids; keep them as they are.
        ContractResolver = new DefaultContractResolver
        {
            NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false },
        },
        Formatting = Formatting.Indented,
    };

    public static string Serialize(object value) => JsonConvert.SerializeObject(value, Settings);

    public static T Deserialize<T>(string json) => JsonConvert.DeserializeObject<T>(json, Settings);
}
