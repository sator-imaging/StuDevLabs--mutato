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
        sb.AppendLine($"# Mutation report: {Escape(title)}");
        sb.AppendLine();
        var (score, measured) = SummaryRenderer.MeasuredScore(summary);
        sb.AppendLine(
            $"**Score:** {(measured ? $"{score.ToString("F1", CultureInfo.InvariantCulture)}%" : "not measured")}");
        if (summary.Aborted)
        {
            sb.AppendLine("**Run:** Aborted; results are partial.");
        }

        sb.AppendLine();
        sb.AppendLine("| Killed | Survived | No coverage | Unverified | Pending |");
        sb.AppendLine("| ---: | ---: | ---: | ---: | ---: |");
        sb.AppendLine(
            $"| {summary.Killed} | {summary.Survived} | {summary.NoCoverage} | {summary.Unverified} | {outcome.Pending} |");

        AppendMutants(sb, "Surviving mutants", outcome.Survivors);
        AppendMutants(sb, "Unverified mutants (not included in score)", outcome.UnverifiedSurvivors);

        return sb.ToString();
    }

    private static void AppendMutants(StringBuilder sb, string heading, IEnumerable<Mutant> mutants)
    {
        var rows = mutants.OrderBy(m => m.Source?.File, StringComparer.Ordinal)
            .ThenBy(m => m.Source?.StartLine ?? 0)
            .ThenBy(m => m.Id)
            .ToList();
        sb.AppendLine();
        sb.AppendLine($"## {heading}");
        sb.AppendLine();
        if (rows.Count == 0)
        {
            sb.AppendLine("None.");
            return;
        }

        sb.AppendLine("| ID | Location | Operator | Change |");
        sb.AppendLine("| ---: | --- | --- | --- |");
        foreach (var m in rows)
        {
            sb.AppendLine(
                $"| #{m.Id} | {Escape(m.Location)} | {Escape(m.Operator)} | {Escape(m.Symbol)} |");
        }
    }

    private static string Escape(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("|", "&#124;", StringComparison.Ordinal)
        .Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);
}
