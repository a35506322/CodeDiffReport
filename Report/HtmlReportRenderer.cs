using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text;
using CodeDiffReport.Diff;
using CodeDiffReport.Models;
using DiffPlex.DiffBuilder.Model;

namespace CodeDiffReport.Report;

public static class HtmlReportRenderer
{
    public static void Render(DiffReport report, string outputPath, bool eagerHighlight = false)
    {
        using var writer = new StreamWriter(outputPath, append: false, Encoding.UTF8);
        Render(report, writer, eagerHighlight);
    }

    public static void Render(DiffReport report, TextWriter writer, bool eagerHighlight = false)
    {
        var hljsJs = LoadAsset("CodeDiffReport.Assets.highlight.min.js");
        var hljsCss = LoadAsset("CodeDiffReport.Assets.github.min.css");

        writer.Write("<!DOCTYPE html>\n");
        writer.Write("<html lang=\"zh-Hant\">\n<head>\n");
        writer.Write("<meta charset=\"UTF-8\">\n");
        writer.Write("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        writer.Write($"<title>Git Diff: {Esc(report.BaseRef)} → {Esc(report.TargetRef)}</title>\n");
        writer.Write("<style>");
        writer.Write(hljsCss);
        writer.Write("</style>\n");
        writer.Write("<style>");
        writer.Write(BaseCss);
        writer.Write("</style>\n");
        writer.Write("</head>\n<body>\n");

        WriteHeader(writer, report);
        writer.Write("<div class=\"layout\">\n");
        WriteSidebar(writer, report);
        WriteMain(writer, report);
        writer.Write("</div>\n");

        writer.Write("<script>");
        writer.Write(hljsJs);
        writer.Write("</script>\n");
        writer.Write("<script>");
        writer.Write(eagerHighlight ? EagerInitScript : InitScript);
        writer.Write("</script>\n");

        writer.Write("</body>\n</html>\n");
    }

    private static void WriteHeader(TextWriter w, DiffReport report)
    {
        w.Write("<header class=\"report-header\">\n");
        w.Write("  <div class=\"title\">\n");
        w.Write("    <h1>Git Diff Report</h1>\n");
        w.Write($"    <div class=\"refs\"><code>{Esc(report.BaseRef)}</code><span class=\"arrow\">→</span><code>{Esc(report.TargetRef)}</code></div>\n");
        w.Write("  </div>\n");
        w.Write("  <div class=\"meta\">\n");
        w.Write($"    <div><span class=\"meta-label\">Repo</span> {Esc(report.RepoPath)}</div>\n");
        w.Write($"    <div><span class=\"meta-label\">Base</span> <code>{ShortSha(report.BaseCommitSha)}</code> &nbsp; <span class=\"meta-label\">Target</span> <code>{ShortSha(report.TargetCommitSha)}</code></div>\n");
        w.Write($"    <div><span class=\"meta-label\">Generated</span> {Esc(report.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture))}</div>\n");
        w.Write($"    <div class=\"stats\"><strong>{report.Files.Count}</strong> files changed · <span class=\"add\">+{report.TotalAdded}</span> <span class=\"del\">−{report.TotalDeleted}</span></div>\n");
        w.Write("  </div>\n");
        w.Write("</header>\n");
    }

    private static void WriteSidebar(TextWriter w, DiffReport report)
    {
        w.Write("<aside class=\"sidebar\">\n");
        w.Write("  <input type=\"search\" id=\"file-filter\" placeholder=\"搜尋檔案路徑…\" autocomplete=\"off\">\n");
        w.Write("  <ul class=\"file-list\">\n");
        for (int i = 0; i < report.Files.Count; i++)
        {
            var f = report.Files[i];
            w.Write($"    <li data-path=\"{Esc(f.DisplayPath.ToLowerInvariant())}\">\n");
            w.Write($"      <a href=\"#file-{i}\">\n");
            w.Write($"        <span class=\"kind kind-{f.Kind}\" title=\"{f.Kind}\">{KindIcon(f.Kind)}</span>\n");
            w.Write($"        <span class=\"path\">{Esc(f.DisplayPath)}</span>\n");
            w.Write($"        <span class=\"counts\"><span class=\"add\">+{f.LinesAdded}</span> <span class=\"del\">−{f.LinesDeleted}</span></span>\n");
            w.Write("      </a>\n");
            w.Write("    </li>\n");
        }
        w.Write("  </ul>\n");
        w.Write("</aside>\n");
    }

    private static void WriteMain(TextWriter w, DiffReport report)
    {
        w.Write("<main class=\"files\">\n");
        for (int i = 0; i < report.Files.Count; i++)
        {
            var f = report.Files[i];
            WriteFileSection(w, f, i);
        }
        w.Write("</main>\n");
    }

    private static void WriteFileSection(TextWriter w, FileChange f, int idx)
    {
        var lang = DetectLanguage(f.NewPath);
        w.Write($"<section class=\"file\" id=\"file-{idx}\">\n");
        w.Write("  <header class=\"file-header\">\n");
        w.Write($"    <span class=\"kind kind-{f.Kind}\">{KindLabel(f.Kind)}</span>\n");
        w.Write($"    <span class=\"path\">{Esc(f.DisplayPath)}</span>\n");
        w.Write($"    <span class=\"counts\"><span class=\"add\">+{f.LinesAdded}</span> <span class=\"del\">−{f.LinesDeleted}</span></span>\n");
        w.Write("    <button class=\"toggle\" type=\"button\">摺疊</button>\n");
        w.Write("  </header>\n");
        w.Write("  <div class=\"file-body\">\n");

        if (f.IsBinary)
        {
            w.Write("    <div class=\"notice\">Binary 檔案，不顯示內容差異。</div>\n");
        }
        else if (f.Kind == FileChangeKind.Deleted)
        {
            WriteSingleColumn(w, f.OldContent, lang, "deleted", "已刪除");
        }
        else if (f.Kind == FileChangeKind.Added)
        {
            WriteSingleColumn(w, f.NewContent, lang, "added", "新增");
        }
        else if (string.IsNullOrEmpty(f.OldContent) && string.IsNullOrEmpty(f.NewContent))
        {
            w.Write("    <div class=\"notice\">無內容差異（可能僅 metadata 變更）。</div>\n");
        }
        else
        {
            var model = SideBySideBuilder.Build(f.OldContent, f.NewContent);
            WriteDiffTable(w, model, lang);
        }

        w.Write("  </div>\n");
        w.Write("</section>\n");
    }

    private static void WriteSingleColumn(TextWriter w, string? content, string lang, string cls, string label)
    {
        w.Write($"    <div class=\"single-col {cls}\">\n");
        w.Write($"      <div class=\"single-col-label\">{label}</div>\n");
        w.Write("      <table class=\"diff-table single\"><tbody>\n");
        var lines = (content ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == lines.Length - 1 && lines[i].Length == 0) break;
            w.Write("        <tr>");
            w.Write($"<td class=\"ln\">{i + 1}</td>");
            w.Write($"<td class=\"code code-{cls}\"><pre><code class=\"language-{lang}\">{Esc(lines[i])}</code></pre></td>");
            w.Write("</tr>\n");
        }
        w.Write("      </tbody></table>\n");
        w.Write("    </div>\n");
    }

