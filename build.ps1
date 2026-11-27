# Run from an ordinary Windows PowerShell session. This script never starts GUI tests.
[CmdletBinding()]
param(
    [switch]$VerifyChecksums,
    [switch]$RefreshChecksums,
    [string]$PackageRoot,
    [string]$CandidateRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrEmpty($PackageRoot)) { $PackageRoot = $PSScriptRoot }

function Get-PackageFiles([string]$Root) {
    $names = [Collections.Generic.List[string]]::new()
    $readme = if (Test-Path -LiteralPath (Join-Path $Root 'README.md') -PathType Leaf) { 'README.md' } else { 'README_TR.md' }
    foreach ($relative in @($readme, 'build.ps1', 'release/win-x64/KlasorGecis.exe')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Root $relative) -PathType Leaf)) {
            throw "Paket dosyasi bulunamadi: $relative"
        }
        $names.Add($relative)
    }
    foreach ($relative in @('LICENSE', '.gitignore', 'THIRD-PARTY-NOTICES.md', 'global.json', '.github/workflows/build.yml')) {
        if (Test-Path -LiteralPath (Join-Path $Root $relative) -PathType Leaf) { $names.Add($relative) }
    }
    foreach ($directory in @('src', 'tests', 'docs', 'installer', 'licenses')) {
        $path = Join-Path $Root $directory
        if (-not (Test-Path -LiteralPath $path -PathType Container)) { continue }
        Get-ChildItem -LiteralPath $path -Recurse -File | ForEach-Object {
            $relative = $_.FullName.Substring($Root.TrimEnd('\', '/').Length + 1).Replace('\', '/')
            if ($relative -notmatch '/(bin|obj)/') { $names.Add($relative) }
        }
    }
    $verification = Join-Path $Root 'verification'
    if (Test-Path -LiteralPath $verification) {
        Get-ChildItem -LiteralPath $verification -File -Filter 'feature-*' |
            Where-Object { $_.Extension -in @('.json', '.png') } |
            ForEach-Object { $names.Add('verification/' + $_.Name) }
    }
    return @($names | Sort-Object -Unique)
}

function Update-PackageChecksums([string]$Root, [bool]$Verify) {
    $Root = [IO.Path]::GetFullPath($Root)
    $manifest = Join-Path $Root 'SHA256SUMS.txt'
    $files = @(Get-PackageFiles $Root)
    if ($Verify) {
        $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($line in Get-Content -LiteralPath $manifest -Encoding UTF8) {
            if ($line -notmatch '^([a-fA-F0-9]{64})  (.+)$') { throw 'Gecersiz SHA256SUMS satiri.' }
            $expected = $Matches[1]; $relative = $Matches[2]
            if ($relative -cnotin $files -or -not $seen.Add($relative)) { throw "Gecersiz/tekrarli paket yolu: $relative" }
            $actual = (Get-FileHash -LiteralPath (Join-Path $Root $relative) -Algorithm SHA256).Hash
            if ($actual -ne $expected) { throw "SHA-256 uyusmazligi: $relative" }
        }
        if ($seen.Count -ne $files.Count) { throw 'SHA256SUMS paket dosyalarinin tamamini kapsamiyor.' }
        Write-Host "SHA-256 dogrulandi: $($files.Count) dosya."
    }
    else {
        $lines = foreach ($relative in $files) {
            $hash = (Get-FileHash -LiteralPath (Join-Path $Root $relative) -Algorithm SHA256).Hash.ToLowerInvariant()
            "$hash  $relative"
        }
        $temporary = $manifest + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
        try {
            [IO.File]::WriteAllLines($temporary, [string[]]$lines, [Text.UTF8Encoding]::new($false))
            Move-Item -LiteralPath $temporary -Destination $manifest -Force
        }
        finally { if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary } }
        Write-Host "SHA256SUMS guncellendi: $($files.Count) dosya."
    }
}

