using System.Globalization;
using ProfessionalHub.CanonicalWorkspace;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace ProfessionalHub.CanonicalInfrastructure.Yaml;

public sealed class YamlDotNetCanonicalSerializer : ICanonicalYamlSerializer
{
    private static readonly ISerializer Serializer = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .WithTypeConverter(new CanonicalDateYamlConverter())
        .Build();
    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .WithTypeConverter(new CanonicalDateYamlConverter())
        .IgnoreUnmatchedProperties()
        .Build();

    public string Serialize<T>(T value) => value is CareerDocument document
        ? Serializer.Serialize(new CareerDocumentYaml
        {
            Key = document.Key, Title = document.Title, Category = document.Category, Text = document.Text,
            OriginalFileName = document.OriginalFileName, FileContentBase64 = document.FileContentBase64,
            MimeType = document.MimeType, LastModifiedUtc = document.LastModifiedUtc.ToString("O", CultureInfo.InvariantCulture),
            VersionToken = document.VersionToken
        })
        : Serializer.Serialize(value);

    public T? Deserialize<T>(string yaml)
    {
        if (string.IsNullOrWhiteSpace(yaml)) return default;
        if (typeof(T) == typeof(CareerDocument))
        {
            var data = Deserializer.Deserialize<CareerDocumentYaml>(yaml) ?? new();
            var timestamp = DateTimeOffset.TryParse(data.LastModifiedUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var parsed) ? parsed : DateTimeOffset.MinValue;
            return (T)(object)new CareerDocument(data.Key, data.Title, data.Category, data.Text,
                data.OriginalFileName, data.FileContentBase64, data.MimeType, timestamp, data.VersionToken);
        }
        return Deserializer.Deserialize<T>(yaml);
    }

    private sealed class CareerDocumentYaml
    {
        public string Key { get; set; } = "";
        public string Title { get; set; } = "";
        public string Category { get; set; } = "";
        public string Text { get; set; } = "";
        public string? OriginalFileName { get; set; }
        public string? FileContentBase64 { get; set; }
        public string? MimeType { get; set; }
        public string LastModifiedUtc { get; set; } = "";
        public string? VersionToken { get; set; }
    }

    private sealed class CanonicalDateYamlConverter : IYamlTypeConverter
    {
        public bool Accepts(Type type)
        {
            var actual = Nullable.GetUnderlyingType(type) ?? type;
            return actual == typeof(DateTimeOffset) || actual == typeof(DateOnly);
        }

        public object? ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
        {
            var scalar = parser.Consume<Scalar>();
            if (string.IsNullOrWhiteSpace(scalar.Value) || scalar.Value.Equals("null", StringComparison.OrdinalIgnoreCase))
                return null;

            var actual = Nullable.GetUnderlyingType(type) ?? type;
            if (actual == typeof(DateTimeOffset))
                return DateTimeOffset.Parse(scalar.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            if (actual == typeof(DateOnly))
                return DateOnly.Parse(scalar.Value, CultureInfo.InvariantCulture);
            throw new InvalidOperationException($"Unsupported canonical date type '{type}'.");
        }

        public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer)
        {
            var scalar = value switch
            {
                null => "null",
                DateTimeOffset timestamp => timestamp.ToString("O", CultureInfo.InvariantCulture),
                DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                _ => throw new InvalidOperationException($"Unsupported canonical date value '{value.GetType()}'.")
            };
            emitter.Emit(new Scalar(scalar));
        }
    }
}
