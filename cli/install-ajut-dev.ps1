[CmdletBinding()]
param (
    [string]$installDirectory = "",
    [switch]$noPathChange
)

# Builds ajut.dev from this checkout, copies it to a folder of its own and puts that folder on your user PATH, so it runs
#  from anywhere. Run it again to update to what's checked out now.
#
#   ./cli/install-ajut-dev.ps1                                          into %LOCALAPPDATA%\Programs\ajut.dev
#   ./cli/install-ajut-dev.ps1 -installDirectory D:\tools\ajut.dev      into a folder you pick
#   ./cli/install-ajut-dev.ps1 -noPathChange                            says what PATH would gain, and leaves it alone
#
# ajut.dev knows AJut's packages by name from the checkout it was built from. When AJut gains a package, run this again.
#
# It needs the .NET SDK global.json asks for. It changes only the install folder and your own PATH, never the machine's, so
#  it needs no administrator. To undo it, delete the folder and take it off PATH.

$ErrorActionPreference = "Stop"

# PATH with the directory on the end, or exactly as it was when the directory is on it already, however it's written there
function Add-ToPathText ([string]$path, [string]$directory) {
    $wanted = $directory.TrimEnd('\')
    foreach ($entry in ($path -split ';')) {
        if ([Environment]::ExpandEnvironmentVariables($entry).Trim().TrimEnd('\') -eq $wanted) {
            return $path
        }
    }

    if ($path.Trim() -eq "") {
        return $directory
    }

    return "$($path.TrimEnd(';'));$directory"
}

# The user's PATH is changed in the registry rather than with [Environment]::SetEnvironmentVariable. Reading it through
#  [Environment] fills in entries like %USERPROFILE%\bin, and writing that back would store them filled in for good, as plain
#  text. The registry gives the text as it was written, and its kind, and takes both back.
function Update-UserPath ([string]$directory, [bool]$onlyShow) {
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey("Environment", (-not $onlyShow))
    try {
        $before = [string]$key.GetValue("Path", "", [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        $after = Add-ToPathText $before $directory
        if ($after -ceq $before) {
            Write-Host "Your PATH already has $directory"
            return
        }

        if ($onlyShow) {
            Write-Host "Your PATH was left alone. It would have gained $directory"
            return
        }

        $kind = [Microsoft.Win32.RegistryValueKind]::ExpandString
        if ($key.GetValueNames() -contains "Path") {
            $kind = $key.GetValueKind("Path")
        }
        $key.SetValue("Path", $after, $kind)
    } finally {
        $key.Dispose()
    }

    # A registry write tells nobody. Setting a variable this way does tell every running program that the environment
    #  changed, so terminals opened from now on see the new PATH. The variable itself is only there to cause that.
    [Environment]::SetEnvironmentVariable("AJUT_DEV_INSTALLED", "1", "User")
    [Environment]::SetEnvironmentVariable("AJUT_DEV_INSTALLED", $null, "User")

    # This window has its own copy of PATH
    $env:Path = Add-ToPathText $env:Path $directory
    Write-Host "Added $directory to your PATH. Terminals that are already open need opening again."
}

if ($env:OS -ne "Windows_NT") {
    Write-Error "This script installs on Windows. Anywhere else, build cli/AJut.Dev/AJut.Dev.csproj and link to ajut.dev in its bin folder."
    exit 1
}

if ($installDirectory -eq "") {
    $installDirectory = Join-Path $env:LOCALAPPDATA "Programs\ajut.dev"
}
$installDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($installDirectory)

# 1. Build it
$project = Join-Path $PSScriptRoot "AJut.Dev\AJut.Dev.csproj"
Write-Host "--> Building $project"
dotnet build $project --configuration Release
if ($LASTEXITCODE -ne 0) {
    Write-Error "The build failed, so nothing was installed." -ErrorAction Continue
    exit 1
}

# 2. Copy it. Files from an earlier install are written over, and nothing in the folder is deleted.
Write-Host "--> Installing into $installDirectory"
New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot "AJut.Dev\bin\Release\net10.0\*") -Destination $installDirectory -Recurse -Force

# 3. See that it starts before putting it on PATH
$installed = Join-Path $installDirectory "ajut.dev.exe"
& $installed --help
if ($LASTEXITCODE -ne 0) {
    Write-Error "$installed was installed and doesn't run. Your PATH was left alone." -ErrorAction Continue
    exit 1
}

# 4. PATH
Write-Host ""
Update-UserPath $installDirectory $noPathChange.IsPresent
Write-Host "Installed. Try: ajut.dev --help"
exit 0