function Resolve-CandidateRoot([string]$Path, [string]$SourceRoot) {
    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'CandidateRoot cannot be empty.' }
    if (-not [IO.Path]::IsPathRooted($Path)) { throw 'CandidateRoot must be an absolute path.' }
    $full = [IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
    $verification = [IO.Path]::GetFullPath((Join-Path $SourceRoot 'verification')).TrimEnd('\', '/')
    if ([IO.Path]::GetDirectoryName($full) -ne $verification) { throw 'CandidateRoot must be a new direct child of verification.' }
    $leaf = [IO.Path]::GetFileName($full)
    if ($leaf -ne $leaf.TrimEnd(' ', '.') -or $leaf -match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)') { throw 'Invalid CandidateRoot name.' }
    foreach ($ancestor in @($SourceRoot, $verification)) {
        if ((Get-Item -LiteralPath $ancestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'CandidateRoot ancestors cannot be reparse points.' }
    }
    if (Test-Path -LiteralPath $full) { throw 'CandidateRoot already exists; select a new path.' }
    return $full
}

function Assert-RuntimePacks([string]$AssetsPath, [string]$Target) {
    $assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json
    $required = @('Microsoft.NETCore.App.Runtime.win-x64', 'Microsoft.WindowsDesktop.App.Runtime.win-x64', 'Microsoft.NETCore.App.Host.win-x64')
    $found = @{}
    foreach ($framework in $assets.project.frameworks.PSObject.Properties.Value) {
        foreach ($pack in $framework.downloadDependencies) {
            if ($pack.name -in $required) {
                if ($found.ContainsKey($pack.name)) { throw 'Duplicate runtime/host pack.' }
                if ($pack.version -ne "[$Target, $Target]") { throw "Wrong runtime/host pack: $($pack.name)" }
                $found[$pack.name] = $pack.version
            }
        }
    }
    $missing = @($required | Where-Object { -not $found.ContainsKey($_) })
    if ($missing.Count -gt 0) { throw "Missing runtime/host pack: $($missing -join ', ')" }
    return $found
}

function Read-SingleFileRuntime([string]$ExePath) {
    # .NET single-file v6 table, as used in K2; only runtimeconfig/deps are read.
    $bytes = [IO.File]::ReadAllBytes($ExePath)
    $signature = [byte[]](0x8b,0x12,0x02,0xb9,0x6a,0x61,0x20,0x38,0x72,0x7b,0x93,0x02,0x14,0xd7,0xa0,0x32,0x13,0xf5,0xb9,0xe6,0xef,0xae,0x33,0x18,0xee,0x3b,0x2d,0xce,0x24,0xb3,0x6a,0xae)
    $encoding = [Text.Encoding]::GetEncoding(28591)
    $offset = $encoding.GetString($bytes).IndexOf($encoding.GetString($signature), [StringComparison]::Ordinal)
    if ($offset -lt 8) { throw 'Missing single-file bundle signature.' }
    $stream = [IO.MemoryStream]::new($bytes, $false)
    $reader = [IO.BinaryReader]::new($stream)
    $result = @{}
    try {
        $stream.Position = [BitConverter]::ToInt64($bytes, $offset - 8)
        if ($reader.ReadUInt32() -ne 6 -or $reader.ReadUInt32() -ne 0) { throw 'Unsupported single-file bundle format.' }
        $count = $reader.ReadInt32(); $null = $reader.ReadString()
        if ($count -lt 1 -or $count -gt 10000) { throw 'Invalid bundle file count.' }
        for ($i = 0; $i -lt 5; $i++) { $null = $reader.ReadInt64() }
        for ($i = 0; $i -lt $count; $i++) {
            $start = $reader.ReadInt64(); $size = $reader.ReadInt64(); $compressed = $reader.ReadInt64()
            $null = $reader.ReadByte(); $name = $reader.ReadString()
            $key = if ($name -eq 'KlasorGecis.runtimeconfig.json') { 'RuntimeConfig' } elseif ($name -eq 'KlasorGecis.deps.json') { 'Deps' } else { $null }
            if ($null -eq $key) { continue }
            if ($result.ContainsKey($key)) { throw 'Duplicate bundle runtime metadata.' }
            $resume = $stream.Position
            $length = if ($compressed -gt 0) { $compressed } else { $size }
            if ($length -le 0 -or $length -gt 16MB -or $size -gt 16MB -or $start -lt 0 -or $start + $length -gt $bytes.Length) { throw 'Invalid bundle runtime metadata bounds.' }
            $stream.Position = $start; $data = $reader.ReadBytes([int]$length)
            if ($compressed -gt 0) {
                $inputStream = [IO.MemoryStream]::new($data, $false)
                $inflate = [IO.Compression.DeflateStream]::new($inputStream, [IO.Compression.CompressionMode]::Decompress)
                $output = [IO.MemoryStream]::new()
                try { $inflate.CopyTo($output); $data = $output.ToArray() } finally { $inflate.Dispose(); $inputStream.Dispose(); $output.Dispose() }
            }
            if ($data.Length -ne $size) { throw 'Invalid bundle runtime metadata size.' }
            $result[$key] = [Text.Encoding]::UTF8.GetString($data) | ConvertFrom-Json
            $stream.Position = $resume
        }
    } finally { $reader.Dispose(); $stream.Dispose() }
    if ($result.Count -ne 2) { throw 'Missing bundle runtimeconfig/deps.' }
    return $result
}

function Assert-BundleRuntime($Metadata, [string]$Target) {
    $frameworks = @($Metadata.RuntimeConfig.runtimeOptions.includedFrameworks)
    $required = @('Microsoft.NETCore.App', 'Microsoft.WindowsDesktop.App')
    if ($frameworks.Count -ne 2) { throw 'Missing or duplicate included framework.' }
    foreach ($name in $required) {
        $match = @($frameworks | Where-Object name -eq $name)
        if ($match.Count -ne 1 -or $match[0].version -ne $Target) { throw "Wrong or missing included framework: $name" }
        $keys = @($Metadata.Deps.libraries.PSObject.Properties | ForEach-Object { $_.Name } | Where-Object { $_.StartsWith("runtimepack.$name.Runtime.win-x64/") })
        if ($keys.Count -ne 1 -or $keys[0] -ne "runtimepack.$name.Runtime.win-x64/$Target") { throw "Wrong or missing deps runtime pack: $name" }
    }
}

function Assert-SCTestResult([int]$ExitCode, [string]$Stdout, [string]$Stderr, [string]$Target) {
    if ($ExitCode -ne 0) { throw "SC test failed: exit $ExitCode" }
    $version = [regex]::Escape($Target)
    if ($Stdout -notmatch "(?m)^RUNTIME expected=$version; NETCore=$version; WindowsForms=$version(?:\+[^\r\n]+)?\r?$" -or
        $Stdout -notmatch '(?m)^PASS expected NETCore and WindowsForms runtime patch\r?$') { throw 'Missing or wrong SC runtime evidence.' }
    if ($Stderr.Trim().Length -ne 0 -or $Stdout -match '(?m)^FAIL ') { throw 'SC test error output.' }
    $summary = [regex]::Matches($Stdout, '(?m)^RESULT (\d+) passed, (\d+) failed\r?$')
    if ($summary.Count -ne 1 -or [int]$summary[0].Groups[1].Value -le 0 -or [int]$summary[0].Groups[2].Value -ne 0) { throw 'Missing or failed SC test summary.' }
    return [int]$summary[0].Groups[1].Value
}

function Assert-NoticeTarget([string]$Path, [string]$Target) {
    $text = [IO.File]::ReadAllText($Path)
    $version = [regex]::Matches($text, 'Desktop Runtime (\d+\.\d+\.\d+)')
    $tags = [regex]::Matches($text, 'https://github.com/dotnet/(runtime|winforms|wpf)/tree/v(\d+\.\d+\.\d+)')
    if ($version.Count -ne 1 -or $version[0].Groups[1].Value -ne $Target -or $tags.Count -ne 3) { throw 'Runtime notice target is missing or stale.' }
    foreach ($tag in $tags) { if ($tag.Groups[2].Value -ne $Target) { throw 'Runtime notice tag is stale.' } }
}

function Assert-PackNotices([string]$AssetsPath, [string]$Target, [string]$LicenseDirectory) {
    $assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json
    $texts = @(Get-ChildItem -LiteralPath $LicenseDirectory -File -Filter '*.txt' | ForEach-Object { [IO.File]::ReadAllText($_.FullName).Replace("`r`n", "`n").Trim() })
    foreach ($name in @('Microsoft.NETCore.App.Runtime.win-x64', 'Microsoft.WindowsDesktop.App.Runtime.win-x64', 'Microsoft.NETCore.App.Host.win-x64')) {
        $folders = @($assets.packageFolders.PSObject.Properties.Name | ForEach-Object { Join-Path $_ ($name.ToLowerInvariant() + '/' + $Target) } | Where-Object { Test-Path -LiteralPath $_ })
        if ($folders.Count -eq 0) { throw "Missing restored pack for notice check: $name" }
        $count = 0
        foreach ($file in @('LICENSE', 'LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT')) {
            $path = Join-Path $folders[0] $file
            if (Test-Path -LiteralPath $path -PathType Leaf) {
                $count++
                $text = [IO.File]::ReadAllText($path).Replace("`r`n", "`n").Trim()
                if ($text -cnotin $texts) { throw "Pack notice not covered by source licenses: $name/$file" }
            }
        }
        if ($count -eq 0) { throw "Missing license in restored pack: $name" }
    }
}

if ($PSBoundParameters.ContainsKey('CandidateRoot')) {
    if ($VerifyChecksums -or $RefreshChecksums -or [IO.Path]::GetFullPath($PackageRoot) -ne [IO.Path]::GetFullPath($PSScriptRoot)) { throw 'CandidateRoot cannot be combined with checksum/PackageRoot modes.' }
    $CandidateRoot = Resolve-CandidateRoot $CandidateRoot $PSScriptRoot
}
if ($VerifyChecksums -and $RefreshChecksums) { throw 'Tek bir ozet islemi secin.' }
if ($VerifyChecksums -or $RefreshChecksums) {
    Update-PackageChecksums $PackageRoot $VerifyChecksums.IsPresent
    return
}
if ([IO.Path]::GetFullPath($PackageRoot) -ne [IO.Path]::GetFullPath($PSScriptRoot)) {
    throw 'PackageRoot yalnizca ozet islemleriyle kullanilir.'
}

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'Bu proje Windows uzerinde derlenmelidir.'
}

$dotnetCommand = Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue
if ($null -eq $dotnetCommand) {
    throw '.NET 10 SDK bulunamadi. SDK kurulduktan sonra yeni bir PowerShell penceresi acin.'
}
$dotnetPath = $dotnetCommand.Source
$testsProject = Join-Path $PSScriptRoot 'tests\KlasorGecis.Tests\KlasorGecis.Tests.csproj'
$appProject = Join-Path $PSScriptRoot 'src\KlasorGecis\KlasorGecis.csproj'
$publishDirectory = Join-Path $PSScriptRoot 'release\win-x64'
$runRoot = Join-Path $PSScriptRoot 'tests\KlasorGecis.Tests\bin\Release\net10.0-windows\win-x64\publish'
if ($CandidateRoot) {
    New-Item -ItemType Directory -Path $CandidateRoot -ErrorAction Stop | Out-Null
    $runRoot = $CandidateRoot
    $publishDirectory = Join-Path $runRoot 'app'
}
[IO.Directory]::CreateDirectory($runRoot) | Out-Null
$testsDirectory = if ($CandidateRoot) { Join-Path $runRoot 'tests' } else { $runRoot }
$oldTemp = $env:TEMP; $oldTmp = $env:TMP
$oldExpected = [Environment]::GetEnvironmentVariable('KLASORGECIS_EXPECT_RUNTIME', 'Process')
$steps = [ordered]@{}

Push-Location -LiteralPath $PSScriptRoot
try {
    if ($CandidateRoot) {
        $env:TEMP = Join-Path $runRoot 'tmp'; $env:TMP = $env:TEMP
        [IO.Directory]::CreateDirectory($env:TEMP) | Out-Null
    }
    $sdk = & $dotnetPath --version
    if ($LASTEXITCODE -ne 0) { throw 'SDK surumu okunamadi.' }
    $targetOutput = & $dotnetPath msbuild $appProject -nologo -getProperty:RuntimeFrameworkVersion,NetCoreTargetingPackRoot
    if ($LASTEXITCODE -ne 0) { throw 'Runtime target evaluation failed.' }
    $sdkProperties = ($targetOutput -join "`n" | ConvertFrom-Json).Properties
    $target = $sdkProperties.RuntimeFrameworkVersion
    if ($target -notmatch '^10\.0\.\d+$') { throw 'An explicit .NET 10 runtime patch is required in the product project.' }
    Assert-NoticeTarget (Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.md') $target
    Write-Host "SDK $sdk; runtime target $target"

    $appArtifacts = @(); $testArtifacts = @()
    $appAssets = Join-Path $PSScriptRoot 'src\KlasorGecis\obj\project.assets.json'
    $testAssets = Join-Path $PSScriptRoot 'tests\KlasorGecis.Tests\obj\project.assets.json'
    if ($CandidateRoot) {
        $appArtifacts = @('--artifacts-path', (Join-Path $runRoot 'artifacts-app'))
        $testArtifacts = @('--artifacts-path', (Join-Path $runRoot 'artifacts-tests'))
        $appAssets = Join-Path $runRoot 'artifacts-app\obj\KlasorGecis\project.assets.json'
        $testAssets = Join-Path $runRoot 'artifacts-tests\obj\KlasorGecis.Tests\project.assets.json'
    }
    # An SDK-installed app host is omitted from downloadDependencies and may lack
    # the NuGet package notices. Resolve packs through NuGet for both publishes.
    $unusedPackRoot = Join-Path $runRoot ('nuget-packs-only-' + [Guid]::NewGuid().ToString('N'))
    $packProperties = @(
        "-p:RuntimeFrameworkVersion=$target"
        "-p:NetCoreTargetingPackRoot=$unusedPackRoot"
        # NuGet still needs the SDK's reference-pack metadata to prune packages during restore.
        "-p:PrunePackageTargetingPackRoots=$($sdkProperties.NetCoreTargetingPackRoot)"
    )
    & $dotnetPath publish $appProject -c Release -r win-x64 --self-contained true `
        @packProperties -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
        @appArtifacts -o $publishDirectory -clp:Summary *> (Join-Path $runRoot 'app-publish.log')
    $steps.appPublish = $LASTEXITCODE
    if ($steps.appPublish -ne 0) { throw "App publish failed: $($steps.appPublish); see app-publish.log" }
    $appPacks = Assert-RuntimePacks $appAssets $target
    $exePath = Join-Path $publishDirectory 'KlasorGecis.exe'
    $metadata = Read-SingleFileRuntime $exePath
    Assert-BundleRuntime $metadata $target
    Assert-PackNotices $appAssets $target (Join-Path $PSScriptRoot 'licenses')

    & $dotnetPath publish $testsProject -c Release -r win-x64 --self-contained true `
        @packProperties -p:PublishSingleFile=false `
        @testArtifacts -o $testsDirectory -clp:Summary *> (Join-Path $runRoot 'tests-publish.log')
    $steps.testPublish = $LASTEXITCODE
    if ($steps.testPublish -ne 0) { throw "SC test publish failed: $($steps.testPublish); see tests-publish.log" }
    $testPacks = Assert-RuntimePacks $testAssets $target
    $testMetadata = @{
        RuntimeConfig = Get-Content -LiteralPath (Join-Path $testsDirectory 'KlasorGecis.Tests.runtimeconfig.json') -Raw | ConvertFrom-Json
        Deps = Get-Content -LiteralPath (Join-Path $testsDirectory 'KlasorGecis.Tests.deps.json') -Raw | ConvertFrom-Json
    }
    Assert-BundleRuntime $testMetadata $target
    Assert-PackNotices $testAssets $target (Join-Path $PSScriptRoot 'licenses')
    Write-Host ('Verified application and test runtime/host packs and notices: ' + (($appPacks.Keys | Sort-Object | ForEach-Object { "$_ $($appPacks[$_])" }) -join '; '))

    & (Join-Path $PSScriptRoot 'tests\ChecksumTests.ps1') *> (Join-Path $runRoot 'checksum-tests.log')
    $steps.checksums = $LASTEXITCODE
    if ($steps.checksums -ne 0) { throw 'Checksum/guard regressions failed; see checksum-tests.log.' }
    $env:KLASORGECIS_EXPECT_RUNTIME = $target
    $stdoutPath = Join-Path $runRoot 'tests.stdout.txt'; $stderrPath = Join-Path $runRoot 'tests.stderr.txt'
    $test = Start-Process -FilePath (Join-Path $testsDirectory 'KlasorGecis.Tests.exe') -Wait -PassThru -WindowStyle Hidden -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath
    $steps.tests = $test.ExitCode
    $stdout = [IO.File]::ReadAllText($stdoutPath); $stderr = [IO.File]::ReadAllText($stderrPath)
    $passed = Assert-SCTestResult $steps.tests $stdout $stderr $target

    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE'), (Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.md') -Destination $publishDirectory -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'licenses') -Destination $publishDirectory -Recurse -Force
    $installerNotices = Join-Path $publishDirectory 'licenses\installer'
    [IO.Directory]::CreateDirectory($installerNotices) | Out-Null
    foreach ($name in @('LICENSE-InnoSetup.txt', 'README.md', 'ChineseSimplified.isl', 'Hindi.islu')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('installer\Languages\' + $name)) -Destination $installerNotices -Force
    }
    $hash = Get-FileHash -LiteralPath $exePath -Algorithm SHA256
    if ($CandidateRoot) {
        $lines = @(Get-ChildItem -LiteralPath $publishDirectory -Recurse -File | Sort-Object FullName | ForEach-Object {
            $relative = $_.FullName.Substring($publishDirectory.Length + 1).Replace('\', '/')
            '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $relative
        })
        [IO.File]::WriteAllLines((Join-Path $publishDirectory 'SHA256SUMS.txt'), [string[]]$lines, [Text.UTF8Encoding]::new($false))
    } else { Update-PackageChecksums $PSScriptRoot $false }
    [ordered]@{status='PASS_SCOPED_BUILD'; sdk=$sdk; runtime=$target; steps=$steps; appPacks=$appPacks; testPacks=$testPacks; includedFrameworks=$metadata.RuntimeConfig.runtimeOptions.includedFrameworks; runtimeEvidence=($stdout -split "`n" | Select-Object -First 2); testsPassed=$passed; testsFailed=0; candidateExeSha256=$hash.Hash; notRun=@('GUI/native/UNC/UAC/mixed-DPI/long-duration acceptance','Installer acceptance','Publication')} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $runRoot 'result.json') -Encoding UTF8
    Write-Host "PASS: $passed SC regressions; runtime $target; $exePath; SHA256 $($hash.Hash)"
} catch {
    [ordered]@{status='FAILED'; steps=$steps; error=$_.Exception.Message} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $runRoot 'result.json') -Encoding UTF8
    throw
}
finally {
    [Environment]::SetEnvironmentVariable('KLASORGECIS_EXPECT_RUNTIME', $oldExpected, 'Process')
    $env:TEMP = $oldTemp; $env:TMP = $oldTmp
    Pop-Location
}
