using System.Text.Json;
using System.Text.Json.Serialization;
using Tack.Core.Settings;

namespace Tack.Core.Storage.Json;

/// <summary>
/// Reads the board's size, a percentage, leniently as the choices are read:
/// any number snaps to the nearest size there is (<see cref="BoardSizes.Snap"/>),
/// and anything else reads as the usual size and never stops the file loading.
/// </summary>
public sealed class BoardSizeJsonConverter : JsonConverter<int>
{
    public override bool HandleNull => true;

    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out var percent) && double.IsFinite(percent))
        {
            return BoardSizes.Snap((int)Math.Round(Math.Clamp(percent, 0, 1000)));
        }
        reader.Skip();
        return BoardSizes.Default;
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
}
