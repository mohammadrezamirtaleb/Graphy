using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Pf.Analysis;

public record LockedAnalysisRecord(
    string AnalysisId,
    string AnalysisName,
    string PayloadSha256,
    string SignedByUser,
    DateTime TimestampUtc,
    bool IsLocked,
    string? UnlockReason);

/// <summary>
/// GxP regulatory reporting, cryptographic analysis freezing, and signature-ready compliance reporting.
/// </summary>
public class GxPReportManager
{
    private readonly Dictionary<string, LockedAnalysisRecord> _lockedAnalyses = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Freezes an analysis result with a cryptographic SHA-256 integrity signature.
    /// </summary>
    public LockedAnalysisRecord LockAnalysis(string analysisId, string analysisName, string payload, string signedByUser)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(analysisId);
        ArgumentException.ThrowIfNullOrWhiteSpace(analysisName);
        ArgumentNullException.ThrowIfNull(payload);

        string hash = ComputeSha256(payload);
        var record = new LockedAnalysisRecord(
            analysisId,
            analysisName,
            hash,
            string.IsNullOrWhiteSpace(signedByUser) ? Environment.UserName : signedByUser,
            DateTime.UtcNow,
            IsLocked: true,
            UnlockReason: null);

        _lockedAnalyses[analysisId] = record;
        return record;
    }

    /// <summary>
    /// Verifies the cryptographic integrity of a locked analysis payload.
    /// </summary>
    public bool VerifyIntegrity(string analysisId, string currentPayload)
    {
        if (!_lockedAnalyses.TryGetValue(analysisId, out var record) || !record.IsLocked)
        {
            return false;
        }

        string currentHash = ComputeSha256(currentPayload);
        return string.Equals(record.PayloadSha256, currentHash, StringComparison.Ordinal);
    }

    /// <summary>
    /// Unlocks an analysis with an explicit compliance justification reason for the audit trail.
    /// </summary>
    public LockedAnalysisRecord UnlockAnalysis(string analysisId, string justificationReason, string unlockedByUser)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(analysisId);
        ArgumentException.ThrowIfNullOrWhiteSpace(justificationReason);

        if (!_lockedAnalyses.TryGetValue(analysisId, out var existing))
        {
            throw new KeyNotFoundException("No locked analysis found with id: " + analysisId);
        }

        var unlocked = existing with
        {
            IsLocked = false,
            UnlockReason = string.Format(CultureInfo.InvariantCulture, "Unlocked by '{0}' on {1:O}: {2}", unlockedByUser, DateTime.UtcNow, justificationReason)
        };

        _lockedAnalyses[analysisId] = unlocked;
        return unlocked;
    }

    /// <summary>
    /// Generates a regulatory compliance audit trail report with signature blocks in Markdown.
    /// </summary>
    public static string GenerateComplianceReport(
        string projectName,
        IReadOnlyList<LockedAnalysisRecord> lockedRecords,
        IReadOnlyList<string> auditLogEvents)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "# GxP Regulatory Compliance Report: {0}", projectName));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "**Generated:** {0:O} (UTC)", DateTime.UtcNow));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "**System:** Plotforge Native Windows Studio (v0.1.0)"));
        sb.AppendLine();

        sb.AppendLine("## 1. Locked & Validated Analyses");
        sb.AppendLine("| Analysis ID | Name | SHA-256 Fingerprint | Signed By | Timestamp | Status |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- |");

        if (lockedRecords != null)
        {
            foreach (var r in lockedRecords)
            {
                string status = r.IsLocked ? "LOCKED" : "UNLOCKED: " + (r.UnlockReason ?? "");
                string shortHash = string.Concat(r.PayloadSha256.AsSpan(0, Math.Min(16, r.PayloadSha256.Length)), "...");
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "| {0} | {1} | `{2}` | {3} | {4:O} | {5} |",
                    r.AnalysisId, r.AnalysisName, shortHash, r.SignedByUser, r.TimestampUtc, status));
            }
        }
        sb.AppendLine();

        sb.AppendLine("## 2. Chronological Audit Trail");
        if (auditLogEvents != null && auditLogEvents.Count > 0)
        {
            foreach (var evt in auditLogEvents)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- {0}", evt));
            }
        }
        else
        {
            sb.AppendLine("_No prior audit events recorded._");
        }
        sb.AppendLine();

        sb.AppendLine("## 3. Electronic Signature Block");
        sb.AppendLine("```");
        sb.AppendLine("REVIEWER SIGNATURE: ___________________________    DATE: ______________");
        sb.AppendLine("QUALITY ASSURANCE:  ___________________________    DATE: ______________");
        sb.AppendLine("```");

        return sb.ToString();
    }

    private static string ComputeSha256(string content)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexStringLower(hash);
    }
}
