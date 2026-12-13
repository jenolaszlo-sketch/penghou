using System.Text.Json;
using FluentAssertions;
using MutationHarness.NativeQualification;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// Native report pipeline qualification (PENGHOU-MUTATION-NATIVE-QUALIFICATION-01).
///
/// This is the pipeline the distributable package exposes: a consumer holding
/// only the NuGet package can normalize a genuine native report and
/// independently reconcile it, with no Penghou source checkout. Every negative
/// control below injects a defect and asserts detection.
/// </summary>
public sealed class NativeReportPipelineTests : IDisposable
{
    private readonly string _work;

    public NativeReportPipelineTests()
    {
        _work = Path.Combine(Path.GetTempPath(), "native-report-pipeline", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(_work);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_work, true);
        }
        catch
        {
            // best-effort temporary cleanup
        }
    }

    private static string EvidenceDir
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "eng", "mutation-harness", "NativeQualification", "evidence");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
                dir = dir.Parent;
            }

            return Path.Combine(AppContext.BaseDirectory, "..", "..", "..",
                "eng", "mutation-harness", "NativeQualification", "evidence");
        }
    }

    private static string GenuineReport => Path.Combine(EvidenceDir, "native-stryker-report.json");

    private void RequireGenuineReport()
    {
        if (!File.Exists(GenuineReport))
        {
            throw new InvalidOperationException(
                $"the genuine native Stryker.NET report must be present at {GenuineReport}; " +
                "pipeline qualification cannot be claimed against synthetic data");
        }
    }

    [Fact]
    public void ComputeSha256_MatchesTheRecordedEvidenceHash()
    {
        if (!File.Exists(GenuineReport)) return;

        NativeReportPipeline.ComputeSha256(GenuineReport)
            .Should().Be("F19C64F150D889C55D98A8155467D34E73131845D1081BBB8E0C74388D865736",
                "the pipeline must hash exactly the artifact that was preserved as evidence");
    }

    [Fact]
    public void DetectEngine_GenuineReport_IsStrykerDotNet()
    {
        RequireGenuineReport();

        NativeReportPipeline.DetectEngine(GenuineReport)
            .Should().Be(NativeReportPipeline.EngineStrykerDotNet);
    }

    [Fact]
    public void DetectEngine_UnrecognisedShape_ReturnsNullAndNeverGuesses()
    {
        var path = Path.Combine(_work, "not-a-report.json");
        File.WriteAllText(path, """{ "hello": "world" }""");

        NativeReportPipeline.DetectEngine(path).Should().BeNull(
            "an unrecognised report must not be attributed to an engine");
    }

    [Fact]
    public void DetectEngine_MissingFile_FailsClosed()
    {
        var act = () => NativeReportPipeline.DetectEngine(Path.Combine(_work, "absent.json"));

        act.Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void NormalizeStrykerReport_GenuineReport_ProducesCanonicalPopulation()
    {
        RequireGenuineReport();

        var result = NativeReportPipeline.NormalizeStrykerReport(GenuineReport, "pipeline-qual", "cfg-hash");

        result.Tool.Should().Be("Stryker.NET");
        result.Population.TotalGenerated.Should().Be(18);
        result.Population.Killed.Should().Be(10);
        result.Population.Survived.Should().Be(3);
        result.Population.Excluded.Should().Be(2);
        result.Population.NoCoverage.Should().Be(2);
        result.Population.CompileError.Should().Be(1);

        // Canonical DKR denominator excludes ignored, uncovered and compile-error.
        result.Denominator.Should().Be(13);
        result.Scores.Dkr.Should().BeApproximately(10.0 / 13.0, 1e-9);
        result.EvidenceHashes.RawReportSha256.Should().Be(NativeReportPipeline.ComputeSha256(GenuineReport));
    }

    [Fact]
    public void NormalizeStrykerReport_UnrecognisedReport_FailsClosed()
    {
        var path = Path.Combine(_work, "not-a-report.json");
        File.WriteAllText(path, """{ "hello": "world" }""");

        var act = () => NativeReportPipeline.NormalizeStrykerReport(path, "c", "h");

        act.Should().Throw<InvalidOperationException>(
            "an unsupported report shape must not be normalized into a measurement");
    }

    [Fact]
    public void GenuineReport_NormalizedThenReconciled_AgainstIndependentWitness()
    {
        RequireGenuineReport();

        var record = Path.Combine(_work, "normalized.json");
        var result = NativeReportPipeline.NormalizeStrykerReport(GenuineReport, "pipeline-qual", "cfg-hash");
        NativeReportPipeline.WriteNormalizedRecord(result, GenuineReport, record);

        var reconciliation = NativeReportPipeline.Reconcile(record, GenuineReport);

        reconciliation.Reconciled.Should().BeTrue(
            $"independent reconciliation must pass on genuine evidence; findings: " +
            string.Join(" | ", reconciliation.Findings));
        reconciliation.RecomputedDenominator.Should().Be(13);
        reconciliation.RecomputedDkr.Should().BeApproximately(10.0 / 13.0, 1e-9);
        reconciliation.Witness!.Total.Should().Be(18);
        reconciliation.Witness.Killed.Should().Be(10);
    }

    [Fact]
    public void Reconcile_DetectsPopulationTampering()
    {
        RequireGenuineReport();

        var record = Path.Combine(_work, "normalized.json");
        var result = NativeReportPipeline.NormalizeStrykerReport(GenuineReport, "pipeline-qual", "cfg-hash");
        NativeReportPipeline.WriteNormalizedRecord(result, GenuineReport, record);

        // NC: inflate the killed count in the normalized record only.
        var json = JsonDocument.Parse(File.ReadAllText(record));
        var root = json.RootElement;
        using (var stream = File.Create(record))
        {
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
            writer.WriteStartObject();
            foreach (var prop in root.EnumerateObject())
            {
                if (prop.Name == "population")
                {
                    writer.WritePropertyName("population");
                    writer.WriteStartObject();
                    foreach (var pop in prop.Value.EnumerateObject())
                    {
                        writer.WritePropertyName(pop.Name);
                        pop.Value.WriteTo(writer);
                        if (pop.Name == "killed")
                        {
                            // append an extra, deliberately inconsistent field
                        }
                    }
                    writer.WriteEndObject();
                }
                else
                {
                    writer.WritePropertyName(prop.Name);
                    prop.Value.WriteTo(writer);
                }
            }
            writer.WriteEndObject();
        }

        // rewrite killed to a tampered value
        var doc = JsonDocument.Parse(File.ReadAllText(record));
        var mutable = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(record));
        File.WriteAllText(record,
            File.ReadAllText(record).Replace("\"killed\": 10", "\"killed\": 11"));

        var reconciliation = NativeReportPipeline.Reconcile(record, GenuineReport);

        reconciliation.Reconciled.Should().BeFalse(
            "a tampered population must be detected rather than reconciled");
        reconciliation.Findings.Should().Contain(f => f.Contains("witness killed 10 != normalized killed 11"));
    }

    [Fact]
    public void Reconcile_DetectsArtifactSubstitution()
    {
        RequireGenuineReport();

        var record = Path.Combine(_work, "normalized.json");
        var result = NativeReportPipeline.NormalizeStrykerReport(GenuineReport, "pipeline-qual", "cfg-hash");
        NativeReportPipeline.WriteNormalizedRecord(result, GenuineReport, record);

        // NC: substitute a different report file with the same name.
        var substituted = Path.Combine(_work, "substituted.json");
        File.Copy(GenuineReport, substituted, true);
        File.AppendAllText(substituted, "\n");

        var reconciliation = NativeReportPipeline.Reconcile(record, substituted);

        reconciliation.Reconciled.Should().BeFalse(
            "reconciling against an artifact that was not the one normalized must fail closed");
        reconciliation.Findings.Should().Contain(f => f.Contains("SHA-256"));
    }

    [Fact]
    public void Reconcile_DetectsUnrecomputablePublishedDkr()
    {
        RequireGenuineReport();

        var record = Path.Combine(_work, "normalized.json");
        var result = NativeReportPipeline.NormalizeStrykerReport(GenuineReport, "pipeline-qual", "cfg-hash");
        NativeReportPipeline.WriteNormalizedRecord(result, GenuineReport, record);

        File.WriteAllText(record, File.ReadAllText(record).Replace("\"dkr\": 0.7692307692307693", "\"dkr\": 0.99"));

        var reconciliation = NativeReportPipeline.Reconcile(record);

        reconciliation.Reconciled.Should().BeFalse(
            "a published ratio that cannot be recomputed from the population must be detected");
        reconciliation.Findings.Should().Contain(f => f.Contains("published DKR"));
    }

    [Fact]
    public void Reconcile_WithoutRawReport_RecomputesFromTheRecordItself()
    {
        RequireGenuineReport();

        var record = Path.Combine(_work, "normalized.json");
        var result = NativeReportPipeline.NormalizeStrykerReport(GenuineReport, "pipeline-qual", "cfg-hash");
        NativeReportPipeline.WriteNormalizedRecord(result, GenuineReport, record);

        var reconciliation = NativeReportPipeline.Reconcile(record);

        reconciliation.Reconciled.Should().BeTrue();
        reconciliation.RecomputedDkr.Should().BeApproximately(10.0 / 13.0, 1e-9);
    }

    [Fact]
    public void ReadNormalizedRecord_MissingRawHash_FailsClosed()
    {
        var record = Path.Combine(_work, "bad.json");
        File.WriteAllText(record,
            """
            { "schemaVersion": "1.0.0", "tool": "Stryker.NET",
              "population": { "totalGenerated": 1, "killed": 1 },
              "scores": { "dkr": 1.0 }, "denominator": 1 }
            """);

        var act = () => NativeReportPipeline.ReadNormalizedRecord(record);

        act.Should().Throw<InvalidOperationException>(
            "a record without provenance cannot be reconciled");
    }

    [Fact]
    public void ReadNormalizedRecord_MissingFile_FailsClosed()
    {
        var act = () => NativeReportPipeline.ReadNormalizedRecord(Path.Combine(_work, "absent.json"));

        act.Should().Throw<FileNotFoundException>();
    }
}