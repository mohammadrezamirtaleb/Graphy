using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using SkiaSharp;

namespace Pf.Render;

public enum FontCategory
{
    SansSerif,
    Serif,
    Math,
    Monospace
}

public sealed record PublicationFontInfo(
    string FamilyName,
    FontCategory Category,
    string Description,
    IReadOnlyList<string> Aliases,
    bool IsBundled = true);

public static class PublicationFonts
{
    public const string Inter = "Inter";
    public const string LiberationSans = "Liberation Sans";
    public const string LiberationSerif = "Liberation Serif";
    public const string StixTwoMath = "STIX Two Math";

    private static readonly ConcurrentDictionary<string, SKTypeface> CustomTypefaces = new(StringComparer.OrdinalIgnoreCase);

    private static readonly ReadOnlyCollection<PublicationFontInfo> StandardFontsList = new(
    [
        new PublicationFontInfo(
            LiberationSans,
            FontCategory.SansSerif,
            "Liberation Sans: Arial/Helvetica metrics-compatible open font for Nature, Cell, and Elsevier figures.",
            ["Arial", "Helvetica", "Nimbus Sans", "Sans-Serif"]),
        new PublicationFontInfo(
            LiberationSerif,
            FontCategory.Serif,
            "Liberation Serif: Times New Roman metrics-compatible open font for IEEE, Science, and APS figures.",
            ["Times New Roman", "Times", "Nimbus Roman", "Serif"]),
        new PublicationFontInfo(
            Inter,
            FontCategory.SansSerif,
            "Inter: Modern geometric open sans-serif optimized for screens and high-DPI scientific figures.",
            ["Inter UI", "InterDisplay"]),
        new PublicationFontInfo(
            StixTwoMath,
            FontCategory.Math,
            "STIX Two Math: Scientific, Technical, and Medical open standard math and symbol font.",
            ["STIX", "STIX Math", "Math", "STIXGeneral"])
    ]);

    public static IReadOnlyList<PublicationFontInfo> StandardFonts => StandardFontsList;

    public static void RegisterTypeface(string familyName, SKTypeface typeface)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(familyName);
        ArgumentNullException.ThrowIfNull(typeface);
        CustomTypefaces[familyName] = typeface;
    }

    public static void RegisterTypeface(string familyName, Stream stream)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(familyName);
        ArgumentNullException.ThrowIfNull(stream);
        var typeface = SKTypeface.FromStream(stream) ?? throw new InvalidOperationException($"Failed to load typeface '{familyName}' from stream.");
        CustomTypefaces[familyName] = typeface;
    }

    public static void RegisterTypeface(string familyName, byte[] fontData)
    {
        ArgumentNullException.ThrowIfNull(fontData);
        using var ms = new MemoryStream(fontData);
        RegisterTypeface(familyName, ms);
    }

    public static void ClearCustomTypefaces()
    {
        CustomTypefaces.Clear();
    }

    public static SKTypeface ResolveTypeface(string? requestedFamily)
    {
        if (string.IsNullOrWhiteSpace(requestedFamily))
        {
            return SKTypeface.Default;
        }

        string trimmed = requestedFamily.Trim();

        // 1. Direct custom registration match
        if (CustomTypefaces.TryGetValue(trimmed, out var customTypeface))
        {
            return customTypeface;
        }

        // 2. Exact match from system
        var direct = SKTypeface.FromFamilyName(trimmed);
        if (direct != null && !string.Equals(direct.FamilyName, SKTypeface.Default.FamilyName, StringComparison.OrdinalIgnoreCase))
        {
            return direct;
        }

        // 3. Match against standard aliases
        foreach (var info in StandardFontsList)
        {
            if (string.Equals(info.FamilyName, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                var tf = SKTypeface.FromFamilyName(info.FamilyName);
                if (tf != null) return tf;
            }

            foreach (var alias in info.Aliases)
            {
                if (string.Equals(alias, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    if (CustomTypefaces.TryGetValue(info.FamilyName, out var standardTf))
                    {
                        return standardTf;
                    }
                    var candidate = SKTypeface.FromFamilyName(info.FamilyName);
                    if (candidate != null) return candidate;
                }
            }
        }

        return direct ?? SKTypeface.Default;
    }
}
