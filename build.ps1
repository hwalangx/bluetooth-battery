param([string]$OutputPath = (Join-Path $PSScriptRoot 'BluetoothBattery.exe'))

$ErrorActionPreference = 'Stop'

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
$systemDirectory = if ([Environment]::Is64BitOperatingSystem -and ![Environment]::Is64BitProcess) {
    'Sysnative'
} else {
    'System32'
}
$metadata = Join-Path $env:WINDIR "$systemDirectory\WinMetadata"
$compiler = Join-Path $framework 'csc.exe'
$output = [System.IO.Path]::GetFullPath($OutputPath)
$icon = Join-Path $PSScriptRoot 'App.ico'
$manifest = Join-Path $PSScriptRoot 'App.manifest'

$references = @(
    (Join-Path $framework 'System.Windows.Forms.dll')
    (Join-Path $framework 'System.Drawing.dll')
    (Join-Path $framework 'System.Runtime.WindowsRuntime.dll')
    (Join-Path $framework 'System.Runtime.dll')
    (Join-Path $metadata 'Windows.Devices.winmd')
    (Join-Path $metadata 'Windows.Foundation.winmd')
    (Join-Path $metadata 'Windows.Storage.winmd')
)

foreach ($file in (@($compiler, $icon, $manifest) + $references)) {
    if (!(Test-Path -LiteralPath $file)) { throw "Required Windows component is missing: $file" }
}

$sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File
$arguments = @('/nologo', '/target:winexe', '/optimize+', '/utf8output', '/codepage:65001', "/out:$output")
$arguments += @("/win32icon:$icon", "/win32manifest:$manifest", "/resource:$icon,BluetoothBattery.App.ico")
$arguments += $references | ForEach-Object { "/reference:$_" }
$arguments += $sources.FullName

& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed with exit code $LASTEXITCODE" }
Get-Item -LiteralPath $output
