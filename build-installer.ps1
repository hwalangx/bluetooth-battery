param(
    [Parameter(Mandatory = $true)][string]$WixBin,
    [string]$ExecutablePath = (Join-Path $PSScriptRoot 'BluetoothBattery.exe'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'BluetoothBattery.msi')
)

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $ExecutablePath).Path
$wix = (Resolve-Path -LiteralPath $WixBin).Path
$output = [System.IO.Path]::GetFullPath($OutputPath)
$source = Join-Path $PSScriptRoot 'installer/Product.wxs'
$icon = Join-Path $PSScriptRoot 'App.ico'
$versionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
$version = '{0}.{1}.{2}' -f $versionInfo.FileMajorPart, $versionInfo.FileMinorPart, $versionInfo.FileBuildPart
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ('BluetoothBattery-MSI-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$object = Join-Path $stage 'BluetoothBattery.wixobj'
$debugSymbols = Join-Path $stage 'BluetoothBattery.wixpdb'

try {
    & (Join-Path $wix 'candle.exe') -nologo -arch x86 "-dProductVersion=$version" "-dAppExe=$exe" "-dAppIcon=$icon" -out $object $source
    if ($LASTEXITCODE -ne 0) { throw "WiX compilation failed with exit code $LASTEXITCODE" }

    # ICE91 warns about per-user paths in a per-machine installation. This package is per-user only.
    & (Join-Path $wix 'light.exe') -nologo -sice:ICE91 -ext (Join-Path $wix 'WixUIExtension.dll') -cultures:en-us -pdbout $debugSymbols -out $output $object
    if ($LASTEXITCODE -ne 0) { throw "WiX linking failed with exit code $LASTEXITCODE" }

    Get-Item -LiteralPath $output
} finally {
    foreach ($file in @($object, $debugSymbols)) {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    if (!(Get-ChildItem -Force -LiteralPath $stage)) { Remove-Item -LiteralPath $stage }
}
