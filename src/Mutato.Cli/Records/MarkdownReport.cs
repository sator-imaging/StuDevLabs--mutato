using System.Globalization;
using System.Text;
using Mutato.Cli.Model;
using Mutato.Cli.Presentation;
using Mutato.Cli.Verdicts;

namespace Mutato.Cli.Records;

internal static class MarkdownReport
{
    public static string Render(RunOutcome outcome, RunSummary summary, string title)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Mutation Report: {Escape(title)}");
        sb.AppendLine();
        var (score, measured) = SummaryRenderer.MeasuredScore(summary);
        sb.AppendLine(
            $"Score: **{(measured ? $"{score.ToString("F1", CultureInfo.InvariantCulture)}%" : "not measured")}**");
        if (summary.Aborted)
        {
            sb.AppendLine("**Run:** Aborted; results are partial.");
        }

        sb.AppendLine();
        sb.AppendLine("| Killed | Survived | No Cover | Unverified | Pending |");
        sb.AppendLine("| ---: | ---: | ---: | ---: | ---: |");
        sb.AppendLine(
            $"| {summary.Killed} | {summary.Survived} | {summary.NoCoverage} | {summary.Unverified} | {outcome.Pending} |");

        AppendFileStats(sb, outcome);

        return sb.ToString();
    }

    private static void AppendFileStats(StringBuilder sb, RunOutcome outcome)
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

        sb.AppendLine();
        sb.AppendLine("<details>");
        sb.AppendLine("<summary>Per-file statistics</summary>");
        sb.AppendLine();
        sb.AppendLine("| File | Score | Killed | Survived | No Cover | Mutants |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in rows)
        {
            string file = Path.GetRelativePath(Directory.GetCurrentDirectory(), row.File);
            sb.AppendLine(
                $"| {Escape(file)} | {row.Score.ToString("F1", CultureInfo.InvariantCulture)}% | {row.Killed} | {row.Survived} | {row.NoCoverage} | {row.Mutants} |");
        }
        sb.AppendLine("</details>");
    }

    private static string Escape(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("|", "&#124;", StringComparison.Ordinal)
        .Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);
}
