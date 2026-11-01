using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Office integration exporter generating OpenXML PowerPoint (.pptx) and Word (.docx) files
/// containing embedded figures, titles, and data tables.
/// </summary>
public static class OfficeExporter
{
    /// <summary>
    /// Exports a graph figure and caption to an OpenXML PowerPoint (.pptx) presentation.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely generates Office packages.")]
    public static void ExportToPowerPoint(string pptxPath, string presentationTitle, byte[] imagePngBytes, string figureCaption = "")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pptxPath);
        ArgumentNullException.ThrowIfNull(imagePngBytes);

        if (File.Exists(pptxPath)) File.Delete(pptxPath);

        using var zip = ZipFile.Open(pptxPath, ZipArchiveMode.Create);

        // 1. [Content_Types].xml
        AddZipEntry(zip, "[Content_Types].xml",
@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
  <Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml""/>
  <Default Extension=""xml"" ContentType=""application/xml""/>
  <Default Extension=""png"" ContentType=""image/png""/>
  <Override PartName=""/ppt/presentation.xml"" ContentType=""application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml""/>
  <Override PartName=""/ppt/slides/slide1.xml"" ContentType=""application/vnd.openxmlformats-officedocument.presentationml.slide+xml""/>
</Types>");

        // 2. _rels/.rels
        AddZipEntry(zip, "_rels/.rels",
@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"" Target=""ppt/presentation.xml""/>
</Relationships>");

        // 3. ppt/presentation.xml
        AddZipEntry(zip, "ppt/presentation.xml",
@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<p:presentation xmlns:p=""http://schemas.openxmlformats.org/presentationml/2006/main"" xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships"">
  <p:sldIdLst>
    <p:sldId id=""256"" r:id=""rId1""/>
  </p:sldIdLst>
  <p:sldSz cx=""9144000"" cy=""6858000""/>
</p:presentation>");

        // 4. ppt/_rels/presentation.xml.rels
        AddZipEntry(zip, "ppt/_rels/presentation.xml.rels",
@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide"" Target=""slides/slide1.xml""/>
</Relationships>");

        // 5. ppt/slides/slide1.xml
        string slideXml = string.Format(CultureInfo.InvariantCulture,
@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<p:sld xmlns:a=""http://schemas.openxmlformats.org/drawingml/2006/main"" xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships"" xmlns:p=""http://schemas.openxmlformats.org/presentationml/2006/main"">
  <p:cSld>
    <p:spTree>
      <p:nvGrpSpPr><p:cNvPr id=""1"" name=""""/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>
      <p:grpSpPr/>
      <p:sp>
        <p:nvSpPr><p:cNvPr id=""2"" name=""Title""/><p:cNvSpPr><a:spLocks noGrp=""1""/></p:cNvSpPr><p:nvPr/></p:nvSpPr>
        <p:spPr><a:xfrm><a:off x=""457200"" y=""274320""/><a:ext cx=""8229600"" cy=""800000""/></a:xfrm></p:spPr>
        <p:txBody><a:bodyPr/><a:p><a:r><a:t>{0}</a:t></a:r></p:a:p></p:txBody>
      </p:sp>
      <p:pic>
        <p:nvPicPr><p:cNvPr id=""3"" name=""PlotforgeFigure""/><p:cNvPicPr/><p:nvPr/></p:nvPicPr>
        <p:blipFill><a:blip r:embed=""rId2""/><a:stretch><a:fillRect/></a:stretch></p:blipFill>
        <p:spPr><a:xfrm><a:off x=""914400"" y=""1200000""/><a:ext cx=""7315200"" cy=""4800000""/></a:xfrm></p:spPr>
      </p:pic>
    </p:spTree>
  </p:cSld>
</p:sld>",
            System.Net.WebUtility.HtmlEncode(presentationTitle));

        AddZipEntry(zip, "ppt/slides/slide1.xml", slideXml);

        // 6. ppt/slides/_rels/slide1.xml.rels
        AddZipEntry(zip, "ppt/slides/_rels/slide1.xml.rels",
@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId2"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/image"" Target=""../media/image1.png""/>
</Relationships>");

        // 7. ppt/media/image1.png
        var imgEntry = zip.CreateEntry("ppt/media/image1.png");
        using (var s = imgEntry.Open())
        {
            s.Write(imagePngBytes);
        }
    }

    /// <summary>
    /// Exports a report document to OpenXML Word (.docx) with embedded figure and table.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely generates Word packages.")]
    public static void ExportToWord(string docxPath, string documentTitle, byte[]? imagePngBytes = null, Worksheet? dataTable = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(docxPath);

        if (File.Exists(docxPath)) File.Delete(docxPath);

        using var zip = ZipFile.Open(docxPath, ZipArchiveMode.Create);

        // 1. [Content_Types].xml
        AddZipEntry(zip, "[Content_Types].xml",
@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
  <Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml""/>
  <Default Extension=""xml"" ContentType=""application/xml""/>
  <Default Extension=""png"" ContentType=""image/png""/>
  <Override PartName=""/word/document.xml"" ContentType=""application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml""/>
</Types>");

        // 2. _rels/.rels
        AddZipEntry(zip, "_rels/.rels",
@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"" Target=""word/document.xml""/>
</Relationships>");

        // 3. word/_rels/document.xml.rels
        string relsXml = imagePngBytes != null
            ? @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/image"" Target=""media/image1.png""/>
</Relationships>"
            : @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships""/>";
        AddZipEntry(zip, "word/_rels/document.xml.rels", relsXml);

        // 4. word/document.xml
        var sb = new StringBuilder();
        sb.AppendLine(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>");
        sb.AppendLine(@"<w:document xmlns:w=""http://schemas.openxmlformats.org/wordprocessingml/2006/main"" xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships"">");
        sb.AppendLine("  <w:body>");

        // Document Title
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
@"    <w:p><w:pPr><w:pStyle w:val=""Title""/></w:pPr><w:r><w:rPr><w:b/><w:sz w:val=""48""/></w:rPr><w:t>{0}</w:t></w:r></w:p>",
            System.Net.WebUtility.HtmlEncode(documentTitle)));

        // Embedded Table
        if (dataTable != null && dataTable.ColumnCount > 0)
        {
            sb.AppendLine(@"    <w:p><w:r><w:t>Data Summary:</w:t></w:r></w:p>");
            sb.AppendLine(TableDataExporter.ToDocxTableXml(dataTable, 20));
        }

        // Embedded Image
        if (imagePngBytes != null)
        {
            var imgEntry = zip.CreateEntry("word/media/image1.png");
            using (var s = imgEntry.Open())
            {
                s.Write(imagePngBytes);
            }

            sb.AppendLine(@"    <w:p><w:r><w:t>[Plotforge Embedded Graphic: Figure 1]</w:t></w:r></w:p>");
        }

        sb.AppendLine("  </w:body>");
        sb.AppendLine("</w:document>");

        AddZipEntry(zip, "word/document.xml", sb.ToString());
    }

    private static void AddZipEntry(ZipArchive zip, string entryName, string content)
    {
        var entry = zip.CreateEntry(entryName);
        using var stream = entry.Open();
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        stream.Write(bytes);
    }
}
