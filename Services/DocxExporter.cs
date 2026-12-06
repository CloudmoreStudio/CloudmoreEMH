using System.IO.Compression;
using System.Security;
using System.Text;
using CloudmoreEMH.Models;

namespace CloudmoreEMH.Services;

public static class DocxExporter
{
    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string WP = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
    private const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string PIC = "http://schemas.openxmlformats.org/drawingml/2006/picture";

    public static string Generate(ExamPaper paper, string outputPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        var images = CollectImages(paper);
        var body = new StringBuilder();

        AppendParagraph(body, paper.Name, bold: true, halfPoints: 32, align: "center",
            asciiFont: "Times New Roman", eastAsiaFont: "黑体", spacingAfter: 120);

        if (paper.IncludeStudentInfo)
        {
            AppendParagraph(body, "班级：___________ 姓名：___________ 座号：___________",
                bold: true, halfPoints: 22, align: "center", eastAsiaFont: "黑体", spacingAfter: 240);
        }
        else
        {
            AppendParagraph(body, "", halfPoints: 12, spacingAfter: 120);
        }

        for (var i = 0; i < paper.Questions.Count; i++)
        {
            var question = paper.Questions[i];
            AppendQuestion(body, question, i + 1, images);
        }

        body.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/>");
        body.Append("<w:pgMar w:top=\"850\" w:right=\"1440\" w:bottom=\"850\" w:left=\"1440\" w:header=\"425\" w:footer=\"425\" w:gutter=\"0\"/>");
        body.Append("<w:cols w:space=\"425\"/><w:docGrid w:linePitch=\"312\"/></w:sectPr>");

        var document = $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:document xmlns:w=\"{W}\" xmlns:r=\"{R}\" xmlns:wp=\"{WP}\" xmlns:a=\"{A}\" xmlns:pic=\"{PIC}\"><w:body>{body}</w:body></w:document>";

        using var zip = ZipFile.Open(outputPath, ZipArchiveMode.Create);
        WriteEntry(zip, "[Content_Types].xml", ContentTypes(images));
        WriteEntry(zip, "_rels/.rels", RootRelationships());
        WriteEntry(zip, "word/_rels/document.xml.rels", DocumentRelationships(images));
        WriteEntry(zip, "word/document.xml", document);
        WriteEntry(zip, "word/styles.xml", StylesXml());
        WriteEntry(zip, "docProps/core.xml", CoreProperties(paper.Name));
        WriteEntry(zip, "docProps/app.xml", AppProperties());
        foreach (var image in images)
        {
            var entry = zip.CreateEntry($"word/media/{image.FileName}", CompressionLevel.Optimal);
            using var stream = entry.Open();
            stream.Write(image.Bytes);
        }
        return outputPath;
    }

    private static void AppendQuestion(StringBuilder body, QuestionItem question, int number, List<ImagePart> images)
    {
        var text = question.Content.Trim();
        if (string.IsNullOrWhiteSpace(text)) text = "（题目内容为空）";
        AppendParagraph(body, $"{number}. {text}", bold: false, halfPoints: 21, align: "left",
            asciiFont: "Times New Roman", eastAsiaFont: "宋体", spacingAfter: 80, spacingBefore: 80, preserveBreaks: true);

        if (question.Type == QuestionType.MultipleChoice && question.Options.Count > 0)
        {
            for (var i = 0; i < question.Options.Count; i++)
            {
                var option = question.Options[i].Trim();
                var label = $"{(char)('A' + i)}. {option}";
                AppendParagraph(body, label, halfPoints: 21, align: "left", asciiFont: "Times New Roman",
                    eastAsiaFont: "宋体", spacingAfter: 20, indentLeft: 360);
            }
        }

        foreach (var path in question.ImagePaths)
        {
            var image = images.FirstOrDefault(x => string.Equals(x.SourcePath, path, StringComparison.OrdinalIgnoreCase));
            if (image is null) continue;
            body.Append(ImageParagraph(image));
        }

        if (question.Type == QuestionType.Essay)
        {
            // 大题留出充足作答空间：约 2 英寸。
            for (var i = 0; i < 6; i++)
            {
                body.Append("<w:p><w:pPr><w:spacing w:after=\"0\" w:line=\"480\" w:lineRule=\"exact\"/></w:pPr></w:p>");
            }
        }
        else
        {
            AppendParagraph(body, "", halfPoints: 12, spacingAfter: 80);
        }
    }

