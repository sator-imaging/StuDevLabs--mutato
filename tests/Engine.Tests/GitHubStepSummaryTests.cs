namespace Engine.Tests;

[NotInParallel("fixture-copy:GitHubStepSummary")]
public class GitHubStepSummaryTests
{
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
        await Assert.That(markdown).Contains("# Mutation report: KnownVerdicts");
        await Assert.That(markdown).Contains("**Score:**");
        await Assert.That(markdown).Contains("| Killed | Survived | No coverage | Unverified | Pending |");
        await Assert.That(markdown).Contains("## Surviving mutants");
        await Assert.That(markdown).Contains("| #");
        await Assert.That(r.ExitCode).IsEqualTo(0);
    }
}
