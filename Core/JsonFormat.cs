using System.Text.Json.Serialization;

namespace QRCodeMaker.Core;

/// <summary>Prepares the reading and writing of JSON files while building, which makes the app start faster.</summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class JsonFormat : JsonSerializerContext;
