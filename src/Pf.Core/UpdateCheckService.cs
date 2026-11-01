// <copyright file="UpdateCheckService.cs" company="Plotforge">
// Copyright (c) Plotforge. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Pf.Core;

/// <summary>
/// Information about an available software update release.
/// </summary>
public record UpdateReleaseInfo(
    string Version,
    string ReleaseNotes,
    Uri? DownloadUri,
    DateTime PublishedDate,
    bool IsMandatorySecurityUpdate);

/// <summary>
/// Status of an update check.
/// </summary>
public record UpdateCheckResult(
    bool IsUpdateAvailable,
    Version CurrentVersion,
    Version? LatestVersion,
    UpdateReleaseInfo? ReleaseInfo);

/// <summary>
/// Opt-in, telemetry-free update checking service (P10-03).
/// Never polls the network without explicit user opt-in.
/// </summary>
public static class UpdateCheckService
{
    public static readonly Version CurrentVersion = new(1, 0, 0);

    /// <summary>
    /// Checks for newer releases given a JSON release manifest.
    /// Pure function suitable for offline unit testing and online update queries.
    /// </summary>
    public static UpdateCheckResult EvaluateReleaseManifest(string manifestJson, Version? current = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestJson);
        current ??= CurrentVersion;

        using var doc = JsonDocument.Parse(manifestJson);
        var root = doc.RootElement;

        string versionStr = root.GetProperty("version").GetString() ?? "1.0.0";
        string notes = root.TryGetProperty("releaseNotes", out var n) ? n.GetString() ?? string.Empty : string.Empty;
        string url = root.TryGetProperty("downloadUrl", out var u) ? u.GetString() ?? string.Empty : string.Empty;
        Uri? uri = Uri.TryCreate(url, UriKind.Absolute, out var parsedUri) ? parsedUri : null;
        bool security = root.TryGetProperty("isMandatorySecurityUpdate", out var s) && s.GetBoolean();

        if (Version.TryParse(versionStr, out var latestVersion))
        {
            bool isNewer = latestVersion > current;
            var release = new UpdateReleaseInfo(
                Version: versionStr,
                ReleaseNotes: notes,
                DownloadUri: uri,
                PublishedDate: DateTime.UtcNow,
                IsMandatorySecurityUpdate: security
            );

            return new UpdateCheckResult(
                IsUpdateAvailable: isNewer,
                CurrentVersion: current,
                LatestVersion: latestVersion,
                ReleaseInfo: release
            );
        }

        return new UpdateCheckResult(
            IsUpdateAvailable: false,
            CurrentVersion: current,
            LatestVersion: current,
            ReleaseInfo: null
        );
    }
}
