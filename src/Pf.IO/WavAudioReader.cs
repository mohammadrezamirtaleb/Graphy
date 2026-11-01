using System;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Reader for WAV (RIFF/WAVE PCM) audio files into worksheets with Time and Channel amplitude columns.
/// </summary>
public static class WavAudioReader
{
    /// <summary>
    /// Reads a WAV PCM audio file into a Worksheet with a Time column and channel columns.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely handles corrupt WAV headers or files.")]
    public static Worksheet ReadWav(string filePath, string worksheetName = "AudioSignal", int maxSamples = 1_000_000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("WAV file not found", filePath);
        }

        using var fs = File.OpenRead(filePath);
        using var reader = new BinaryReader(fs);

        if (fs.Length < 44)
        {
            throw new InvalidDataException("File is too small to be a valid WAV file.");
        }

        // RIFF header
        byte[] riff = reader.ReadBytes(4);
        if (Encoding.ASCII.GetString(riff) != "RIFF")
            throw new InvalidDataException("Invalid WAV file: missing RIFF header.");

        int fileSize = reader.ReadInt32();
        byte[] wave = reader.ReadBytes(4);
        if (Encoding.ASCII.GetString(wave) != "WAVE")
            throw new InvalidDataException("Invalid WAV file: missing WAVE header.");

        short audioFormat = 1; // 1 = PCM
        short channels = 1;
        int sampleRate = 44100;
        short bitsPerSample = 16;
        int dataSize = 0;
        long dataPos = 0;

        // Parse chunks
        while (fs.Position < fs.Length - 8)
        {
            byte[] chunkId = reader.ReadBytes(4);
            int chunkSize = reader.ReadInt32();
            string chunkName = Encoding.ASCII.GetString(chunkId);

            if (chunkName == "fmt ")
            {
                audioFormat = reader.ReadInt16();
                channels = reader.ReadInt16();
                sampleRate = reader.ReadInt32();
                int byteRate = reader.ReadInt32();
                short blockAlign = reader.ReadInt16();
                bitsPerSample = reader.ReadInt16();
                int extra = chunkSize - 16;
                if (extra > 0) fs.Seek(extra, SeekOrigin.Current);
            }
            else if (chunkName == "data")
            {
                dataSize = chunkSize;
                dataPos = fs.Position;
                break;
            }
            else
            {
                if (chunkSize > 0)
                {
                    fs.Seek(chunkSize, SeekOrigin.Current);
                }
            }
        }

        if (dataPos == 0 || channels <= 0 || sampleRate <= 0)
        {
            throw new InvalidDataException("Could not find valid 'data' chunk or audio format in WAV file.");
        }

        fs.Seek(dataPos, SeekOrigin.Begin);
        int bytesPerSample = bitsPerSample / 8;
        if (bytesPerSample <= 0) bytesPerSample = 2;

        int totalSamples = dataSize / (channels * bytesPerSample);
        int sampleCount = Math.Min(totalSamples, maxSamples);

        var sheet = new Worksheet(string.IsNullOrWhiteSpace(worksheetName) ? "AudioSignal" : worksheetName);
        var timeCol = new NativeColumn<double>("Time (s)");
        sheet.AddColumn(timeCol);

        var channelCols = new NativeColumn<double>[channels];
        for (int c = 0; c < channels; c++)
        {
            channelCols[c] = new NativeColumn<double>(string.Format(CultureInfo.InvariantCulture, "Channel {0}", c + 1));
            sheet.AddColumn(channelCols[c]);
        }

        double dt = 1.0 / sampleRate;

        for (int i = 0; i < sampleCount; i++)
        {
            timeCol[i] = i * dt;

            for (int c = 0; c < channels; c++)
            {
                double amp = 0.0;
                if (bitsPerSample == 16)
                {
                    short sample = reader.ReadInt16();
                    amp = sample / 32768.0;
                }
                else if (bitsPerSample == 8)
                {
                    byte sample = reader.ReadByte();
                    amp = (sample - 128) / 128.0;
                }
                else if (bitsPerSample == 32)
                {
                    if (audioFormat == 3) // IEEE float
                    {
                        amp = reader.ReadSingle();
                    }
                    else
                    {
                        int sample = reader.ReadInt32();
                        amp = sample / 2147483648.0;
                    }
                }
                else
                {
                    // Fallback read byte
                    byte b = reader.ReadByte();
                    amp = (b - 128) / 128.0;
                }
                channelCols[c][i] = amp;
            }
        }

        return sheet;
    }
}