    private static void AppendParagraph(StringBuilder body, string text, bool bold = false, int halfPoints = 21,
        string align = "left", string? asciiFont = "Times New Roman", string? eastAsiaFont = "宋体",
        int spacingAfter = 80, int spacingBefore = 0, bool preserveBreaks = false, int indentLeft = 0)
    {
        body.Append("<w:p><w:pPr>");
        body.Append($"<w:spacing w:before=\"{spacingBefore}\" w:after=\"{spacingAfter}\" w:line=\"300\" w:lineRule=\"auto\"/>");
        if (align == "center") body.Append("<w:jc w:val=\"center\"/>");
        if (indentLeft > 0) body.Append($"<w:ind w:left=\"{indentLeft}\"/>");
        body.Append("</w:pPr>");
        if (!string.IsNullOrEmpty(text))
        {
            var lines = preserveBreaks
                ? text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
                : [text];
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0) body.Append($"<w:r><w:rPr>{RunProperties(bold, halfPoints, asciiFont, eastAsiaFont)}</w:rPr><w:br/></w:r>");
                body.Append($"<w:r><w:rPr>{RunProperties(bold, halfPoints, asciiFont, eastAsiaFont)}</w:rPr><w:t xml:space=\"preserve\">{Escape(lines[i])}</w:t></w:r>");
            }
        }
        body.Append("</w:p>");
    }

    private static string RunProperties(bool bold, int halfPoints, string? asciiFont, string? eastAsiaFont)
    {
        var builder = new StringBuilder();
        builder.Append($"<w:rFonts w:ascii=\"{Escape(asciiFont ?? "Times New Roman")}\" w:hAnsi=\"{Escape(asciiFont ?? "Times New Roman")}\" w:eastAsia=\"{Escape(eastAsiaFont ?? "宋体")}\"/>");
        if (bold) builder.Append("<w:b/><w:bCs/>");
        builder.Append($"<w:sz w:val=\"{halfPoints}\"/><w:szCs w:val=\"{halfPoints}\"/>");
        return builder.ToString();
    }

    private static string ImageParagraph(ImagePart image)
    {
        long wEmu = image.WidthPx * 9525L;
        long hEmu = image.HeightPx * 9525L;
        const double maxW = 5.6 * 914400;
        const double maxH = 3.8 * 914400;
        var scale = Math.Min(1.0, Math.Min(maxW / Math.Max(wEmu, 1), maxH / Math.Max(hEmu, 1)));
        if (scale >= 1 && wEmu < 1.8 * 914400)
        {
            var grow = Math.Min(1.8 * 914400 / Math.Max(wEmu, 1), maxH / Math.Max(hEmu, 1));
            scale = Math.Min(2.0, grow);
        }
        var width = Math.Max(1L, (long)(wEmu * scale));
        var height = Math.Max(1L, (long)(hEmu * scale));
        var id = image.ImageNumber;
        var builder = new StringBuilder();
        builder.Append("<w:p><w:pPr><w:jc w:val=\"center\"/><w:spacing w:before=\"60\" w:after=\"60\"/></w:pPr><w:r><w:drawing>");
        builder.Append($"<wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"{width}\" cy=\"{height}\"/>");
        builder.Append($"<wp:docPr id=\"{id}\" name=\"Picture {id}\"/><wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect=\"1\"/></wp:cNvGraphicFramePr>");
        builder.Append($"<a:graphic><a:graphicData uri=\"{PIC}\"><pic:pic>");
        builder.Append($"<pic:nvPicPr><pic:cNvPr id=\"{id}\" name=\"{Escape(image.FileName)}\"/><pic:cNvPicPr/></pic:nvPicPr>");
        builder.Append($"<pic:blipFill><a:blip r:embed=\"{image.RelationId}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>");
        builder.Append($"<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{width}\" cy=\"{height}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr>");
        builder.Append("</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
        return builder.ToString();
    }

    private static List<ImagePart> CollectImages(ExamPaper paper)
    {
        var list = new List<ImagePart>();
        var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var question in paper.Questions)
        {
            foreach (var path in question.ImagePaths)
            {
                if (!File.Exists(path) || !usedPaths.Add(path)) continue;
                var extension = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
                if (extension is not ("png" or "jpg" or "jpeg" or "gif" or "bmp")) continue;
                try
                {
                    var bytes = File.ReadAllBytes(path);
                    var (width, height) = ReadImageSize(bytes, extension);
                    if (width <= 0 || height <= 0) continue;
                    var index = list.Count + 1;
                    list.Add(new ImagePart
                    {
                        SourcePath = path,
                        Bytes = bytes,
                        Extension = extension,
                        FileName = $"image{index}.{extension}",
                        RelationId = $"rId{index + 1}",
                        ImageNumber = index,
                        WidthPx = width,
                        HeightPx = height
                    });
                }
                catch
                {
                    // Unreadable optional images should not stop paper export.
                }
            }
        }
        return list;
    }

    private static (int Width, int Height) ReadImageSize(byte[] bytes, string extension)
    {
        if (extension == "png" && bytes.Length > 24)
        {
            return (ReadBigEndianInt32(bytes, 16), ReadBigEndianInt32(bytes, 20));
        }
        if (extension == "gif" && bytes.Length > 10)
        {
            return (bytes[6] | (bytes[7] << 8), bytes[8] | (bytes[9] << 8));
        }
        if (extension == "bmp" && bytes.Length > 26)
        {
            return (Math.Abs(BitConverter.ToInt32(bytes, 18)), Math.Abs(BitConverter.ToInt32(bytes, 22)));
        }
        if (extension is "jpg" or "jpeg")
        {
            var offset = 2;
            while (offset + 9 < bytes.Length)
            {
                if (bytes[offset] != 0xFF)
                {
                    offset++;
                    continue;
                }
                var marker = bytes[offset + 1];
                if (marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or 0xC5 or 0xC6 or 0xC7 or 0xC9 or 0xCA or 0xCB or 0xCD or 0xCE or 0xCF)
                {
                    var height = (bytes[offset + 5] << 8) | bytes[offset + 6];
                    var width = (bytes[offset + 7] << 8) | bytes[offset + 8];
                    return (width, height);
                }
                if (offset + 3 >= bytes.Length) break;
                var length = (bytes[offset + 2] << 8) | bytes[offset + 3];
                if (length <= 0) break;
                offset += 2 + length;
            }
        }
        return (0, 0);
    }

    private static int ReadBigEndianInt32(byte[] bytes, int offset) =>
        (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];

    private static string ContentTypes(List<ImagePart> images)
    {
        var extensions = images.Select(x => x.Extension)
            .Append("rels").Append("xml")
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        builder.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
        foreach (var extension in extensions)
        {
            var contentType = extension switch
            {
                "rels" => "application/vnd.openxmlformats-package.relationships+xml",
                "xml" => "application/xml",
                "png" => "image/png",
                "jpg" or "jpeg" => "image/jpeg",
                "gif" => "image/gif",
                "bmp" => "image/bmp",
                _ => "application/octet-stream"
            };
            builder.Append($"<Default Extension=\"{extension}\" ContentType=\"{contentType}\"/>");
        }
        builder.Append("<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>");
        builder.Append("<Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/>");
        builder.Append("<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>");
        builder.Append("<Override PartName=\"/docProps/app.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.extended-properties+xml\"/>");
        builder.Append("</Types>");
        return builder.ToString();
    }

    private static string RootRelationships() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>"
        + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/>"
        + "<Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties\" Target=\"docProps/app.xml\"/>"
        + "</Relationships>";

    private static string DocumentRelationships(List<ImagePart> images)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        builder.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        builder.Append("<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
        foreach (var image in images)
        {
            builder.Append($"<Relationship Id=\"{image.RelationId}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"media/{image.FileName}\"/>");
        }
        builder.Append("</Relationships>");
        return builder.ToString();
    }

    private static string StylesXml() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + $"<w:styles xmlns:w=\"{W}\"><w:docDefaults><w:rPrDefault><w:rPr>"
        + "<w:rFonts w:ascii=\"Times New Roman\" w:hAnsi=\"Times New Roman\" w:eastAsia=\"宋体\"/>"
        + "<w:sz w:val=\"21\"/><w:szCs w:val=\"21\"/><w:lang w:val=\"en-US\" w:eastAsia=\"zh-CN\"/>"
        + "</w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after=\"80\" w:line=\"300\" w:lineRule=\"auto\"/></w:pPr></w:pPrDefault></w:docDefaults>"
        + "<w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/><w:qFormat/></w:style>"
        + "</w:styles>";

    private static string CoreProperties(string title) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" "
        + "xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\" "
        + "xmlns:dcmitype=\"http://purl.org/dc/dcmitype/\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">"
        + $"<dc:title>{Escape(title)}</dc:title><dc:creator>云墨研题 CloudmoreEMH</dc:creator>"
        + $"<dcterms:created xsi:type=\"dcterms:W3CDTF\">{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}</dcterms:created>"
        + $"<dcterms:modified xsi:type=\"dcterms:W3CDTF\">{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}</dcterms:modified>"
        + "</cp:coreProperties>";

    private static string AppProperties() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Properties xmlns=\"http://schemas.openxmlformats.org/officeDocument/2006/extended-properties\" "
        + "xmlns:vt=\"http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes\">"
        + "<Application>云墨研题 CloudmoreEMH</Application><DocSecurity>0</DocSecurity><ScaleCrop>false</ScaleCrop>"
        + "<Company>Cloudmore Studio</Company><AppVersion>1.0</AppVersion></Properties>";

    private static void WriteEntry(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string Escape(string? text) => SecurityElement.Escape(text ?? "") ?? "";

    private sealed class ImagePart
    {
        public string SourcePath { get; init; } = "";
        public byte[] Bytes { get; init; } = [];
        public string Extension { get; init; } = "png";
        public string FileName { get; init; } = "";
        public string RelationId { get; init; } = "";
        public int ImageNumber { get; init; }
        public int WidthPx { get; init; }
        public int HeightPx { get; init; }
    }
}
