#nullable enable
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Hrms.Services.Interface;
using UglyToad.PdfPig;

namespace Hrms.Services.Implementation.Recruitment;

/// <summary>Extracts plain text from PDF, DOCX, and legacy DOC resumes.</summary>
public sealed class DocumentResumeTextExtractor(ILogger<DocumentResumeTextExtractor> logger) : IResumeTextExtractor
{
    public bool IsAvailable => true;

    public async Task<string?> ExtractAsync(Stream content, string fileName, CancellationToken cancellationToken)
    {
        if (content is null) return null;
        var extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        try
        {
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            if (buffer.Length == 0) return null;
            buffer.Position = 0;

            var text = extension switch
            {
                ".pdf" => ExtractPdf(buffer),
                ".docx" => ExtractDocx(buffer),
                ".doc" => ExtractLegacyDoc(buffer.ToArray()),
                _ => null
            };
            return string.IsNullOrWhiteSpace(text) ? null : NormalizeWhitespace(text);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Resume text extraction failed for extension {Extension}", extension);
            return null;
        }
    }

    static string? ExtractPdf(MemoryStream stream)
    {
        // PdfPig applies each font's ToUnicode map, so glyph-encoded text (common in
        // Word/Google Docs/Canva exports) comes out as readable characters.
        // Encrypted or password-protected PDFs throw and are handled by the caller.
        stream.Position = 0;
        using var document = PdfDocument.Open(stream);

        var sb = new StringBuilder();
        foreach (var page in document.GetPages())
        {
            // Rebuild visual lines from word positions so the line-based parser sees one row per line.
            var words = page.GetWords().ToList();
            var lines = new List<(double Baseline, double Height, List<UglyToad.PdfPig.Content.Word> Words)>();
            foreach (var word in words.OrderByDescending(w => w.BoundingBox.Top).ThenBy(w => w.BoundingBox.Left))
            {
                var box = word.BoundingBox;
                var height = Math.Max(box.Top - box.Bottom, 1);
                var line = lines.FirstOrDefault(l => Math.Abs(l.Baseline - box.Bottom) < Math.Max(2, l.Height * 0.5));
                if (line.Words is null)
                {
                    lines.Add((box.Bottom, height, [word]));
                }
                else
                {
                    line.Words.Add(word);
                }
            }

            foreach (var line in lines.OrderByDescending(l => l.Baseline))
            {
                var text = string.Join(' ', line.Words.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text));
                if (!string.IsNullOrWhiteSpace(text)) sb.AppendLine(text);
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    static string? ExtractDocx(MemoryStream stream)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var sb = new StringBuilder();
        var entries = archive.Entries
            .Where(entry =>
                entry.FullName.Equals("word/document.xml", StringComparison.OrdinalIgnoreCase)
                || entry.FullName.StartsWith("word/header", StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => entry.FullName.StartsWith("word/header", StringComparison.OrdinalIgnoreCase) ? 0 : 1);

        foreach (var entry in entries)
        {
            using var entryStream = entry.Open();
            var doc = XDocument.Load(entryStream);
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            foreach (var paragraph in doc.Descendants(w + "p"))
            {
                var line = new StringBuilder();
                foreach (var node in paragraph.Descendants())
                {
                    if (node.Name == w + "t") line.Append(node.Value);
                    else if (node.Name == w + "tab") line.Append(' ');
                    else if (node.Name == w + "br") line.AppendLine();
                }
                var trimmed = line.ToString().Trim();
                if (trimmed.Length > 0) sb.AppendLine(trimmed);
            }
        }
        return sb.ToString();
    }

    static string? ExtractLegacyDoc(byte[] bytes)
    {
        // Best-effort printable text run scan for legacy binary .doc files.
        var sb = new StringBuilder();
        var current = new StringBuilder();
        foreach (var b in bytes)
        {
            if (b is >= 32 and <= 126 || b is 9 or 10 or 13)
            {
                current.Append((char)b);
            }
            else
            {
                if (current.Length >= 4)
                {
                    var run = current.ToString().Trim();
                    if (run.Length >= 4 && run.Any(char.IsLetter))
                        sb.AppendLine(run);
                }
                current.Clear();
            }
        }
        if (current.Length >= 4) sb.AppendLine(current.ToString().Trim());
        return sb.ToString();
    }

    static string NormalizeWhitespace(string raw)
    {
        var lines = raw
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Select(line => string.Join(' ', line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries)))
            .Where(line => line.Length > 0);
        return string.Join('\n', lines);
    }
}
