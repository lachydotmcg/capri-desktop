param([Parameter(Mandatory)][string]$Workspace)

$ErrorActionPreference = 'Stop'
$version = '1.0.4370.26'
$sha256 = '1C0DACAC84B70109B3FD42F90C53A0BA942ABC3A87590D7A4E0CCD86E4A06CF4'
$name = "microsoft.web.webview2.$version.nupkg"
$package = Join-Path $Workspace $name
New-Item -ItemType Directory -Path $Workspace -Force | Out-Null
if (-not (Test-Path -LiteralPath $package -PathType Leaf))
{
    Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/$name" -OutFile $package
}
if ((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash -cne $sha256)
{
    throw 'The Microsoft WebView2 SDK package hash does not match the verified NuGet package.'
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$files = @{
    'lib/net462/Microsoft.Web.WebView2.Core.dll' = 'Microsoft.Web.WebView2.Core.dll'
    'build/native/x64/WebView2Loader.dll' = 'WebView2Loader-x64.dll'
    'build/native/x86/WebView2Loader.dll' = 'WebView2Loader-x86.dll'
    'build/native/arm64/WebView2Loader.dll' = 'WebView2Loader-arm64.dll'
    'LICENSE.txt' = 'WebView2-LICENSE.txt'
    'NOTICE.txt' = 'WebView2-NOTICE.txt'
}
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try
{
    foreach ($path in $files.Keys)
    {
        $entry = $zip.GetEntry($path)
        if ($null -eq $entry) { throw "The SDK package does not contain $path." }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $Workspace $files[$path]), $true)
    }
}
finally { $zip.Dispose() }
