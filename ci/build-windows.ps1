param([string]$OutputDirectory, [switch]$SmokeTest, [int]$SmokeSeconds = 60, [switch]$Store, [switch]$ExperimentalMiniApps, [string[]]$Only, [string[]]$Group, [switch]$Steps, [int]$Step = -1, [switch]$Suggest, [string]$Machine)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Split-SmokeList([string[]]$items, [string]$flag)
{
    $list = @()
    if (-not $items) { return ,$list }
    foreach ($item in $items)
    {
        if ($null -eq $item) { continue }
        foreach ($part in $item.Split(','))
        {
            $trimmed = $part.Trim()
            if (-not $trimmed) { throw "$flag needs non-empty names." }
            $list += $trimmed
        }
    }
    return ,$list
}

function Get-SuggestedSmokeGroups([string]$repoRoot)
{
    $groups = [System.Collections.Generic.List[string]]::new()
    if (-not (Test-Path -LiteralPath (Join-Path $repoRoot '.git')) -or -not (Get-Command git -ErrorAction SilentlyContinue)) { return ,$groups }
    $changed = @()
    $changed += & git -C $repoRoot diff --name-only HEAD 2>$null
    $changed += & git -C $repoRoot ls-files --others --exclude-standard 2>$null
    $rules = @(
        @{ Pattern = '(^|/)(Voice|Ears|MicMix|CableSetup|Dictation|Hearing|Call|Husk|WatchAlong|Play)'; Group = 'Voice' },
        @{ Pattern = '(^|/)(Brain|PlanBrain|Care|Probes|Reminders|Leaks|LeakChecks|Language|RudeWords|Spend|Lite|SelfKnow|BetterModels|MediumChecks|FreeKeyChecks|Personal|Notice|ErrorChecks|ToolChecks|FollowUps|Crisis|Memory|Shard)'; Group = 'Brain' },
        @{ Pattern = '(^|/)(Mainframe|Talk|Workspace|FileEditor|FileChecks|FirstRun|Onboarding|Minis|Chess|Icons|ChaosScreen|Arrange|TreeEyes|TipChecks|SearchChecks|ArtColors|Neon|Companion|UninstallSettings|FileKeeper|Gifs|Gif|Timeline)'; Group = 'UI' },
        @{ Pattern = '(^|/)(Emotes|Ribbons|Animations|Ledges|Roam|Chime|Reactions|DoorIntro|ArtIntros)|^assets/(sprites|intros|emotes)/'; Group = 'Animations' },
        @{ Pattern = '(^|/)(Mod|Plugin|Mcp|StarterPlugins|ServiceLogos|Mail|ToolMods|AppMods|AppView|AppChecks|Skin|Skill|SoundsLike)'; Group = 'Mods' },
        @{ Pattern = '(^|/)(Game|Hands|Computer|Ocr|Clip|ScrollForMe|Doomscroll|Weather|FileFinder|Files|Commands|Playlist|Favourites|Websites|Ink|Clones|Squad|Her|Frames|Agent|Mixer|Usage|Network|Presence|Player)'; Group = 'Games' },
        @{ Pattern = '(^|/)(Remote|RoomHost|CapriCamera|WebsiteChecks|WebsiteFetch|WebsiteRemote|WebsiteTls)|^site/remote/'; Group = 'Remote' }
    )
    foreach ($path in ($changed | Select-Object -Unique))
    {
        if ([string]::IsNullOrWhiteSpace($path)) { continue }
        $norm = $path.Replace('\', '/')
        foreach ($rule in $rules)
        {
            if ($norm -match $rule.Pattern -and -not $groups.Contains($rule.Group)) { $groups.Add($rule.Group) }
        }
    }
    return ,$groups
}

$onlyList = Split-SmokeList $Only '-Only'
$groupList = Split-SmokeList $Group '-Group'
if ($Steps -and ($onlyList.Count -gt 0 -or $groupList.Count -gt 0 -or $Step -ge 0)) { throw '-Steps cannot be combined with -Only, -Group or -Step.' }
if ($Step -ge 0 -and ($onlyList.Count -gt 0 -or $groupList.Count -gt 0)) { throw '-Step cannot be combined with -Only or -Group.' }
if ($Suggest)
{
    $suggested = Get-SuggestedSmokeGroups $root
    if ($suggested.Count -gt 0)
    {
        $joined = $suggested -join ','
        Write-Output "Suggested smoke groups for local changes: $joined"
        Write-Output "Run: ./ci/build-windows.ps1 -SmokeTest -Group $joined"
    }
    else { Write-Output 'No changed files mapped to a specific group; run -Group <name>, -Steps or full -SmokeTest.' }
    if (-not $SmokeTest) { return }
}
& (Join-Path $PSScriptRoot 'check-net-gate.ps1') -Root $root
if ($LASTEXITCODE -ne 0) { throw 'A connection skips NetGate. See the lines above.' }
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
$winmd = Get-ChildItem -LiteralPath (Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata') -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^\d+(\.\d+)+$' } | Sort-Object { [version]$_.Name } -Descending | ForEach-Object { Join-Path $_.FullName 'Windows.winmd' } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not (Test-Path -LiteralPath $compiler)) { throw 'csc.exe not found. Capri needs the .NET Framework 4.8 that comes with Windows 10 and 11.' }
if (-not $winmd) { throw 'Windows.winmd not found. Install the Windows 10 or 11 SDK.' }
if ([string]::IsNullOrWhiteSpace($OutputDirectory))
{
    $OutputDirectory = Join-Path $root $(if ($ExperimentalMiniApps) { 'out\windows-mini-apps' } else { 'out\windows' })
}
$out = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $out -Force | Out-Null
$app = Join-Path $out 'Capri.exe'
$setup = Join-Path $out 'Capri-Setup.exe'
# Capri.exe is the native starter in assets\starter, built once (native\starter\build-starter.cmd) and copied as it is,
# so its hash never changes; she compiles into CapriCore.dll, a library beside it. Capri-Setup.exe is native too, built
# once (native\setup\build-setup.cmd) and copied as it is: it takes the two from the latest release and runs her own
# installer from them.
$setupNative = Join-Path $root 'assets\starter\Capri-Setup.exe'
$starter = Join-Path $root 'assets\starter\Capri.exe'
$core = if ($Store) { $app } else { Join-Path $out 'CapriCore.dll' }
$icon = Join-Path $root 'assets\chip.ico'
$shared = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/warn:4', ('/win32manifest:' + (Join-Path $root 'app\app.manifest')), ('/win32icon:' + $icon), '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll')
$references = @('/reference:System.Runtime.Serialization.dll', '/reference:System.IO.Compression.dll', '/reference:System.IO.Compression.FileSystem.dll', '/reference:System.Security.dll', ('/reference:' + (Join-Path $wpf 'UIAutomationClient.dll')), ('/reference:' + (Join-Path $wpf 'UIAutomationTypes.dll')), ('/reference:' + (Join-Path $wpf 'WindowsBase.dll')), ('/reference:' + (Join-Path $wpf 'PresentationCore.dll')), ('/reference:' + (Join-Path $wpf 'System.Speech.dll')), ('/reference:' + $winmd), ('/reference:' + (Join-Path $framework 'System.Runtime.dll')), ('/reference:' + (Join-Path $framework 'System.Runtime.WindowsRuntime.dll')), ('/reference:' + (Join-Path $framework 'System.Runtime.InteropServices.WindowsRuntime.dll')))
$resources = @(('/resource:' + $icon + ',Capri.Chip.ico'), ('/resource:' + (Join-Path $root 'assets\chip.png') + ',Capri.Chip.png'), ('/resource:' + (Join-Path $root 'assets\fonts\ShareTechMono-Regular.ttf') + ',Capri.Font.Mono.ttf'))
$resources += ('/resource:' + (Join-Path $root 'assets\fonts\CapriMainframe-Bold.ttf') + ',Capri.Font.Title.ttf')
$resources += @('Rajdhani-Medium', 'Rajdhani-SemiBold', 'Rajdhani-Bold', 'Oxanium-SemiBold', 'Oxanium-Bold') | ForEach-Object { '/resource:' + (Join-Path $root ('assets\fonts\' + $_ + '.ttf')) + ',Capri.Font.' + $_ + '.ttf' }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\words') -Filter *.txt | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Words.' + $_.Name }
$resources += ('/resource:' + (Join-Path $root 'assets\cursor.png') + ',Capri.Cursor.png')
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\sfx') -Filter *.wav | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Sfx.' + $_.Name }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\her-computer') -Filter *.png | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Her.' + $_.Name }
foreach ($file in @('idle.png', 'speaking.png', 'thinking.png', 'bored.png', 'hand.png', 'angry.png', 'sad.png', 'intro-30.zip', 'opening.pcm'))
{
    $resources += ('/resource:' + (Join-Path $root ('assets\holocall\' + $file)) + ',Capri.Holo.' + $file)
}
if (-not $Store)
{
    foreach ($file in @('companion.mjs', 'package.json', 'package-lock.json'))
    {
        $resources += ('/resource:' + (Join-Path $root ('discord-companion\' + $file)) + ',Capri.Discord.' + $file)
    }
}
# The Store copy carries no driver: policy 10.1.5 leaves non-Microsoft drivers out of what an app may bring in.
if (-not $Store) { $resources += ('/resource:' + (Join-Path $root 'assets\vbcable\VBCABLE_Driver_Pack45.zip') + ',Capri.VBCABLE.zip') }
if (-not $Store)
{
    $camera = Join-Path $out 'camera'
    if (& (Join-Path $PSScriptRoot 'build-camera.ps1') -OutputDirectory $camera) { foreach ($bits in @('64', '32')) { $resources += ('/resource:' + (Join-Path $camera ('CapriCamera' + $bits + '.dll')) + ',Capri.Camera' + $bits + '.dll') } }
}
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\sprites') -Filter *.png | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Sprite.' + $_.Name }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\intros') -Recurse -Filter *.png | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Intro.' + $_.Directory.Name + '.' + $_.Name }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\emotes') -Filter *.zip | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Emote.' + $_.Name }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\voice') -Filter *.wav | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Voice.' + $_.Name }
if ($ExperimentalMiniApps)
{
    if ($Store) { throw 'The Store build does not support experimental mini-apps.' }
    $sdk = Join-Path $out '..\webview2-source'
    & (Join-Path $PSScriptRoot 'webview2-sdk.ps1') -Workspace $sdk
    $shared += '/define:EXPERIMENTAL_MINI_APPS'
    $references += ('/reference:' + (Join-Path $sdk 'Microsoft.Web.WebView2.Core.dll'))
    foreach ($file in @('Microsoft.Web.WebView2.Core.dll', 'WebView2Loader-x86.dll', 'WebView2Loader-x64.dll', 'WebView2Loader-arm64.dll', 'WebView2-LICENSE.txt', 'WebView2-NOTICE.txt'))
    {
        $resources += ('/resource:' + (Join-Path $sdk $file) + ',Capri.WebView2.' + $file)
    }
    Copy-Item -LiteralPath (Join-Path $sdk 'WebView2-LICENSE.txt'), (Join-Path $sdk 'WebView2-NOTICE.txt') -Destination $out
}
# The sample companions' text, so her checks can see it matches the copies drawn in code.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'mods\companions') -Directory | ForEach-Object { $id = $_.Name; Get-ChildItem -LiteralPath $_.FullName -File | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Companion.' + $id + '.' + $_.Name } }
if (Test-Path -LiteralPath (Join-Path $root 'assets\glass-icons') -PathType Container) { $resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\glass-icons') -Filter *.png -File | ForEach-Object { '/resource:' + $_.FullName + ',Capri.GlassIcon.' + $_.BaseName + '.png' } }
if (Test-Path -LiteralPath (Join-Path $root 'assets\pad') -PathType Container) { $resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\pad') -File | ForEach-Object { '/resource:' + $_.FullName + ',Capri.Pad.' + $_.Name } }
$sources = @('Capri', 'AppMods', 'AppView', 'AppChecks', 'Asides', 'Bolts', 'Commentary', 'Lookout', 'Brain', 'BrainProviders', 'Leaks', 'PlanBrain', 'Workspace', 'WorkspaceWindow', 'WorkspaceParts', 'WorkspaceLook', 'WorkspaceWords', 'Talk', 'Ribbons', 'Emotes', 'Mainframe', 'MainframeGlassRows', 'MainframeKeys', 'MainframeMods', 'MainframeModsWindow', 'MainframeSlide', 'Mods', 'ModDirectory', 'ModApi', 'CodeMods', 'DoorIntro', 'ArtIntros', 'MainframeIntros', 'ModHooks', 'Retention', 'ModsShared', 'ModMusic', 'SoundsLike', 'SkinMods', 'SkinMoves', 'SkillMods', 'PluginMods', 'Plugins', 'PluginJson', 'Mcp', 'ModFloor', 'McpOnline', 'McpSignIn', 'PluginChecks', 'PluginCatalogChecks', 'MainframePlugins', 'PluginArt', 'ServiceLogos', 'MainframeMail', 'MailMime', 'MailBox', 'MailSmtp', 'MailTools', 'MailPhish', 'MailWatch', 'MailWatchSettings', 'MailChecks', 'StarterPlugins', 'ArtColors', 'MainframeTips', 'TipChecks', 'MainframeSearch', 'SearchChecks', 'MediumChecks', 'FreeKeyChecks', 'FirstRun', 'FirstRunChecks', 'PersonalSettings', 'Probes', 'PersonalChecks', 'Neon', 'GlassLook', 'GlassPaletteChecks', 'KeepSize', 'UiShots', 'UiShotsTalk', 'UiShotsPopups', 'UiShotsOther', 'UiShotsHolo', 'TalkGlass', 'GlassCanvas', 'GlassGpu', 'GlassWindow', 'GlassMotion', 'MainframeGlassIcons', 'MainframeGlassCapri', 'MainframeGlassCallRow', 'GlassCallSigil', 'MainframeGlass', 'MainframeGlassUi', 'MainframeGlassHome', 'PointsShop', 'PointsChecks', 'CapriCare', 'MainframeGlassPad', 'MaxPass', 'MainframeGlassCalls', 'MainframeGlassMods', 'MainframeGlassSettings', 'MainframeGlassSheets', 'MainframeGlassQuick', 'MainframeGlassCasino', 'Notice', 'Engine', 'Ledges', 'Voice', 'Ears', 'MicMix', 'CableSetup', 'Packaged', 'Dictation', 'HearingStatus', 'Agent', 'Hands', 'GameHud', 'Computer', 'TreeEyes', 'TreeEyesChecks', 'Arrange', 'Mixer', 'Usage', 'Network', 'Play', 'VoicePack', 'Startup', 'Presence', 'Player', 'Ocr', 'GameEars', 'GameNotes', 'NightCity', 'GameKeys', 'GameInput', 'GameClicks', 'GameClickChecks', 'Frames', 'Reminders', 'Weather', 'WeatherSettings', 'Doomscroll', 'DoomscrollSettings', 'HerBrowser', 'HerComputer', 'HerJobs', 'HerSchedule', 'HerErrand', 'HerComputerWindow', 'HerComputerSettings', 'HerVault', 'ErrandNote', 'ErrandDelivery', 'ScrollForMe', 'GameSense', 'GameWatch', 'SelfKnow', 'Care', 'Clips', 'ClipSettings', 'ClipChecks', 'Chimes', 'ChimeSettings', 'Minis', 'Chess', 'ChessBoard', 'ChessReview', 'WindowPlay', 'Files', 'Commands', 'Playlist', 'Favourites', 'FileFinder', 'Websites', 'Ink', 'Clones', 'Squad', 'SquadShow', 'ChaosScreen', 'Icons', 'FollowUps', 'WatchAlong', 'CallMode', 'Husk', 'CallEars', 'CallPanel', 'HoloInk', 'HoloWindow', 'HoloModes', 'FileEditor', 'FileChecks', 'Reactions', 'ToolChecks', 'LeakChecks', 'ErrorChecks', 'Remote', 'RemoteCrypto', 'RemoteLink', 'RemoteQr', 'RemoteVectors', 'RemoteBrainKeys', 'RemoteBrains', 'RemoteChat', 'RemoteWake', 'RemotePush', 'RoomHost', 'CapriCamera', 'MainframeRemote', 'MainframeDiscordBot', 'DiscordCompanion', 'DiscordBotProcess', 'MainframeSystem', 'SystemUse', 'ResourceChecks', 'RemoteScreen', 'RemoteCall', 'RemoteLive', 'SmokeRun', 'Setup', 'AssemblyInfo', 'Animations', 'UninstallSettings', 'FileKeeper', 'FileKeeperChecks', 'Onboarding', 'MemoryBook', 'MemoryWindow', 'Gifs', 'GifWindow', 'GifChecks', 'GameSpeedChecks', 'GameInputChecks', 'BetterModels', 'ToolMods', 'HerReplay', 'CrashReports', 'Crisis', 'LanguagePair', 'LanguageChecks', 'Lite', 'LiteChoices', 'MainframeLite', 'LiteChecks', 'MainframeSpend', 'Spend', 'SpendChecks', 'Timeline', 'TimelineChecks', 'CompanionPacks', 'CompanionChecks', 'CompanionSwitch', 'CompanionArt', 'CompanionBody', 'CompanionMaker', 'CompanionSamples', 'MainframeCompanionMaker', 'CompanionShelf', 'CompanionMakerChecks', 'RudeWords', 'Roam', 'Reader', 'ReaderChecks', 'Scanner', 'ScannerChecks', 'Shard', 'ShardChecks', 'PiperVoices', 'PiperVoiceChecks', 'EntryShim') | ForEach-Object { Join-Path $root ('app\' + $_ + '.cs') }
$library = @($shared | ForEach-Object { if ($_ -eq '/target:winexe') { '/target:library' } else { $_ } })
$sources += @('BlockBlueprint', 'BlockStudio', 'BlockPlacerWindow', 'BlockPlacerDrawing', 'BlockVision', 'BlockVisionWindow', 'BlockPlacerChecks', 'LocalVision') | ForEach-Object { Join-Path $root ('app\' + $_ + '.cs') }
foreach ($part in @('core.js', 'studio.js', 'studio.css', 'studio.html', 'LICENSE'))
{
    $resources += ('/resource:' + (Join-Path $root ('assets\blueprints\' + $part)) + ',Capri.Blueprints.' + $part)
}
foreach ($eye in @{ 'Capri.Eyes.NanoDet416.onnx' = 'nanodet-plus-m-1.5x_416-op9.onnx'; 'Capri.Eyes.License' = 'LICENSE'; 'Capri.Eyes.Notice' = 'NOTICE.txt' }.GetEnumerator())
{
    $resources += ('/resource:' + (Join-Path $root ('lib\nanodet\' + $eye.Value)) + ',' + $eye.Key)
}
$sources += @('WebsiteTls', 'WebsiteFetch', 'WebsiteChecks', 'WebsiteRemote', 'WebsiteChecksWindow', 'WebsiteChecksSmoke') | ForEach-Object { Join-Path $root ('app\' + $_ + '.cs') }
$builds = New-Object System.Collections.ArrayList
if ($Store) { [void]$builds.Add(@($shared, $app)) } else { [void]$builds.Add(@($library, $core)) }
foreach ($build in $builds)
{
    $compileArgs = $build[0] + $references + $resources + @('/unsafe+', ('/out:' + $build[1])) + $sources
    $responseFile = [IO.Path]::GetTempFileName()
    try
    {
        [IO.File]::WriteAllLines($responseFile, [string[]]@($compileArgs | ForEach-Object { '"' + $_ + '"' }), [Text.UTF8Encoding]::new($false))
        & $compiler ('@' + $responseFile)
        if ($LASTEXITCODE -ne 0) { throw 'Capri compilation failed.' }
    }
    finally { Remove-Item -LiteralPath $responseFile -Force }
}
if ($Store) { Write-Output "Built $app for the Microsoft Store"; return }
Copy-Item -LiteralPath $setupNative -Destination $setup -Force
Copy-Item -LiteralPath $starter -Destination $app -Force
Write-Output "Built $app (starter), $core and $setup"
if (-not $SmokeTest) { return }
$filtered = $Steps -or $Step -ge 0 -or $onlyList.Count -gt 0 -or $groupList.Count -gt 0
if (-not $filtered -and -not $Suggest)
{
    $suggested = Get-SuggestedSmokeGroups $root
    if ($suggested.Count -gt 0) { Write-Output ('Suggested smoke groups for local changes: ' + ($suggested -join ',')) }
}
$runtime = Join-Path $out 'smoke\runtime'
$package = Join-Path $out 'smoke\package'
$smokeArgs = @('--smoke-test', ('"' + $runtime + '"'))
if ($Steps) { $smokeArgs += '--steps' }
elseif ($Step -ge 0) { $smokeArgs += @('--step', $Step.ToString()) }
else
{
    if ($groupList.Count -gt 0) { $smokeArgs += @('--group', ($groupList -join ',')) }
    if ($onlyList.Count -gt 0) { $smokeArgs += @('--only', ($onlyList -join ',')) }
}
if ($Machine) { $smokeArgs += @('--machine', $Machine) }
$check = Start-Process -FilePath $app -ArgumentList $smokeArgs -PassThru -WindowStyle Hidden
if (-not $check.WaitForExit($SmokeSeconds * 1000)) { $check.Kill(); throw 'Runtime smoke test timed out.' }
if (Test-Path -LiteralPath (Join-Path $runtime 'smoke-test.txt')) { Get-Content -LiteralPath (Join-Path $runtime 'smoke-test.txt') }
elseif ($check.ExitCode -eq 0) { throw 'Runtime smoke test wrote no results. Another smoke test probably held the lock; rerun it when that one ends.' }
if ($check.ExitCode -ne 0) {
    if (Test-Path -LiteralPath (Join-Path $runtime 'failure.txt')) { Get-Content -LiteralPath (Join-Path $runtime 'failure.txt') }
    throw 'Runtime smoke test failed.'
}
if ($filtered) { return }
$verify = Start-Process -FilePath $app -ArgumentList @('--verify', ('"' + $package + '"')) -PassThru -WindowStyle Hidden
if (-not $verify.WaitForExit($SmokeSeconds * 1000)) { $verify.Kill(); throw 'Installer check timed out.' }
if ($verify.ExitCode -ne 0) {
    if (Test-Path -LiteralPath (Join-Path $package 'failure.txt')) { Get-Content -LiteralPath (Join-Path $package 'failure.txt') }
    throw 'Installer check failed.'
}
if ((Get-FileHash -LiteralPath (Join-Path $package 'CapriCore.dll')).Hash -ne (Get-FileHash -LiteralPath $core).Hash) { throw 'Installer payload differs from her core.' }
if ((Get-FileHash -LiteralPath (Join-Path $package 'Capri.exe')).Hash -ne (Get-FileHash -LiteralPath $starter).Hash) { throw 'Installer starter differs from assets\starter\Capri.exe.' }
Get-Content -LiteralPath (Join-Path $package 'packaging-test.txt')
Write-Output 'PASS installer payload matches the app'
