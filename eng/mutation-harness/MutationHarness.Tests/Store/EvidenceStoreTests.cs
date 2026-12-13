using FluentAssertions;
using MutationHarness.Normalizer;
using MutationHarness.Store;
using Xunit;

namespace MutationHarness.Tests.Store;

public class EvidenceStoreTests
{
    [Fact]
    public async Task StoreAsync_ValidArtifacts_StoresSuccessfully()
    {
        var store = new EvidenceStore();
        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-evidence-test-" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            // Create a mock normalized result with artifacts
            var artifactsDir = Path.Combine(tempDir, "artifacts");
            Directory.CreateDirectory(artifactsDir);

            var rawReport = Path.Combine(artifactsDir, "mutation-report.json");
            File.WriteAllText(rawReport, "{\"mutationScore\": 75.0, \"killed\": 75, \"survived\": 25}");

            var htmlReport = Path.Combine(artifactsDir, "mutation-report.html");
            File.WriteAllText(htmlReport, "<html><body>Report</body></html>");

            var markdownReport = Path.Combine(artifactsDir, "mutation-report.md");
            File.WriteAllText(markdownReport, "# Mutation Report\n\n75% killed");

            var testResults = Path.Combine(artifactsDir, "test-results.trx");
            File.WriteAllText(testResults, "<?xml version=\"1.0\"?><TestRun></TestRun>");

            var coverageReport = Path.Combine(artifactsDir, "coverage.cobertura.xml");
            File.WriteAllText(coverageReport, "<?xml version=\"1.0\"?><coverage></coverage>");

            var checkpoint = Path.Combine(artifactsDir, "checkpoint.json");
            File.WriteAllText(checkpoint, "{\"campaignId\": \"MUT-TEST-001\", \"state\": {}}");

            var result = new NormalizedMutationResult
            {
                CampaignId = "MUT-TEST-001",
                Tool = "Stryker.NET",
                ToolVersion = "4.2.0",
                Population = new Population
                {
                    TotalGenerated = 100,
                    Killed = 75,
                    Survived = 25
                },
                Scores = new CanonicalScores { Dkr = 0.75 },
                Denominator = 100,
                NativeScore = 75.0,
                NativeScoreFormula = "Stryker.NET: Killed / TotalMutants",
                UnresolvedCount = 0,
                Artifacts = new MutationArtifacts
                {
                    RawReportPath = rawReport,
                    HtmlReportPath = htmlReport,
                    MarkdownReportPath = markdownReport,
                    TestResultsPath = testResults,
                    CoverageReportPath = coverageReport,
                    CheckpointPath = checkpoint
                },
                ConfigurationIdentity = "sha256:abc123"
            };

            var manifest = await store.StoreAsync("MUT-TEST-001", "TEST", result, tempDir);

            manifest.CampaignId.Should().Be("MUT-TEST-001");
            manifest.ProjectId.Should().Be("TEST");
            manifest.Artifacts.Count.Should().Be(7); // 6 artifacts + normalized result
            manifest.ManifestSha256.Should().NotBeNullOrEmpty();
            manifest.ManifestSha256.Length.Should().Be(64);

            // Verify files exist
            var evidenceDir = Path.Combine(tempDir, "mutation-evidence", "MUT-TEST-001");
            File.Exists(Path.Combine(evidenceDir, "mutation-report.json")).Should().BeTrue();
            File.Exists(Path.Combine(evidenceDir, "mutation-report.html")).Should().BeTrue();
            File.Exists(Path.Combine(evidenceDir, "mutation-report.md")).Should().BeTrue();
            File.Exists(Path.Combine(evidenceDir, "test-results.trx")).Should().BeTrue();
            File.Exists(Path.Combine(evidenceDir, "coverage.cobertura.xml")).Should().BeTrue();
            File.Exists(Path.Combine(evidenceDir, "normalized-result.json")).Should().BeTrue();
            File.Exists(Path.Combine(evidenceDir, "evidence-manifest.json")).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task VerifyManifest_ValidManifest_ReturnsTrue()
    {
        var store = new EvidenceStore();
        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-evidence-test-" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            var artifactsDir = Path.Combine(tempDir, "artifacts");
            Directory.CreateDirectory(artifactsDir);

            var rawReport = Path.Combine(artifactsDir, "mutation-report.json");
            File.WriteAllText(rawReport, "{\"mutationScore\": 75.0}");

            var result = new NormalizedMutationResult
            {
                CampaignId = "MUT-TEST-001",
                Tool = "Stryker.NET",
                ToolVersion = "4.2.0",
                Population = new Population { TotalGenerated = 100, Killed = 75, Survived = 25 },
                Scores = new CanonicalScores { Dkr = 0.75 },
                Denominator = 100,
                NativeScore = 75.0,
                NativeScoreFormula = "test",
                Artifacts = new MutationArtifacts { RawReportPath = rawReport }
            };

            var manifest = await store.StoreAsync("MUT-TEST-001", "TEST", result, tempDir);

            var manifestPath = Path.Combine(tempDir, "mutation-evidence", "MUT-TEST-001", "evidence-manifest.json");
            var verified = await store.VerifyManifestAsync(manifestPath);

            verified.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task VerifyManifest_TamperedManifest_ReturnsFalse()
    {
        var store = new EvidenceStore();
        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-evidence-test-" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            var artifactsDir = Path.Combine(tempDir, "artifacts");
            Directory.CreateDirectory(artifactsDir);

            var rawReport = Path.Combine(artifactsDir, "mutation-report.json");
            File.WriteAllText(rawReport, "{\"mutationScore\": 75.0}");

            var result = new NormalizedMutationResult
            {
                CampaignId = "MUT-TEST-001",
                Tool = "Stryker.NET",
                ToolVersion = "4.2.0",
                Population = new Population { TotalGenerated = 100, Killed = 75, Survived = 25 },
                Scores = new CanonicalScores { Dkr = 0.75 },
                Denominator = 100,
                NativeScore = 75.0,
                NativeScoreFormula = "test",
                Artifacts = new MutationArtifacts { RawReportPath = rawReport }
            };

            var manifest = await store.StoreAsync("MUT-TEST-001", "TEST", result, tempDir);

            var manifestPath = Path.Combine(tempDir, "mutation-evidence", "MUT-TEST-001", "evidence-manifest.json");

            // Tamper with manifest
            var json = File.ReadAllText(manifestPath);
            var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement.GetProperty("artifacts");
            var modified = json.Replace("mutation-report.json", "mutation-report-TAMPERED.json");
            File.WriteAllText(manifestPath, modified);

            var verified = await store.VerifyManifestAsync(manifestPath);
            verified.Should().BeFalse();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task RetrieveAsync_ExistingManifest_ReturnsManifest()
    {
        var store = new EvidenceStore();
        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-evidence-test-" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            var artifactsDir = Path.Combine(tempDir, "artifacts");
            Directory.CreateDirectory(artifactsDir);

            var rawReport = Path.Combine(artifactsDir, "mutation-report.json");
            File.WriteAllText(rawReport, "{\"mutationScore\": 75.0}");

            var result = new NormalizedMutationResult
            {
                CampaignId = "MUT-TEST-001",
                Tool = "Stryker.NET",
                ToolVersion = "4.2.0",
                Population = new Population { TotalGenerated = 100, Killed = 75, Survived = 25 },
                Scores = new CanonicalScores { Dkr = 0.75 },
                Denominator = 100,
                NativeScore = 75.0,
                NativeScoreFormula = "test",
                Artifacts = new MutationArtifacts { RawReportPath = rawReport }
            };

            await store.StoreAsync("MUT-TEST-001", "TEST", result, tempDir);

            var retrieved = await store.RetrieveAsync("MUT-TEST-001", tempDir);

            retrieved.Should().NotBeNull();
            retrieved!.CampaignId.Should().Be("MUT-TEST-001");
            retrieved.ProjectId.Should().Be("TEST");
            retrieved.Artifacts.Count.Should().BeGreaterThan(0);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task RetrieveAsync_NonExistentCampaign_ReturnsNull()
    {
        var store = new EvidenceStore();
        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-evidence-test-" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            var retrieved = await store.RetrieveAsync("NONEXISTENT", tempDir);
            retrieved.Should().BeNull();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }
}

public class EvidenceManifestTests
{
    [Fact]
    public void ComputeManifestHash_ProducesConsistentHash()
    {
        var manifest = new EvidenceManifest
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            RepositoryRoot = "/tmp/test",
            Artifacts = new List<EvidenceArtifact>
            {
                new() { Path = "/tmp/a.json", Sha256 = "abc123", Type = "mutation-report", SizeBytes = 100 }
            }
        };

        var hash1 = manifest.ComputeManifestHash();
        var hash2 = manifest.ComputeManifestHash();

        hash1.Should().Be(hash2);
        hash1.Length.Should().Be(64);
    }
}

public class EvidenceArtifactTests
{
    [Fact]
    public void Artifact_HasRequiredProperties()
    {
        var artifact = new EvidenceArtifact
        {
            Path = "/tmp/report.json",
            Sha256 = "abc123def456",
            Type = "mutation-report",
            SizeBytes = 1024
        };

        artifact.Path.Should().Be("/tmp/report.json");
        artifact.Sha256.Should().Be("abc123def456");
        artifact.Type.Should().Be("mutation-report");
        artifact.SizeBytes.Should().Be(1024);
    }
}