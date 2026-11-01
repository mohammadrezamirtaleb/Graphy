using System;
using System.IO;

namespace Pf.Core;

/// <summary>
/// Security hardening utilities ensuring path traversal protection, zip-slip defense,
/// and sandboxed execution boundaries.
/// </summary>
public static class SecuritySanitizer
{
    /// <summary>
    /// Validates and resolves a target extraction file path, guarding against Zip-Slip and directory traversal attacks.
    /// Throws InvalidOperationException if the entry attempts to escape the destination directory.
    /// </summary>
    public static string ValidateAndResolveExtractionPath(string destinationDirectory, string entryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(entryPath);

        string canonicalDest = Path.GetFullPath(destinationDirectory);
        if (!canonicalDest.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
        {
            canonicalDest += Path.DirectorySeparatorChar;
        }

        string fullDestPath = Path.GetFullPath(Path.Combine(canonicalDest, entryPath));

        if (!fullDestPath.StartsWith(canonicalDest, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Security violation: Zip entry '{entryPath}' attempts directory traversal outside destination directory.");
        }

        return fullDestPath;
    }

    /// <summary>
    /// Validates that a user-entered formula contains no malicious reflection or dangerous system invocations.
    /// </summary>
    public static bool IsFormulaSafe(string formula, out string? securityReason)
    {
        securityReason = null;
        if (string.IsNullOrWhiteSpace(formula)) return true;

        string[] forbiddenTokens = ["System.", "Reflection", "Process", "AppDomain", "Assembly", "File", "Directory", "Environment"];

        foreach (var token in forbiddenTokens)
        {
            if (formula.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                securityReason = $"Formula contains disallowed security token '{token}'.";
                return false;
            }
        }

        return true;
    }
}
