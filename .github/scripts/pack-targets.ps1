[CmdletBinding()]
param (
    [Parameter(Mandatory = $true)]
    [string]$outputDirectory,
    [switch]$dryRun
)

# Packs every AJut package whose version in libs/Directory.Build.props isn't on nuget.org yet into -outputDirectory, in
#  dependency order, ready for publish-targets.ps1 -packageDirectory to push. Run from the repository root.
#
# The Publish to nuget.org workflow (.github/workflows/PublishToNuGet.yml) runs this on a clean checkout of the commit
#  being published, so every package is built from source that's on GitHub. It refuses a working tree with changes for
#  the same reason: SourceLink points every package at HEAD's commit, so a package packed from anything else points a
#  debugger at source that isn't there.
#
# A package nuget.org already has at its version is skipped rather than packed again, since packing it again makes a
#  second, different package under a version that's already out. So a fix only packs the packages
#  set-version-numbers.ps1 moved for it, and a minor or major release packs all seven.
#
# Every pack passes ContinuousIntegrationBuild, so nothing in a package depends on which machine or folder built it. The
#  run stops at the first failed pack, and checks each pack left its .snupkg beside its .nupkg, since publish-targets.ps1
#  won't push a package without one. -dryRun lists what would be packed and packs nothing.

. "$PSScriptRoot/ajut-packages.ps1"

try {
    $changes = & git status --porcelain
    if ($changes) {
        Write-Error "The working tree has changes, so its packages wouldn't match any commit. Nothing was packed."
        exit 1
    }

    $packages = Get-AJutPackages
    $packageNames = @($packages | ForEach-Object { $_.Name })
    $versions = Read-AJutVersions -Text (Get-Content -Raw -Path $kAJutPropsPath -ErrorAction Stop) -PackageNames $packageNames

    # 1. Which versions nuget.org doesn't have yet
    $toPack = @()
    foreach ($name in $packageNames) {
        $version = Get-AJutPackageVersion -Versions $versions -Name $name
        if (@(Get-AJutPublishedVersions -PackageId $name) -contains $version) {
            Write-Host "$name $version is already on nuget.org. Skipping."
        } else {
            $toPack += [pscustomobject]@{
                Name = $name
                Version = $version
            }
        }
    }

    if ($toPack.Count -eq 0) {
        Write-Host "Nothing to pack: nuget.org has every version."
        exit 0
    }

    $head = & git rev-parse HEAD
    Write-Host "To pack at $head into ${outputDirectory}: $(($toPack | ForEach-Object { "$($_.Name) $($_.Version)" }) -join ', ')"
    if ($dryRun) {
        Write-Host "DRY RUN: nothing was packed." -ForegroundColor Yellow
        exit 0
    }

    # 2. Pack them, in order, stopping at the first failure
    $packed = @()
    foreach ($entry in $toPack) {
        $nupkg = Join-Path $outputDirectory "$($entry.Name).$($entry.Version).nupkg"
        $snupkg = Join-Path $outputDirectory "$($entry.Name).$($entry.Version).snupkg"

        Write-Host "=========================================================================================================="
        Write-Host "--> Packing $($entry.Name) $($entry.Version)"
        & dotnet pack "libs/$($entry.Name)/$($entry.Name).csproj" --configuration Release --output $outputDirectory -p:ContinuousIntegrationBuild=true
        if ($LASTEXITCODE -ne 0) {
            $already = if ($packed.Count -gt 0) { $packed -join ', ' } else { "nothing" }
            Write-Error "Pack failed: $($entry.Name). Packed before it: $already"
            exit 1
        }

        if (-not (Test-Path $nupkg)) {
            Write-Error "dotnet pack finished but $nupkg isn't there. Check the version in $kAJutPropsPath."
            exit 1
        }

        if (-not (Test-Path $snupkg)) {
            Write-Error "$($entry.Name) packed without its symbol package, $snupkg. publish-targets.ps1 won't push it without one."
            exit 1
        }

        $packed += "$($entry.Name) $($entry.Version)"
    }

    Write-Host "=========================================================================================================="
    Write-Host "Packed: $($packed -join ', ')"
} catch {
    Write-Error $_.Exception.Message
    exit 1
}
