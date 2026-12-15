namespace Engine.Tests;

[NotInParallel("fixture-copy:GitHubStepSummary")]
public class GitHubStepSummaryTests
{
    private const int StepSummaryMaxBytes = 1024 * 1024;
    private const string FileStatsOmittedMessage =
        "Per-file statistics are omitted because adding them would exceed GitHub Actions' 1 MiB step summary size limit.";

    [Test]
    public async Task Markdown_report_is_appended_to_the_GitHub_step_summary()
    {
        var fx = Harness.CopyFixture("KnownVerdicts", "github-step-summary-fixture");
        var stepSummary = Path.Combine(Harness.ScratchDir("github-step-summary"), "summary.md");
        File.WriteAllText(stepSummary, "Existing job summary.\n\n");

        var r = Harness.MutateIn(fx, new Dictionary<string, string> { ["GITHUB_STEP_SUMMARY"] = stepSummary },
            "--project", Path.Combine(fx, "KnownVerdicts", "KnownVerdicts.csproj"),
            "--test-project", Path.Combine(fx, "KnownVerdicts.Tests", "KnownVerdicts.Tests.csproj"),
            "--no-html",
            "--workers", "2");

        await Assert.That(r.TimedOut).IsFalse().Because("mutato timed out:\n" + r.Merged);
        await Assert.That(File.Exists(stepSummary)).IsTrue().Because("no GitHub step summary:\n" + r.Merged);
        var markdown = File.ReadAllText(stepSummary);
        await Assert.That(markdown).StartsWith("Existing job summary.");
        await Assert.That(markdown).Contains("## Mutato Test Results: 79.1%");
        await Assert.That(markdown).Contains("### Score: 79.1% — KnownVerdicts.dll");
        await Assert.That(markdown).Contains(
            $"| ✅ | ❌ Survived | No Cover | Unverified | Pending |{Environment.NewLine}");
        await Assert.That(markdown).Contains("| File | Score | ✅ | ❌ Survived | No Cover | Mutants |");
        await Assert.That(markdown).Contains("| --- | ---:");
        await Assert.That(markdown).Contains("<details>");
        await Assert.That(markdown).Contains("| KnownVerdicts/Verdicts.cs | 79.1% | 34 | 9 | 0 | 43 |");
        await Assert.That(r.ExitCode).IsEqualTo(0);
    }

    [Test]
    public async Task Markdown_report_separates_multiple_targets()
    {
        var fx = Harness.CopyFixture("TwoTargets", "github-step-summary-two-targets-fixture");
        var stepSummary = Path.Combine(Harness.ScratchDir("github-step-summary-two-targets"), "summary.md");

        var r = Harness.MutateIn(fx, new Dictionary<string, string> { ["GITHUB_STEP_SUMMARY"] = stepSummary },
            "--project", Path.Combine(fx, "Core", "Core.csproj"),
            "--project", Path.Combine(fx, "Extras", "Extras.csproj"),
            "--test-project", Path.Combine(fx, "TwoTargets.Tests", "TwoTargets.Tests.csproj"),
            "--no-html",
            "--workers", "2");

        await Assert.That(r.TimedOut).IsFalse().Because("mutato timed out:\n" + r.Merged);
        var markdown = File.ReadAllText(stepSummary);
        await Assert.That(markdown).Contains("## Mutato Test Results: 71.4%");
        await Assert.That(markdown).Contains("### Score: 50.0% — Core.dll");
        await Assert.That(markdown).Contains("| Core/Calc.cs | 50.0% | 2 | 2 | 0 | 4 |");
        await Assert.That(markdown).Contains("### Score: 100.0% — Extras.dll");
        await Assert.That(markdown).Contains("| Extras/Words.cs | 100.0% | 3 | 0 | 0 | 3 |");
        await Assert.That(markdown.IndexOf("### Score: 50.0% — Core.dll", StringComparison.Ordinal))
            .IsLessThan(markdown.IndexOf("### Score: 100.0% — Extras.dll", StringComparison.Ordinal));
        await Assert.That(r.ExitCode).IsEqualTo(0);
    }

    [Test]
    public async Task Per_file_statistics_are_skipped_when_the_summary_would_exceed_the_size_limit()
    {
        var fx = Harness.CopyFixture("KnownVerdicts", "github-step-summary-size-fixture");
        var stepSummary = Path.Combine(Harness.ScratchDir("github-step-summary-size"), "summary.md");
        File.WriteAllText(stepSummary, new string('x', StepSummaryMaxBytes - 350));

        var r = Harness.MutateIn(fx, new Dictionary<string, string> { ["GITHUB_STEP_SUMMARY"] = stepSummary },
            "--project", Path.Combine(fx, "KnownVerdicts", "KnownVerdicts.csproj"),
            "--test-project", Path.Combine(fx, "KnownVerdicts.Tests", "KnownVerdicts.Tests.csproj"),
            "--no-html",
            "--workers", "2");

        await Assert.That(r.TimedOut).IsFalse().Because("mutato timed out:\n" + r.Merged);
        var markdown = File.ReadAllText(stepSummary);
        await Assert.That(markdown).Contains(
            $"{Environment.NewLine}{Environment.NewLine}> [!NOTE]{Environment.NewLine}> {FileStatsOmittedMessage}");
        await Assert.That(markdown).DoesNotContain("| File | Score | ✅ | ❌ Survived | No Cover | Mutants |");
        await Assert.That(new FileInfo(stepSummary).Length).IsLessThanOrEqualTo(StepSummaryMaxBytes);
        await Assert.That(r.Merged).Contains(FileStatsOmittedMessage);
        await Assert.That(r.ExitCode).IsEqualTo(0);
    }
}
