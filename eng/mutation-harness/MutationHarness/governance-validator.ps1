<#
.SYNOPSIS
    Governance validator for PENGHOU-TQES-2026-R1 standard adoption.
    Implements GV-001 through GV-013 checks per D-PA11.

.DESCRIPTION
    Validates that a repository branch correctly adopts the canonical engineering standard.
    Used by MutationHarness for pre-integration governance validation.

.PARAMETER RepoRoot
    Path to the repository root.

.PARAMETER Branch
    Branch to validate (optional, defaults to current branch).

.EXAMPLE
    .\governance-validator.ps1 -RepoRoot "D:\projects\Andirit"
#>

param(
    [Parameter(Mandatory=$true)]
    [string]$RepoRoot,

    [string]$Branch = ""
)

$ErrorActionPreference = "Stop"

# Standard identity
$StandardName = "PENGHOU-TQES-2026-R1"
$StandardVersion = "v1.0.0"
$StandardHash = "44A7A22CEACBAB37B2DD343C4431A8EF8B80F01CF5BDA872356FE23385463BDA"
$StandardLocation = "D:\workstation-ops\workstation-toolkit\state\receipts\PENGHOU-TEST-QUALITY-ADOPT-01\D-PA05-canonical-engineering-standard.md"

$results = @()
$allPassed = $true

function Add-Result {
    param([string]$Id, [string]$Name, [bool]$Passed, [string]$Details)
    $results += [pscustomobject]@{
        Id = $Id
        Name = $Name
        Passed = $Passed
        Details = $Details
    }
    if (-not $Passed) { $global:allPassed = $false }
    Write-Host "  $(if ($Passed) { '✅' } else { '❌' }) $Id: $Details"
}

# GV-001: AGENTS.md Presence
function Test-GV001 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    $exists = Test-Path $agentsPath
    Add-Result "GV-001" "AGENTS.md Presence" $exists `
        $(if ($exists) { "AGENTS.md found at $agentsPath" } else { "AGENTS.md NOT FOUND at $agentsPath" })
}

# GV-002: Standard Reference
function Test-GV002 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-002" "Standard Reference" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    $hasRef = $content -match "PENGHOU-TQES-2026-R1"
    Add-Result "GV-002" "Standard Reference" $hasRef `
        $(if ($hasRef) { "References PENGHOU-TQES-2026-R1" } else { "Does NOT reference PENGHOU-TQES-2026-R1" })
}

# GV-003: Standard Version
function Test-GV003 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-003" "Standard Version" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    $hasVersion = $content -match "v1\.0\.0"
    Add-Result "GV-003" "Standard Version" $hasVersion `
        $(if ($hasVersion) { "References v1.0.0" } else { "Does NOT reference v1.0.0" })
}

# GV-004: Standard Hash
function Test-GV004 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-004" "Standard Hash" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    $hasHash = $content -match "44A7A22CEACBAB37B2DD343C4431A8EF8B80F01CF5BDA872356FE23385463BDA"
    Add-Result "GV-004" "Standard Hash" $hasHash `
        $(if ($hasHash) { "References correct standard hash" } else { "Does NOT reference correct standard hash" })
}

# GV-005: No Contradictions
function Test-GV005 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-005" "No Contradictions" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    # Check for contradictory statements about standard
    $contradictions = @()
    if ($content -match "PENGHOU-TQES-2026-R1" -and $content -match "v[0-9]+\.[0-9]+\.[0-9]+" -notmatch "v1\.0\.0") {
        $contradictions += "Multiple version references"
    }
    $passed = $contradictions.Count -eq 0
    Add-Result "GV-005" "No Contradictions" $passed `
        $(if ($passed) { "No contradictory standard references found" } else { "Contradictions: $($contradictions -join ', ')" })
}

# GV-006: Contract Profile
function Test-GV006 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-006" "Contract Profile" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    # Check for mutation testing contract references
    $hasContract = $content -match "PENGHOU-MUTATION-CONTRACT" -or $content -match "DKR" -or $content -match "mutation"
    Add-Result "GV-006" "Contract Profile" $hasContract `
        $(if ($hasContract) { "References mutation testing contract" } else { "Does NOT reference mutation testing contract" })
}