    private static void WriteDiffTable(TextWriter w, SideBySideDiffModel model, string lang)
    {
        w.Write("    <table class=\"diff-table\"><tbody>\n");
        var oldLines = model.OldText.Lines;
        var newLines = model.NewText.Lines;
        int rows = Math.Max(oldLines.Count, newLines.Count);
        for (int i = 0; i < rows; i++)
        {
            var ol = i < oldLines.Count ? oldLines[i] : null;
            var nl = i < newLines.Count ? newLines[i] : null;
            w.Write("      <tr>");
            WriteCell(w, ol, lang, isOld: true);
            WriteCell(w, nl, lang, isOld: false);
            w.Write("</tr>\n");
        }
        w.Write("    </tbody></table>\n");
    }

    private static void WriteCell(TextWriter w, DiffPiece? piece, string lang, bool isOld)
    {
        if (piece is null || piece.Type == ChangeType.Imaginary)
        {
            w.Write("<td class=\"ln\"></td><td class=\"code code-Imaginary\"></td>");
            return;
        }

        string ln = piece.Position?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        string cls = piece.Type.ToString();
        string content = piece.Text ?? string.Empty;
        w.Write($"<td class=\"ln\">{ln}</td>");
        w.Write($"<td class=\"code code-{cls}\"><pre><code class=\"language-{lang}\">{Esc(content)}</code></pre></td>");
    }

