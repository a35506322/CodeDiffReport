using System.Diagnostics;
using CodeDiffReport.Models;

namespace CodeDiffReport.Report;

public static class PdfExporter
{
    public static void Export(DiffReport report, string pdfPath)
    {
        var browsers = LocateBrowsers();
        if (browsers.Count == 0)
        {
            throw new InvalidOperationException(
                "找不到 Google Chrome 或 Microsoft Edge。PDF 輸出需要其中一個（用於 headless 渲染）。");
        }

        var tempHtml = Path.Combine(
            Path.GetTempPath(),
            $"gitdiff-report-{Guid.NewGuid():N}.html");
        var tempProfile = Path.Combine(
            Path.GetTempPath(),
            $"gitdiff-profile-{Guid.NewGuid():N}");

        try
        {
            HtmlReportRenderer.Render(report, tempHtml, eagerHighlight: true);

            var pdfFull = Path.GetFullPath(pdfPath);
            var pdfDir = Path.GetDirectoryName(pdfFull);
            if (!string.IsNullOrEmpty(pdfDir) && !Directory.Exists(pdfDir))
            {
                Directory.CreateDirectory(pdfDir);
            }

            if (File.Exists(pdfFull)) File.Delete(pdfFull);

            var fileUri = new Uri(tempHtml).AbsoluteUri;

            var failures = new List<string>();
            foreach (var (label, browserPath) in browsers)
            {
                Console.WriteLine($"      使用 {label}: {browserPath}");
                if (TryRender(browserPath, tempProfile, pdfFull, fileUri, out var error))
                {
                    return;
                }
                failures.Add($"  - {label}: {error}");
            }

            throw new InvalidOperationException(
                "所有瀏覽器都未能產生 PDF：\n" + string.Join("\n", failures) +
                "\n（已知問題：某些版本的 Edge headless --print-to-pdf 會 silently 失敗。建議改用 Chrome。）");
        }
        finally
        {
            try { if (File.Exists(tempHtml)) File.Delete(tempHtml); } catch { }
            try { if (Directory.Exists(tempProfile)) Directory.Delete(tempProfile, recursive: true); } catch { }
        }
    }

    private static bool TryRender(string browserPath, string profileDir, string pdfFull, string fileUri, out string error)
    {
        var psi = new ProcessStartInfo
        {
            FileName = browserPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("--headless");
        psi.ArgumentList.Add("--disable-gpu");
        psi.ArgumentList.Add("--no-sandbox");
        psi.ArgumentList.Add($"--user-data-dir={profileDir}");
        psi.ArgumentList.Add("--virtual-time-budget=10000");
        psi.ArgumentList.Add("--run-all-compositor-stages-before-draw");
        psi.ArgumentList.Add("--no-pdf-header-footer");
        psi.ArgumentList.Add("--print-to-pdf-no-header");
        psi.ArgumentList.Add($"--print-to-pdf={pdfFull}");
        psi.ArgumentList.Add(fileUri);

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null)
            {
                error = "Process.Start 回傳 null";
                return false;
            }

            if (!proc.WaitForExit(120_000))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                error = "渲染逾時（>2 分鐘）";
                return false;
            }

            if (File.Exists(pdfFull) && new FileInfo(pdfFull).Length > 0)
            {
                error = string.Empty;
                return true;
            }

            var stderr = proc.StandardError.ReadToEnd().Trim();
            error = $"exit={proc.ExitCode}, 未產生 PDF。{(stderr.Length > 0 ? stderr : "（無 stderr 輸出）")}";
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static List<(string Label, string Path)> LocateBrowsers()
    {
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pfX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        var ordered = new (string Label, string Path)[]
        {
            ("Chrome",      Path.Combine(pf,         "Google",    "Chrome", "Application", "chrome.exe")),
            ("Chrome",      Path.Combine(pfX86,      "Google",    "Chrome", "Application", "chrome.exe")),
            ("Chrome",      Path.Combine(localAppData, "Google",  "Chrome", "Application", "chrome.exe")),
            ("Edge",        Path.Combine(pfX86,      "Microsoft", "Edge",   "Application", "msedge.exe")),
            ("Edge",        Path.Combine(pf,         "Microsoft", "Edge",   "Application", "msedge.exe")),
        };

        return ordered.Where(c => File.Exists(c.Path)).ToList();
    }
}
