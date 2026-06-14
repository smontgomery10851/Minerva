using System.Text.Json;

namespace Minerva.Cli.Output;

public class OutputEnvelope
{
    public bool Success { get; init; }
    public object? Data { get; init; }
    public List<string> Errors { get; init; } = [];
    public List<string> ActionsTaken { get; init; } = [];

    public static OutputEnvelope Ok(object? data = null, IEnumerable<string>? actions = null) => new()
    {
        Success = true,
        Data = data,
        ActionsTaken = actions?.ToList() ?? []
    };

    public static OutputEnvelope Fail(string error, IEnumerable<string>? actions = null) => new()
    {
        Success = false,
        Errors = [error],
        ActionsTaken = actions?.ToList() ?? []
    };

    public string ToJson() =>
        JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
}