    private static string LoadAsset(string logicalName)
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream(logicalName)
            ?? throw new InvalidOperationException($"找不到 embedded resource: {logicalName}");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string Esc(string? text) =>
        text is null ? string.Empty : WebUtility.HtmlEncode(text);

    private static string ShortSha(string sha) =>
        sha.Length > 8 ? sha[..8] : sha;

    private static string KindIcon(FileChangeKind k) => k switch
    {
        FileChangeKind.Added => "A",
        FileChangeKind.Deleted => "D",
        FileChangeKind.Modified => "M",
        FileChangeKind.Renamed => "R",
        FileChangeKind.Copied => "C",
        FileChangeKind.TypeChanged => "T",
        _ => "·",
    };

    private static string KindLabel(FileChangeKind k) => k switch
    {
        FileChangeKind.Added => "新增",
        FileChangeKind.Deleted => "刪除",
        FileChangeKind.Modified => "修改",
        FileChangeKind.Renamed => "改名",
        FileChangeKind.Copied => "複製",
        FileChangeKind.TypeChanged => "型別變更",
        _ => "未變",
    };

    private static string DetectLanguage(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".cs" => "csharp",
        ".js" or ".mjs" or ".cjs" => "javascript",
        ".ts" => "typescript",
        ".jsx" => "javascript",
        ".tsx" => "typescript",
        ".py" => "python",
        ".java" => "java",
        ".kt" or ".kts" => "kotlin",
        ".go" => "go",
        ".rs" => "rust",
        ".rb" => "ruby",
        ".php" => "php",
        ".swift" => "swift",
        ".scala" => "scala",
        ".sh" or ".bash" or ".zsh" => "bash",
        ".ps1" or ".psm1" => "powershell",
        ".sql" => "sql",
        ".html" or ".htm" => "html",
        ".xml" or ".xaml" or ".csproj" or ".props" or ".targets" or ".config" => "xml",
        ".json" => "json",
        ".yaml" or ".yml" => "yaml",
        ".css" => "css",
        ".scss" or ".sass" => "scss",
        ".less" => "less",
        ".md" or ".markdown" => "markdown",
        ".toml" => "toml",
        ".ini" or ".conf" => "ini",
        ".dockerfile" => "dockerfile",
        ".cpp" or ".cc" or ".cxx" or ".hpp" or ".hxx" => "cpp",
        ".c" or ".h" => "c",
        ".vue" => "xml",
        ".razor" or ".cshtml" => "html",
        _ => "plaintext",
    };

