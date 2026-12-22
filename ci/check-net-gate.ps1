param([string]$Root = (Split-Path -Parent $PSScriptRoot))

$banned = 'WebRequest\.Create\(|HttpWebRequest\.Create\('
$send = '\.(GetResponse|GetRequestStream|BeginGetResponse|BeginGetRequestStream|GetResponseAsync|GetRequestStreamAsync)\s*\('
$clients = 'new\s+(?:HttpClient|WebClient|ClientWebSocket|TcpClient|UdpClient|Socket|SslStream|SocketsHttpHandler|Ping)\s*(?:[\(\{]|$)|Dns\.GetHost'
$field = '^\s*(internal|private|public|protected)\s[^=(]*=\s*new\s'
$skip = @('app/Network.cs', 'cross/Smoke.cs')
$problems = New-Object System.Collections.Generic.List[string]

foreach ($folder in @('app', 'cross'))
{
    $dir = Join-Path $Root $folder
    if (-not (Test-Path -LiteralPath $dir)) { continue }
    foreach ($file in Get-ChildItem -LiteralPath $dir -Filter '*.cs' -File)
    {
        $name = $folder + '/' + $file.Name
        if ($skip -contains $name) { continue }
        $lines = [System.IO.File]::ReadAllLines($file.FullName)
        for ($i = 0; $i -lt $lines.Length; $i++)
        {
            $line = $lines[$i]
            if ($line -match $banned) { $problems.Add($name + ':' + ($i + 1) + ': use NetGate.Open instead of WebRequest.Create'); continue }
            if ($line -match $send) { $problems.Add($name + ':' + ($i + 1) + ': use NetGate.Stream or NetGate.Response to send a request'); continue }
            if ($line -notmatch $clients) { continue }
            if ($line -match 'AddressFamily\.Unix') { continue }
            if ($line -match $field)
            {
                if (($lines -join "`n") -notmatch 'NetGate\.(Demand|Check|Open|Allowed)') { $problems.Add($name + ':' + ($i + 1) + ': keeps a connection with no NetGate check in its file') }
                continue
            }
            $from = [Math]::Max(0, $i - 15)
            $to = [Math]::Min($lines.Length - 1, $i + 15)
            $near = ($lines[$from..$to] -join "`n")
            if ($near -notmatch 'NetGate\.(Demand|Check|Open|Allowed)') { $problems.Add($name + ':' + ($i + 1) + ': connects without a NetGate check next to it') }
        }
    }
}

if ($problems.Count -gt 0)
{
    $problems | ForEach-Object { Write-Output $_ }
    Write-Output ('Every outside connection has to go through NetGate in app/Network.cs, so it shows in Mainframe > PRIVACY. Add new built-in places to NetGate.Places.')
    exit 1
}
Write-Output 'PASS every connection goes through NetGate'
exit 0
