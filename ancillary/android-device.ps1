# What the Android scripts need to know about a device before they build for it. Dot-source it.

# The processor to build for, as the RuntimeIdentifier dotnet takes, asked of the device through adb. A debug build leaves the
# assemblies out of the apk and copies over the ones for a single processor. With more than one device attached that can be
# another device's, and then the app ends as it starts with "No assemblies found".
function Get-DeviceRuntimeIdentifier([string]$Adb, [string]$Device) {
    # adb says on stderr that it is starting its server, and when the caller redirects stderr Windows PowerShell 5.1 turns that
    # line into an error record, which the scripts' 'Stop' would end them on. This is for this function only.
    $ErrorActionPreference = 'Continue'

    $processor = "$(& $Adb -s $Device shell getprop ro.product.cpu.abi)".Trim()
    if ($LASTEXITCODE -ne 0) {
        throw "adb could not ask $Device which processor it has (exit $LASTEXITCODE). 'adb devices' lists what is attached."
    }

    # Not the 32 bit ones: AJut.Core and AJut.UX can't be restored for them, as .NET 10 has no runtime package to give them
    switch ($processor) {
        'arm64-v8a' { return 'android-arm64' }
        'x86_64' { return 'android-x64' }
    }

    throw "$Device has a processor there is no build for: '$processor'"
}
