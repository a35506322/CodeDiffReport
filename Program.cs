using System.CommandLine;
using System.Text;
using CodeDiffReport.Git;
using CodeDiffReport.Report;

Console.OutputEncoding = Encoding.UTF8;

var baseArg = new Argument<string>("base")
{
    Description = "起始 git reference (commit SHA / branch / tag)",
};

var targetArg = new Argument<string>("target")
{
    Description = "目標 git reference (commit SHA / branch / tag)",
};

var outputOption = new Option<string?>("--output", "-o")
{
    Description = "輸出路徑。副檔名為 .pdf 會用 headless Edge/Chrome 印 PDF；其他副檔名輸出 HTML。預設 ./gitdiff-report.html",
};

var repoOption = new Option<string?>("--repo", "-r")
{
    Description = "git repository 路徑（預設目前工作目錄）",
};

var openOption = new Option<bool>("--open")
{
    Description = "完成後用預設瀏覽器開啟報告",
};

var rootCommand = new RootCommand("產生 git diff 報告（side-by-side 對照，HTML 或 PDF）")
{
    baseArg,
    targetArg,
    outputOption,
    repoOption,
    openOption,
};

rootCommand.SetAction(parseResult =>
{
    var baseRef = parseResult.GetRequiredValue(baseArg);
    var targetRef = parseResult.GetRequiredValue(targetArg);
    var output = parseResult.GetValue(outputOption);
    var repo = parseResult.GetValue(repoOption);
    var open = parseResult.GetValue(openOption);

    var repoPath = string.IsNullOrWhiteSpace(repo) ? Environment.CurrentDirectory : repo;
    var outputPath = string.IsNullOrWhiteSpace(output)
        ? Path.Combine(Environment.CurrentDirectory, "gitdiff-report.html")
        : Path.GetFullPath(output);

    var isPdf = string.Equals(Path.GetExtension(outputPath), ".pdf", StringComparison.OrdinalIgnoreCase);

    try
    {
        Console.WriteLine($"[1/3] 讀取 git diff: {baseRef} → {targetRef}");
        var report = GitDiffExtractor.Extract(repoPath, baseRef, targetRef);

        var format = isPdf ? "PDF" : "HTML";
        Console.WriteLine($"[2/3] 產生 {format} 報告（{report.Files.Count} 個檔案，+{report.TotalAdded} −{report.TotalDeleted}）");

        if (isPdf)
        {
            PdfExporter.Export(report, outputPath);
        }
        else
        {
            HtmlReportRenderer.Render(report, outputPath);
        }

        var fileInfo = new FileInfo(outputPath);
        Console.WriteLine($"[3/3] 完成: {outputPath} ({fileInfo.Length / 1024.0:F1} KB)");

        if (open)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = outputPath,
                UseShellExecute = true,
            });
        }
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"錯誤: {ex.Message}");
        return 1;
    }
});

return rootCommand.Parse(args).Invoke();
