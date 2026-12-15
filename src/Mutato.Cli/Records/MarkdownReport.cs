using System.Globalization;
using System.Net;
using System.Text;
using Mutato.Cli.Model;
using Mutato.Cli.Presentation;
using Mutato.Cli.Verdicts;

namespace Mutato.Cli.Records;

// When a run has `GITHUB_STEP_SUMMARY` set (as it is in GitHub Actions), mutato appends
// a Markdown summary with the score, verdict counts and a collapsible per-file score table
// to that file. If the summary would exceed GitHub Actions' 1 MiB step limit, the per-file
// table is omitted with a size-limit message.
internal static class MarkdownReport
{
    public const int MaxStepSummaryBytes = 1024 * 1024;
    public const string FileStatsOmittedMessage =
        "Per-file statistics are omitted because adding them would exceed GitHub Actions' 1 MiB step summary size limit.";

    public static (string Content, bool FileStatsSkipped) Render(
        RunOutcome outcome, RunSummary summary, string title, long existingSummaryBytes,
        Func<Mutant, string>? targetOf = null)
    {
        var sb = new StringBuilder();
        var (totalScore, totalMeasured) = SummaryRenderer.MeasuredScore(summary);
        sb.AppendLine(
            $"## Mutato Test Results: {(totalMeasured ? $"{totalScore.ToString("F1", CultureInfo.InvariantCulture)}%" : "not measured")}");

        var summaryOnly = new StringBuilder(sb.ToString());
        var targets = targetOf is null
            ? [(Title: title, Catalog: outcome.Catalog)]
            : outcome.Catalog.GroupBy(targetOf)
                .Select(g => (Title: g.Key, Catalog: (IReadOnlyList<Mutant>)g.ToList()))
                .ToList();
        foreach (var target in targets)
        {
            var targetOutcome = RunOutcome.From(target.Catalog, outcome.Verdicts, outcome.FirstTouchLeftWarm);
            var targetSummary = summary with
            {
                Killed = targetOutcome.Killed,
                Survived = targetOutcome.Survived,
                NoCoverage = targetOutcome.NoCoverage,
                Unverified = targetOutcome.Unverified,
            };
            var targetSummaryContent = new StringBuilder();
            AppendTargetSummary(targetSummaryContent, targetOutcome, targetSummary, target.Title);
            string targetStats = FileStats(targetOutcome);
            summaryOnly.Append(targetSummaryContent);
            sb.Append(targetSummaryContent).Append(targetStats);
        }

        string summaryContent = summaryOnly.ToString();
        string completeContent = sb.ToString();
        string sizeNote = $"{Environment.NewLine}> [!NOTE]{Environment.NewLine}> {FileStatsOmittedMessage}{Environment.NewLine}";
        int summaryBytes = Encoding.UTF8.GetByteCount(summaryContent);
        int completeBytes = Encoding.UTF8.GetByteCount(completeContent);
        int sizeNoteBytes = Encoding.UTF8.GetByteCount(sizeNote);
        if (existingSummaryBytes + completeBytes <= MaxStepSummaryBytes)
        {
            return (completeContent, false);
        }

        return existingSummaryBytes + summaryBytes + sizeNoteBytes <= MaxStepSummaryBytes
            ? (summaryContent + sizeNote, true)
            : ("", true);
    }

    private static void AppendTargetSummary(StringBuilder sb, RunOutcome outcome, RunSummary summary, string title)
    {
        var (score, measured) = SummaryRenderer.MeasuredScore(summary);
        sb.AppendLine();
        sb.AppendLine(
            $"### Score: {(measured ? $"{score.ToString("F1", CultureInfo.InvariantCulture)}%" : "not measured")} — {WebUtility.HtmlEncode(title)}");
        if (summary.Aborted)
        {
            sb.AppendLine("**Run:** Aborted; results are partial.");
        }

        sb.AppendLine();
        sb.AppendLine("| ✅ | ❌ Survived | No Cover | Unverified | Pending |");
        sb.AppendLine("| ---: | ---: | ---: | ---: | ---: |");
        sb.AppendLine(
            $"| {summary.Killed} | {summary.Survived} | {summary.NoCoverage} | {summary.Unverified} | {outcome.Pending} |");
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
            file = WebUtility.HtmlEncode(file)
                .Replace("|", "&#124;", StringComparison.Ordinal)
                .Replace("\r", " ", StringComparison.Ordinal)
                .Replace("\n", " ", StringComparison.Ordinal);
            sb.AppendLine(
                $"| {file} | {row.Score.ToString("F1", CultureInfo.InvariantCulture)}% | {row.Killed} | {row.Survived} | {row.NoCoverage} | {row.Mutants} |");
        }
        sb.AppendLine("</details>");
        return sb.ToString();
    }
}
