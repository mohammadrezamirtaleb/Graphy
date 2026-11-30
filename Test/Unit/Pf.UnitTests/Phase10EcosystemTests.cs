// <copyright file="Phase10EcosystemTests.cs" company="Graphy">
// Copyright (c) Graphy. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.IO;
using System.Text.Json;
using Pf.Api;
using Pf.Core;
using Pf.Plugins.Abstractions;
using Xunit;

namespace Pf.UnitTests;

public class Phase10EcosystemTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PLAN.md")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? Directory.GetCurrentDirectory();
    }

    [Fact]
    public void P10_01_MigrationGuide_And_Cookbook_Exist_And_Are_WellFormed()
    {
        string root = FindRepoRoot();
        string migrationDoc = Path.Combine(root, "docs", "user", "migration-guide.md");
        string cookbookDoc = Path.Combine(root, "docs", "user", "recipes-cookbook.md");

        Assert.True(File.Exists(migrationDoc), $"migration-guide.md must exist at {migrationDoc}");
        Assert.True(File.Exists(cookbookDoc), $"recipes-cookbook.md must exist at {cookbookDoc}");

        string contentMigration = File.ReadAllText(migrationDoc);
        Assert.Contains("OriginPro", contentMigration, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GraphPad Prism", contentMigration, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Microsoft Excel", contentMigration, StringComparison.OrdinalIgnoreCase);

        string contentCookbook = File.ReadAllText(cookbookDoc);
        Assert.Contains("Dose-Response", contentCookbook, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Kaplan-Meier", contentCookbook, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SPC", contentCookbook, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void P10_02_InAppHelpService_SearchesRecipesEffectively()
    {
        var allRecipes = InAppHelpService.AllRecipes;
        Assert.NotEmpty(allRecipes);

        var doseResults = InAppHelpService.Search("dose-response");
        Assert.NotEmpty(doseResults);
        Assert.Contains(doseResults, r => r.Id == "dose_response");

        var tagResults = InAppHelpService.Search("ec50");
        Assert.NotEmpty(tagResults);

        var emptyResults = InAppHelpService.Search("nonexistent_keyword_xyz");
        Assert.Empty(emptyResults);
    }

    [Fact]
    public void P10_03_UpdateCheckService_ComparesVersionsCorrectly()
    {
        string jsonNewer = """
        {
            "version": "1.2.0",
            "releaseNotes": "Added new Rietveld XRD fitting.",
            "downloadUrl": "https://github.com/mohammadrezamirtaleb/Graphy/downloads/v1.2.0.msix",
            "isMandatorySecurityUpdate": false
        }
        """;

        var resultNewer = UpdateCheckService.EvaluateReleaseManifest(jsonNewer, current: new Version(1, 0, 0));
        Assert.True(resultNewer.IsUpdateAvailable);
        Assert.Equal(new Version(1, 2, 0), resultNewer.LatestVersion);
        Assert.NotNull(resultNewer.ReleaseInfo);
        Assert.False(resultNewer.ReleaseInfo.IsMandatorySecurityUpdate);

        string jsonOlder = """
        {
            "version": "0.9.5",
            "releaseNotes": "Old release.",
            "downloadUrl": "https://github.com/mohammadrezamirtaleb/Graphy/downloads/v0.9.5.msix",
            "isMandatorySecurityUpdate": false
        }
        """;

        var resultOlder = UpdateCheckService.EvaluateReleaseManifest(jsonOlder, current: new Version(1, 0, 0));
        Assert.False(resultOlder.IsUpdateAvailable);
    }

    [Fact]
    public void P10_04_PluginGallery_DiscoversAndVerifiesIntegrity()
    {
        var all = PluginGallery.Search();
        Assert.True(all.Count >= 4);

        var chemistry = PluginGallery.Search(category: "Chemistry");
        Assert.Single(chemistry);
        Assert.Contains("FTIR", chemistry[0].Name, StringComparison.OrdinalIgnoreCase);

        // Verify SHA-256 cryptographic check
        bool valid = PluginGallery.VerifyPluginIntegrity(
            "pf.plugin.crystallography",
            "A1B2C3D4E5F60718293A4B5C6D7E8F90A1B2C3D4E5F60718293A4B5C6D7E8F90"
        );
        Assert.True(valid);

        bool invalid = PluginGallery.VerifyPluginIntegrity(
            "pf.plugin.crystallography",
            "CORRUPTED_HASH_000000000000000000000000000000000000000000000000"
        );
        Assert.False(invalid);
    }

    [Fact]
    public void P10_06_ExampleGalleryManifest_IsValidJson()
    {
        string repoRoot = FindRepoRoot();
        string manifestPath = Path.Combine(repoRoot, "examples", "gallery_manifest.json");
        Assert.True(File.Exists(manifestPath), $"gallery_manifest.json must exist at {manifestPath}");

        string json = File.ReadAllText(manifestPath);
        using var doc = JsonDocument.Parse(json);
        var rootElement = doc.RootElement;

        Assert.Equal("Graphy Scientific Example Gallery", rootElement.GetProperty("galleryTitle").GetString());
        var categories = rootElement.GetProperty("categories");
        Assert.True(categories.GetArrayLength() >= 3);
    }
}
