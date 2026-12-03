param([string]$Path, [string]$ReleaseVersion)

$ErrorActionPreference = 'Stop'
try {
    $stream = [IO.File]::OpenRead($Path)
    try {
        $pe = [Reflection.PortableExecutable.PEReader]::new($stream)
        try {
            if (!$pe.HasMetadata -or !$pe.PEHeaders.IsDll) { throw 'Expected a managed DLL.' }
        }
        finally { $pe.Dispose() }
    }
    finally { $stream.Dispose() }

    $assembly = [Reflection.AssemblyName]::GetAssemblyName($Path)
    if ($assembly.Name -cne 'CapriCore') { throw "Expected the CapriCore assembly, found $($assembly.Name)." }
    if ($ReleaseVersion) {
        $release = [version]$ReleaseVersion
        $version = [version]::new($release.Major, $release.Minor, [Math]::Max(0, $release.Build), [Math]::Max(0, $release.Revision))
        if ($assembly.Version -ne $version) { throw "Version $($assembly.Version) does not match release $ReleaseVersion." }
    }
}
catch {
    Write-Output "::error::Invalid CapriCore.dll. $($_.Exception.Message)"
    exit 1
}
