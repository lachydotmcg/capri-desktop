param(
    [Parameter(Mandatory = $true)][string]$CorePath,
    [Parameter(Mandatory = $true)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$assemblyPath = (Resolve-Path -LiteralPath $CorePath).ProviderPath
$outputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    & (Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe') -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -CorePath $assemblyPath -OutputDirectory $outputPath
    exit $LASTEXITCODE
}
$core = [Reflection.Assembly]::LoadFrom($assemblyPath)
$checks = $core.GetType('CapriDesktop.MiniAppGatingChecks', $true)
$run = $checks.GetMethod('Run', [Reflection.BindingFlags]'Static, NonPublic')
$run.Invoke($null, @($outputPath))
