using System;
using System.IO;
using Pf.Cli;
using Pf.Core;
using Xunit;

namespace Pf.UnitTests;

public class AuditLogTests
{
    [Fact]
    public void AuditLog_AppendsHashChainedEntries_AndVerifiesSuccessfully()
    {
        var log = new AuditLog();

        log.Append("Alice", "Created Worksheet Data1", "prj.AddWorksheet(\"Data1\")", "HASH_001");
        log.Append("Alice", "Added Column Voltage", "ws.AddColumn(\"Voltage\")", "HASH_002");
        log.Append("Bob", "Set Cell (0,0) = 4.2", "col(\"Voltage\")[0] = 4.2", "HASH_003");

        Assert.Equal(3, log.Count);

        var result = log.Verify();
        Assert.True(result.IsValid);
        Assert.Contains("3 entries intact", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AuditLog_DetectsContentTampering()
    {
        var log = new AuditLog();
        log.Append("Alice", "Initial Raw Data", "cmd1()", "HASH_001");
        log.Append("Alice", "Recalculate Fit", "cmd2()", "HASH_002");

        string json = log.ToJson();

        // Tamper with the JSON by modifying an action description
        string tamperedJson = json.Replace("Recalculate Fit", "Recalculate Fit (Tampered)", StringComparison.Ordinal);
        var tamperedLog = AuditLog.FromJson(tamperedJson);

        var verifyResult = tamperedLog.Verify();
        Assert.False(verifyResult.IsValid);
        Assert.Equal(2, verifyResult.TamperedSequence);
        Assert.Contains("Entry hash mismatch", verifyResult.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AuditLog_DetectsChainBreakOnEntryDeletion()
    {
        var log = new AuditLog();
        log.Append("Alice", "Step 1", "s1()", "H1");
        log.Append("Alice", "Step 2", "s2()", "H2");
        log.Append("Alice", "Step 3", "s3()", "H3");

        // Remove the middle entry
        var tamperedEntries = new[] { log.Entries[0], log.Entries[2] };
        var tamperedLog = new AuditLog();
        tamperedLog.LoadEntries(tamperedEntries);

        var result = tamperedLog.Verify();
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Cli_PfAuditVerify_ReturnsZeroForValid_AndOneForTampered()
    {
        var log = new AuditLog();
        log.Append("Scientist", "Experiment Setup", "run()", "STATE_OK");

        string tempFile = Path.Combine(Path.GetTempPath(), $"audit_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, log.ToJson());

            // CLI verify valid log
            int exitCodeValid = Program.Main(["audit", "verify", tempFile]);
            Assert.Equal(0, exitCodeValid);

            // Tamper file on disk
            File.WriteAllText(tempFile, log.ToJson().Replace("STATE_OK", "STATE_TAMPERED", StringComparison.Ordinal));
            int exitCodeTampered = Program.Main(["audit", "verify", tempFile]);
            Assert.Equal(1, exitCodeTampered);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }
}