    private const string BaseCss = @"
* { box-sizing: border-box; }
body { margin: 0; font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', 'Microsoft JhengHei', Roboto, sans-serif; color: #1f2328; background: #f6f8fa; font-size: 14px; }
code, pre, .mono { font-family: 'SFMono-Regular', 'Consolas', 'Cascadia Code', monospace; font-size: 12px; }

.report-header { padding: 20px 28px; background: #fff; border-bottom: 1px solid #d0d7de; display: flex; justify-content: space-between; flex-wrap: wrap; gap: 16px; position: sticky; top: 0; z-index: 10; }
.report-header h1 { margin: 0 0 6px; font-size: 20px; }
.report-header .refs { display: flex; gap: 8px; align-items: center; }
.report-header .refs code { background: #eaeef2; padding: 3px 8px; border-radius: 4px; }
.report-header .refs .arrow { color: #6a737d; }
.report-header .meta { font-size: 13px; color: #57606a; text-align: right; }
.report-header .meta div { margin: 2px 0; }
.report-header .meta code { background: #eaeef2; padding: 1px 6px; border-radius: 3px; }
.report-header .meta-label { color: #6a737d; font-size: 11px; text-transform: uppercase; letter-spacing: 0.04em; margin-right: 4px; }
.report-header .stats { margin-top: 4px; font-size: 13px; }
.report-header .stats strong { color: #1f2328; }

.layout { display: grid; grid-template-columns: 320px 1fr; gap: 20px; padding: 20px 28px; }

.sidebar { position: sticky; top: 120px; align-self: start; max-height: calc(100vh - 140px); overflow-y: auto; background: #fff; border: 1px solid #d0d7de; border-radius: 8px; padding: 12px; }
.sidebar input[type=search] { width: 100%; padding: 8px 12px; border: 1px solid #d0d7de; border-radius: 6px; font-size: 13px; margin-bottom: 10px; }
.sidebar input[type=search]:focus { outline: none; border-color: #0969da; box-shadow: 0 0 0 3px rgba(9,105,218,0.15); }
.file-list { list-style: none; margin: 0; padding: 0; }
.file-list li { border-radius: 4px; }
.file-list li:hover { background: #f6f8fa; }
.file-list a { display: grid; grid-template-columns: 24px 1fr auto; gap: 6px; align-items: center; padding: 6px 8px; text-decoration: none; color: inherit; font-size: 12.5px; }
.file-list .path { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; direction: rtl; text-align: left; }
.file-list .counts { font-family: monospace; font-size: 11px; }

.kind { display: inline-flex; align-items: center; justify-content: center; width: 18px; height: 18px; border-radius: 3px; font-size: 11px; font-weight: 600; font-family: monospace; flex-shrink: 0; }
.file-header .kind { width: auto; min-width: 36px; height: auto; padding: 3px 8px; font-family: inherit; font-size: 12px; }
.kind-Added { background: #dafbe1; color: #1a7f37; }
.kind-Deleted { background: #ffebe9; color: #cf222e; }
.kind-Modified { background: #ddf4ff; color: #0969da; }
.kind-Renamed { background: #fff8c5; color: #9a6700; }
.kind-Copied { background: #fbefff; color: #8250df; }
.kind-TypeChanged { background: #eaeef2; color: #57606a; }

.add { color: #1a7f37; font-weight: 600; }
.del { color: #cf222e; font-weight: 600; }

.files { display: flex; flex-direction: column; gap: 16px; min-width: 0; }

.file { background: #fff; border: 1px solid #d0d7de; border-radius: 8px; overflow: hidden; }
.file-header { display: flex; align-items: center; gap: 10px; padding: 10px 14px; background: #f6f8fa; border-bottom: 1px solid #d0d7de; font-size: 13px; }
.file-header .path { font-family: monospace; flex: 1; word-break: break-all; }
.file-header .counts { font-family: monospace; }
.file-header .toggle { background: transparent; border: 1px solid #d0d7de; border-radius: 4px; padding: 3px 10px; font-size: 12px; cursor: pointer; color: #57606a; }
.file-header .toggle:hover { background: #fff; color: #1f2328; }
.file.collapsed .file-body { display: none; }
.file.collapsed .file-header .toggle::after { content: '展開'; }
.file.collapsed .file-header .toggle { font-size: 0; }
.file.collapsed .file-header .toggle::after { font-size: 12px; }

.notice { padding: 18px; color: #57606a; text-align: center; background: #fafbfc; }

.diff-table { width: 100%; border-collapse: collapse; table-layout: fixed; }
.diff-table td { vertical-align: top; padding: 0; }
.diff-table td.ln { width: 50px; text-align: right; padding: 0 8px; color: #6a737d; font-family: monospace; font-size: 11px; user-select: none; background: #fafbfc; border-right: 1px solid #eaeef2; }
.diff-table td.code { width: calc(50% - 50px); overflow: hidden; }
.diff-table.single td.code { width: calc(100% - 50px); }
.diff-table td.code pre { margin: 0; padding: 1px 10px; white-space: pre-wrap; word-break: break-all; overflow-wrap: anywhere; }
.diff-table td.code code { background: transparent !important; padding: 0 !important; font-size: 12px; line-height: 1.5; }

.code-Unchanged { background: #fff; }
.code-Inserted, .code-added { background: #e6ffec; }
.code-Inserted code, .code-added code { color: #1a7f37; }
.code-Deleted, .code-deleted { background: #ffebe9; }
.code-Deleted code, .code-deleted code { color: #82071e; }
.code-Modified { background: #fff8c5; }
.code-Imaginary { background: #f6f8fa; }

.single-col-label { padding: 6px 12px; background: #fff8c5; font-size: 12px; color: #57606a; border-bottom: 1px solid #eaeef2; }
.single-col.deleted .single-col-label { background: #ffebe9; color: #82071e; }
.single-col.added .single-col-label { background: #dafbe1; color: #1a7f37; }

@media (max-width: 900px) {
  .layout { grid-template-columns: 1fr; }
  .sidebar { position: static; max-height: 280px; }
  .report-header { flex-direction: column; }
  .report-header .meta { text-align: left; }
}

@media print {
  body { background: #fff; font-size: 11px; }
  code, pre, .mono { font-size: 10px; }
  .report-header { position: static; padding: 12px 16px; border-bottom: 2px solid #d0d7de; page-break-after: avoid; }
  .layout { display: block; padding: 8px; gap: 0; }
  .sidebar { display: none; }
  .files { gap: 16px; }
  .file { border: 1px solid #8c959f; border-radius: 4px; margin-bottom: 4px; page-break-inside: auto; break-inside: auto; box-shadow: 0 1px 0 rgba(0,0,0,0.05); }
  .file-header { border-bottom: 1px solid #8c959f; page-break-after: avoid; page-break-inside: avoid; }
  .file-header .toggle { display: none; }
  .file.collapsed .file-body { display: block !important; }
  .diff-table tr { page-break-inside: avoid; }
  .diff-table td.code pre { white-space: pre-wrap; word-break: break-word; }
  * { -webkit-print-color-adjust: exact !important; print-color-adjust: exact !important; }
}

@page { size: A4 landscape; margin: 10mm; }
";

    private const string InitScript = @"
(function() {
  // Filter sidebar
  var filter = document.getElementById('file-filter');
  if (filter) {
    filter.addEventListener('input', function(e) {
      var q = e.target.value.toLowerCase().trim();
      document.querySelectorAll('.file-list li').forEach(function(li) {
        li.style.display = li.dataset.path.indexOf(q) >= 0 ? '' : 'none';
      });
    });
  }

  // Collapse toggles
  document.querySelectorAll('.file .toggle').forEach(function(btn) {
    btn.addEventListener('click', function() {
      btn.closest('.file').classList.toggle('collapsed');
    });
  });

  // Lazy highlight via IntersectionObserver
  if ('IntersectionObserver' in window && window.hljs) {
    var observer = new IntersectionObserver(function(entries) {
      entries.forEach(function(entry) {
        if (entry.isIntersecting) {
          entry.target.querySelectorAll('pre code:not(.hljs)').forEach(function(el) {
            try { hljs.highlightElement(el); } catch (e) {}
          });
          observer.unobserve(entry.target);
        }
      });
    }, { rootMargin: '300px' });
    document.querySelectorAll('.file').forEach(function(f) { observer.observe(f); });
  } else if (window.hljs) {
    document.querySelectorAll('pre code').forEach(function(el) {
      try { hljs.highlightElement(el); } catch (e) {}
    });
  }
})();
";

    private const string EagerInitScript = @"
(function() {
  // Eager: highlight everything immediately (used for PDF export so headless print sees coloured code).
  if (window.hljs) {
    document.querySelectorAll('pre code').forEach(function(el) {
      try { hljs.highlightElement(el); } catch (e) {}
    });
  }
})();
";
}
