using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Pf.Core;

namespace Pf.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args == null || args.Length == 0)
        {
            PrintUsage();
            return 0;
        }

        if (string.Equals(args[0], "audit", StringComparison.OrdinalIgnoreCase) &&
            args.Length >= 3 &&
            string.Equals(args[1], "verify", StringComparison.OrdinalIgnoreCase))
        {
            string path = args[2];
            return VerifyAuditLog(path);
        }

        if (string.Equals(args[0], "--version", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(args[0], "-v", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Plotforge CLI (pf) v0.1.0");
            return 0;
        }

        PrintUsage();
        return 1;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "CLI top-level error handler outputs error to standard error.")]
    private static int VerifyAuditLog(string filePath)
    {
        if (!File.Exists(filePath))
        {
            Console.Error.WriteLine($"Error: Audit log file not found at '{filePath}'.");
            return 1;
        }

        try
        {
            string json = File.ReadAllText(filePath);
            var log = AuditLog.FromJson(json);
            var result = log.Verify();

            if (result.IsValid)
            {
                Console.WriteLine($"[PASS] {result.Message}");
                return 0;
            }
            else
            {
                Console.Error.WriteLine($"[FAIL] {result.Message}");
                return 1;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[ERROR] Failed to verify audit log: {ex.Message}");
            return 1;
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Plotforge Command-Line Interface (pf)");
        Console.WriteLine("Usage:");
        Console.WriteLine("  pf audit verify <file.json>   Verify cryptographic hash chain of an audit log");
        Console.WriteLine("  pf --version                  Show version information");
    }
}
