using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Plugin interface for laboratory instrument and proprietary scientific data importers.
/// </summary>
public interface ILabFormatImporter
{
    /// <summary>
    /// User-friendly name of the file format.
    /// </summary>
    string FormatName { get; }

    /// <summary>
    /// List of file extensions supported (e.g., [".mat", ".dat"]).
    /// </summary>
    IReadOnlyList<string> SupportedExtensions { get; }

    /// <summary>
    /// Checks whether the file matches the expected binary or text signature.
    /// </summary>
    bool CanImport(string filePath);

    /// <summary>
    /// Imports the scientific file into one or more worksheets.
    /// </summary>
    IReadOnlyList<Worksheet> Import(string filePath);
}

/// <summary>
/// Global registry for discovery and invocation of scientific data importers.
/// </summary>
public static class ImporterRegistry
{
    private static readonly List<ILabFormatImporter> Importers = [];
    private static readonly object SyncLock = new();

    static ImporterRegistry()
    {
        // Register default built-in instrument importers
        Register(new BuiltinMatlabImporter());
        Register(new BuiltinJsonLinesImporter());
        Register(new BuiltinWavImporter());
        Register(new BuiltinInstrumentSpectraImporter());
    }

    public static void Register(ILabFormatImporter importer)
    {
        ArgumentNullException.ThrowIfNull(importer);
        lock (SyncLock)
        {
            Importers.Add(importer);
        }
    }

    public static ILabFormatImporter? FindImporter(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        lock (SyncLock)
        {
            foreach (var importer in Importers)
            {
                if (importer.CanImport(filePath))
                {
                    return importer;
                }
            }
        }
        return null;
    }

    private sealed class BuiltinMatlabImporter : ILabFormatImporter
    {
        public string FormatName => "MATLAB Workspace File";
        public IReadOnlyList<string> SupportedExtensions => [".mat"];

        public bool CanImport(string filePath)
        {
            return filePath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase);
        }

        public IReadOnlyList<Worksheet> Import(string filePath)
        {
            return [MatlabFileReader.ReadMatFile(filePath)];
        }
    }

    private sealed class BuiltinJsonLinesImporter : ILabFormatImporter
    {
        public string FormatName => "JSON / NDJSON Records";
        public IReadOnlyList<string> SupportedExtensions => [".json", ".ndjson", ".jsonl"];

        public bool CanImport(string filePath)
        {
            return filePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(".ndjson", StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase);
        }

        public IReadOnlyList<Worksheet> Import(string filePath)
        {
            return [JsonLinesReader.ReadJson(filePath)];
        }
    }

    private sealed class BuiltinWavImporter : ILabFormatImporter
    {
        public string FormatName => "WAV Audio Waveform";
        public IReadOnlyList<string> SupportedExtensions => [".wav"];

        public bool CanImport(string filePath)
        {
            return filePath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
        }

        public IReadOnlyList<Worksheet> Import(string filePath)
        {
            return [WavAudioReader.ReadWav(filePath)];
        }
    }

    private sealed class BuiltinInstrumentSpectraImporter : ILabFormatImporter
    {
        public string FormatName => "JCAMP-DX / XRD Spectra";
        public IReadOnlyList<string> SupportedExtensions => [".dx", ".jdx", ".xrd", ".dat"];

        public bool CanImport(string filePath)
        {
            return filePath.EndsWith(".dx", StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(".jdx", StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(".xrd", StringComparison.OrdinalIgnoreCase);
        }

        public IReadOnlyList<Worksheet> Import(string filePath)
        {
            return [ScientificInstrumentTextReader.ReadInstrumentFile(filePath)];
        }
    }
}
