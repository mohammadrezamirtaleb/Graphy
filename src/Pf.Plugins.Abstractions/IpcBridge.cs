using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Pf.Plugins.Abstractions;

public enum IpcMessageType
{
    Handshake,
    ExecuteScript,
    TransferData,
    Response,
    Error,
    Shutdown
}

public class IpcMessage
{
    public string MessageId { get; set; } = Guid.NewGuid().ToString("N");
    public IpcMessageType Type { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public bool Success { get; set; } = true;
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Protocol bridge for out-of-process Python, R, or native plugins communicating over standard streams or named pipes.
/// </summary>
public static class IpcBridge
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public static string SerializeMessage(IpcMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return JsonSerializer.Serialize(message, JsonOptions);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely parses IPC messages from external processes.")]
    public static IpcMessage? DeserializeMessage(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<IpcMessage>(json, JsonOptions);
        }
        catch
        {
            return new IpcMessage
            {
                Type = IpcMessageType.Error,
                Success = false,
                ErrorMessage = "Failed to deserialize IPC message payload."
            };
        }
    }
}
