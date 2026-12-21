using System.Text.Json.Serialization;
using Tack.Core.Storage.Json;

namespace Tack.Link;

/// <summary>
/// The messages' JSON, generated at build time so it works under Native AOT
/// with no reflection. Enums are written as their names and the appearance
/// choices as board.json writes them, so a message reads plainly in a trace.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    Converters = [typeof(FeltJsonConverter), typeof(FrameJsonConverter), typeof(NotePaperJsonConverter)])]
[JsonSerializable(typeof(LinkMessage))]
internal sealed partial class LinkJsonContext : JsonSerializerContext;