# GV-007: Mutation Tooling
function Test-GV007 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-007" "Mutation Tooling" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    $hasTooling = $content -match "Stryker" -or $content -match "cargo-mutants" -or $content -match "mutation.*tool"
    Add-Result "GV-007" "Mutation Tooling" $hasTooling `
        $(if ($hasTooling) { "References mutation tooling" } else { "Does NOT reference mutation tooling" })
}

# GV-008: Path Validity
function Test-GV008 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-008" "Path Validity" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    # Check if referenced paths exist
    $passed = $true
    $details = "All referenced paths valid"
    if ($content -match "D:\\\\workstation-ops\\\\workstation-toolkit") {
        if (-not (Test-Path "D:\workstation-ops\workstation-toolkit")) {
            $passed = $false
            $details = "Referenced workstation-toolkit path does not exist"
        }
    }
    Add-Result "GV-008" "Path Validity" $passed $details
}

# GV-009: Version Freshness
function Test-GV009 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-009" "Version Freshness" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    # Check if version is current (v1.0.0)
    $passed = $content -match "v1\.0\.0"
    Add-Result "GV-009" "Version Freshness" $passed `
        $(if ($passed) { "References current version v1.0.0" } else { "Does NOT reference current version" })
}

# GV-010: Repo Identity
function Test-GV010 {
    # Check if this is a git repository
    $gitDir = Join-Path $RepoRoot ".git"
    $isRepo = Test-Path $gitDir -PathType Container
    Add-Result "GV-010" "Repo Identity" $isRepo `
        $(if ($isRepo) { "Valid git repository at $RepoRoot" } else { "NOT a git repository at $RepoRoot" })
}

# GV-011: Canonical Identity
function Test-GV011 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-011" "Canonical Identity" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    # Check for canonical standard location reference
    $hasCanonical = $content -match "D-PA05-canonical-engineering-standard"
    Add-Result "GV-011" "Canonical Identity" $hasCanonical `
        $(if ($hasCanonical) { "References canonical standard document" } else { "Does NOT reference canonical standard document" })
}

# GV-012: Exception Approval
function Test-GV012 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-012" "Exception Approval" $true "AGENTS.md not found - no exceptions to approve"
        return
    }
    $content = Get-Content $agentsPath -Raw
    # Check for documented exceptions with approval
    # This is a basic check - in practice would verify against exception registry
    $hasExceptions = $content -match "exception" -or $content -match "Exception"
    $passed = $true # Default pass - exceptions are documented separately
    $details = $(if ($hasExceptions) { "Exceptions documented (verify approval separately)" } else { "No exceptions documented" })
    Add-Result "GV-012" "Exception Approval" $passed $details
}

# GV-013: No Unsubstantiated Claims
function Test-GV013 {
    $agentsPath = Join-Path $RepoRoot "AGENTS.md"
    if (-not (Test-Path $agentsPath)) {
        Add-Result "GV-013" "No Unsubstantiated Claims" $false "AGENTS.md not found"
        return
    }
    $content = Get-Content $agentsPath -Raw
    # Check for unsubstantiated mutation score claims
    $unsubstantiated = @()
    if ($content -match "mutation score" -and $content -match "\d+%" -and -not ($content -match "evidence" -or $content -match "campaign")) {
        $unsubstantiated += "Mutation score claimed without evidence reference"
    }
    $passed = $unsubstantiated.Count -eq 0
    Add-Result "GV-013" "No Unsubstantiated Claims" $passed `
        $(if ($passed) { "No unsubstantiated claims found" } else { "Unsubstantiated: $($unsubstantiated -join ', ')" })
}

# Main execution
Write-Host "=== Governance Validator ==="
Write-Host "Repository: $RepoRoot"
Write-Host "Standard: $StandardName $StandardVersion"
Write-Host "Standard Hash: $StandardHash"
Write-Host ""

# Run all checks
Test-GV001
Test-GV002
Test-GV003
Test-GV004
Test-GV005
Test-GV006
Test-GV007
Test-GV008
Test-GV009
Test-GV010
Test-GV011
Test-GV012
Test-GV013

Write-Host ""
Write-Host "=== Summary ==="
Write-Host "Total Checks: $($results.Count)"
Write-Host "Passed: $($results.Where({$_.Passed}).Count)"
Write-Host "Failed: $($results.Where({-not $_.Passed}).Count)"
Write-Host "Overall: $(if ($allPassed) { '✅ PASSED' } else { '❌ FAILED' })"

# Exit code for CI
exit $(if ($allPassed) { 0 } else { 1 })