param([Parameter(Mandatory = $true)][string]$CorePath)
$ErrorActionPreference = 'Stop'
$assemblyPath = (Resolve-Path -LiteralPath $CorePath).ProviderPath
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    & (Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe') -NoProfile -File $PSCommandPath -CorePath $assemblyPath
    exit $LASTEXITCODE
}
$core = [Reflection.Assembly]::LoadFrom($assemblyPath)
$checks = $core.GetType('CapriDesktop.DemonstrationChecks', $true)
$run = $checks.GetMethod('Run', [Reflection.BindingFlags]'Static, NonPublic')
$run.Invoke($null, $null)
