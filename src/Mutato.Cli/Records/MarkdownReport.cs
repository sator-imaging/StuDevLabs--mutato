using System.Globalization;
using System.Text;
using Mutato.Cli.Model;
using Mutato.Cli.Presentation;
using Mutato.Cli.Verdicts;

namespace Mutato.Cli.Records;

/// <summary>Renders the Markdown mutation summary for the GitHub Actions job summary.</summary>
/// <remarks>
/// <para>
/// The report starts with <c>## Mutato Test Results</c>, followed by the measured score and
/// assembly name in <c>### Score: {score}% — {dll name}</c>. If the score cannot be measured,
/// it displays <c>not measured</c>. The results table reports killed, survived, no-cover,
/// unverified, and pending counts; killed mutants are represented by the check-mark column.
/// </para>
/// <para>
/// Per-file statistics are included as one collapsible section with File, Score, killed,
/// survived, no-cover, and Mutants columns. The File header is left-aligned. Killed is
/// represented by a check mark, and survived by a cross and the <c>Survived</c> label.
/// Individual surviving-mutant and unverified-mutant details are not included.
/// </para>
/// <para>
/// The complete report is limited to GitHub Actions' 1 MiB step-summary size limit.
/// <see cref="Render"/> includes the existing summary's UTF-8 byte count when checking the
/// limit. If the per-file section would exceed it, the entire section is omitted and a
/// blank-line-separated <c>&gt; [!NOTE]</c> notice explains why, provided the notice fits.
/// If even the main summary and notice do not fit, no content is returned.
/// </para>
/// </remarks>
internal static class MarkdownReport
{
    public const int MaxStepSummaryBytes = 1024 * 1024;
    public const string FileStatsOmittedMessage =
        "Per-file statistics are omitted because adding them would exceed GitHub Actions' 1 MiB step summary size limit.";

    public static (string Content, bool FileStatsSkipped) Render(
        RunOutcome outcome, RunSummary summary, string title, long existingSummaryBytes)
    {
        var sb = new StringBuilder();
        var (score, measured) = SummaryRenderer.MeasuredScore(summary);
        sb.AppendLine("## Mutato Test Results");
        sb.AppendLine();
        sb.AppendLine(
            $"### Score: {(measured ? $"{score.ToString("F1", CultureInfo.InvariantCulture)}%" : "not measured")} — {Escape(title)}");
        if (summary.Aborted)
        {
            sb.AppendLine("**Run:** Aborted; results are partial.");
        }

        sb.AppendLine();
        sb.AppendLine("| ✅ | ❌ Survived | No Cover | Unverified | Pending |");
        sb.AppendLine("| ---: | ---: | ---: | ---: | ---: |");
        sb.AppendLine(
            $"| {summary.Killed} | {summary.Survived} | {summary.NoCoverage} | {summary.Unverified} | {outcome.Pending} |");

        string summaryContent = sb.ToString();
        string fileStats = FileStats(outcome);
        string sizeNote = $"{Environment.NewLine}> [!NOTE]{Environment.NewLine}> {FileStatsOmittedMessage}{Environment.NewLine}";
        int summaryBytes = Encoding.UTF8.GetByteCount(summaryContent);
        int fileStatsBytes = Encoding.UTF8.GetByteCount(fileStats);
        int sizeNoteBytes = Encoding.UTF8.GetByteCount(sizeNote);
        if (existingSummaryBytes + summaryBytes + fileStatsBytes <= MaxStepSummaryBytes)
        {
            return (summaryContent + fileStats, false);
        }

        return existingSummaryBytes + summaryBytes + sizeNoteBytes <= MaxStepSummaryBytes
            ? (summaryContent + sizeNote, true)
            : ("", true);
    }

    private static string FileStats(RunOutcome outcome)
    {
        var rows = outcome.Catalog
            .Where(m => !m.IsData && m.Source is not null
                && !(outcome.StatusOf(m) == MutantStatus.Survived && outcome.FirstTouchLeftWarm.Contains(m.Id)))
            .GroupBy(m => m.Source!.File)
            .Select(g =>
            {
                int killed = g.Count(m => outcome.StatusOf(m) == MutantStatus.Killed);
                int survived = g.Count(m => outcome.StatusOf(m) == MutantStatus.Survived);
                int noCoverage = g.Count(m => outcome.StatusOf(m) == MutantStatus.NoCoverage);
                int mutants = killed + survived + noCoverage;
                return (File: g.Key, Killed: killed, Survived: survived, NoCoverage: noCoverage, Mutants: mutants,
                    Score: mutants == 0 ? 0 : 100.0 * killed / mutants);
            })
            .Where(row => row.Mutants > 0)
            .OrderByDescending(row => row.Survived)
            .ThenBy(row => row.File, StringComparer.Ordinal)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine("<details>");
        sb.AppendLine("<summary>Per-file statistics</summary>");
        sb.AppendLine();
        sb.AppendLine("| File | Score | ✅ | ❌ Survived | No Cover | Mutants |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in rows)
        {
            string file = Path.GetRelativePath(Directory.GetCurrentDirectory(), row.File);
            sb.AppendLine(
                $"| {Escape(file)} | {row.Score.ToString("F1", CultureInfo.InvariantCulture)}% | {row.Killed} | {row.Survived} | {row.NoCoverage} | {row.Mutants} |");
        }
        sb.AppendLine("</details>");
        return sb.ToString();
    }

    private static string Escape(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("|", "&#124;", StringComparison.Ordinal)
        .Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);
}
