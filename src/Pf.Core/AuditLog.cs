using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Pf.Core;

public sealed record AuditEntry(
    long SequenceNumber,
    DateTime TimestampUtc,
    string UserName,
    string ActionDescription,
    string ScriptStatement,
    string DataStateHash,
    string PreviousEntryHash,
    string EntryHash);

public class AuditVerificationResult
{
    public bool IsValid { get; }
    public long TamperedSequence { get; }
    public string Message { get; }

    private AuditVerificationResult(bool isValid, long tamperedSequence, string message)
    {
        IsValid = isValid;
        TamperedSequence = tamperedSequence;
        Message = message;
    }

    public static AuditVerificationResult Success(int count) =>
        new(true, -1, $"Audit log verified successfully. {count} entries intact.");

    public static AuditVerificationResult Tampered(long sequence, string reason) =>
        new(false, sequence, $"Tampering detected at sequence {sequence}: {reason}");
}

public class AuditLog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";

    private readonly List<AuditEntry> _entries = [];
    private readonly object _lock = new();

    public IReadOnlyList<AuditEntry> Entries
    {
        get
        {
            lock (_lock)
            {
                return [.. _entries];
            }
        }
    }

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _entries.Count;
            }
        }
    }

    public AuditEntry Append(
        string userName,
        string actionDescription,
        string scriptStatement,
        string dataStateHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionDescription);

        lock (_lock)
        {
            long sequence = _entries.Count + 1;
            string prevHash = _entries.Count > 0 ? _entries[^1].EntryHash : GenesisHash;
            DateTime timestamp = DateTime.UtcNow;
            string user = string.IsNullOrWhiteSpace(userName) ? Environment.UserName : userName;

            string entryHash = ComputeEntryHash(
                sequence,
                timestamp,
                user,
                actionDescription,
                scriptStatement ?? string.Empty,
                dataStateHash ?? string.Empty,
                prevHash);

            var entry = new AuditEntry(
                sequence,
                timestamp,
                user,
                actionDescription,
                scriptStatement ?? string.Empty,
                dataStateHash ?? string.Empty,
                prevHash,
                entryHash);

            _entries.Add(entry);
            return entry;
        }
    }

    public void LoadEntries(IEnumerable<AuditEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        lock (_lock)
        {
            _entries.Clear();
            _entries.AddRange(entries);
        }
    }

    public AuditVerificationResult Verify()
    {
        lock (_lock)
        {
            if (_entries.Count == 0)
            {
                return AuditVerificationResult.Success(0);
            }

            string expectedPrev = GenesisHash;
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];

                if (entry.SequenceNumber != i + 1)
                {
                    return AuditVerificationResult.Tampered(
                        entry.SequenceNumber,
                        $"Sequence number mismatch (expected {i + 1}, got {entry.SequenceNumber}).");
                }

                if (!string.Equals(entry.PreviousEntryHash, expectedPrev, StringComparison.OrdinalIgnoreCase))
                {
                    return AuditVerificationResult.Tampered(
                        entry.SequenceNumber,
                        $"Hash chain broken. Entry previous hash does not match prior entry hash.");
                }

                string recomputedHash = ComputeEntryHash(
                    entry.SequenceNumber,
                    entry.TimestampUtc,
                    entry.UserName,
                    entry.ActionDescription,
                    entry.ScriptStatement,
                    entry.DataStateHash,
                    entry.PreviousEntryHash);

                if (!string.Equals(entry.EntryHash, recomputedHash, StringComparison.OrdinalIgnoreCase))
                {
                    return AuditVerificationResult.Tampered(
                        entry.SequenceNumber,
                        $"Entry hash mismatch. Content has been modified.");
                }

                expectedPrev = entry.EntryHash;
            }

            return AuditVerificationResult.Success(_entries.Count);
        }
    }

    public static string ComputeEntryHash(
        long sequence,
        DateTime timestamp,
        string user,
        string action,
        string script,
        string dataHash,
        string prevHash)
    {
        var sb = new StringBuilder();
        sb.Append(sequence).Append('|')
          .Append(timestamp.ToString("O", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
          .Append(user).Append('|')
          .Append(action).Append('|')
          .Append(script).Append('|')
          .Append(dataHash).Append('|')
          .Append(prevHash);

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash);
    }

    public string ToJson()
    {
        lock (_lock)
        {
            return JsonSerializer.Serialize(_entries, JsonOptions);
        }
    }

    public static AuditLog FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var entries = JsonSerializer.Deserialize<List<AuditEntry>>(json);
        var log = new AuditLog();
        if (entries != null)
        {
            log.LoadEntries(entries);
        }
        return log;
    }
}
