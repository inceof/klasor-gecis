[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$taskFixture = Join-Path ([IO.Path]::GetTempPath()) ('KlasorGecis-hash-' + [Guid]::NewGuid().ToString('N'))
$taskScript = Join-Path (Split-Path $PSScriptRoot -Parent) 'build.ps1'
$taskShell = (Get-Process -Id $PID).Path
$taskSourceName = 'src\' + [char]0x00f6 + 'rnek.cs'
$taskActiveLog = $null

function Invoke-Checksum([string]$Mode, [bool]$ShouldPass) {
    # PS5 turns native stderr into ErrorRecords. Negative test cases must reach
    # the exit-code assertion rather than aborting the parent harness early.
    $ErrorActionPreference = 'Continue'
    $output = & $taskShell -NoProfile -File $taskScript $Mode -PackageRoot $taskFixture 2>&1
    $code = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if (($code -eq 0) -ne $ShouldPass) { throw "Ozet regresyonu: $Mode exit=$code; $output" }
}

try {
    [IO.Directory]::CreateDirectory((Join-Path $taskFixture 'release\win-x64')) | Out-Null
    [IO.Directory]::CreateDirectory((Join-Path $taskFixture 'src')) | Out-Null
    [IO.File]::WriteAllText((Join-Path $taskFixture 'release\win-x64\KlasorGecis.exe'), 'synthetic executable fixture')
    [IO.File]::WriteAllText((Join-Path $taskFixture 'README_TR.md'), 'sentetik belge')
    [IO.File]::WriteAllText((Join-Path $taskFixture $taskSourceName), 'sentetik kaynak')
    Copy-Item -LiteralPath $taskScript -Destination (Join-Path $taskFixture 'build.ps1')
    [IO.Directory]::CreateDirectory((Join-Path $taskFixture 'verification')) | Out-Null
    $taskActiveLog = [IO.File]::Open((Join-Path $taskFixture 'verification\feature-active-log.txt'),
        [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None)
    Invoke-Checksum '-RefreshChecksums' $true
    Invoke-Checksum '-VerifyChecksums' $true
    $taskDefaultOutput = & $taskShell -NoProfile -File (Join-Path $taskFixture 'build.ps1') -VerifyChecksums 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Default package root failed: $taskDefaultOutput" }
    # Public checkouts use README.md; legacy local packages remain supported.
    Move-Item -LiteralPath (Join-Path $taskFixture 'README_TR.md') -Destination (Join-Path $taskFixture 'README.md')
    Invoke-Checksum '-RefreshChecksums' $true
    Invoke-Checksum '-VerifyChecksums' $true
    [IO.File]::AppendAllText((Join-Path $taskFixture 'README.md'), 'changed')
    Invoke-Checksum '-VerifyChecksums' $false
    # Import only the build's five pure validation functions. No publish runs in fixtures.
    $tokens = $null; $parseErrors = $null
    $ast = [Management.Automation.Language.Parser]::ParseFile($taskScript, [ref]$tokens, [ref]$parseErrors)
    if (@($parseErrors).Count -ne 0) { throw 'Build script parsing failed.' }
    $names = @('Resolve-CandidateRoot', 'Assert-RuntimePacks', 'Assert-BundleRuntime', 'Assert-SCTestResult', 'Assert-NoticeTarget')
    $functions = @($ast.FindAll({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -in $names}, $true))
    if ($functions.Count -ne $names.Count) { throw 'Missing build validation functions.' }
    foreach ($function in $functions) { Invoke-Expression $function.Extent.Text }
    $guardChecks = 0
    function Expect-Rejection([scriptblock]$Action, [string]$Message) {
        $rejected = $false
        try { & $Action | Out-Null } catch { if ($_.Exception.Message -notmatch $Message) { throw }; $rejected = $true }
        if (-not $rejected) { throw "Guard accepted invalid input: $Message" }
        $script:guardChecks++
    }
    $validPath = Join-Path $taskFixture ('verification\Aday ' + [char]0x00c7 + 'inar ' + [Guid]::NewGuid().ToString('N'))
    if ((Resolve-CandidateRoot $validPath $taskFixture) -ne $validPath -or (Test-Path -LiteralPath $validPath)) { throw 'Valid Unicode candidate validation wrote files or changed the path.' }
    Expect-Rejection { Resolve-CandidateRoot '' $taskFixture } 'empty'
    Expect-Rejection { Resolve-CandidateRoot 'relative' $taskFixture } 'absolute'
    Expect-Rejection { Resolve-CandidateRoot $taskFixture $taskFixture } 'direct child'
    Expect-Rejection { Resolve-CandidateRoot (Join-Path $taskFixture 'release\new') $taskFixture } 'direct child'
    Expect-Rejection { Resolve-CandidateRoot (Join-Path $taskFixture verification) $taskFixture } 'direct child'
    $existing = Join-Path $taskFixture 'verification\old'; [IO.Directory]::CreateDirectory($existing) | Out-Null
    Expect-Rejection { Resolve-CandidateRoot $existing $taskFixture } 'already exists'

    $fixtureTarget = '10.0.15' # synthetic version, not the product's authoritative target
    $packs = @('Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64','Microsoft.NETCore.App.Host.win-x64')
    $dependencies = @($packs | ForEach-Object { @{name=$_;version="[$fixtureTarget, $fixtureTarget]"} })
    $assetsPath = Join-Path $taskFixture 'assets.json'
    function Write-PackFixture($Entries) { @{project=@{frameworks=@{test=@{downloadDependencies=@($Entries)}}}} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $assetsPath -Encoding UTF8 }
    Write-PackFixture $dependencies
    if ((Assert-RuntimePacks $assetsPath $fixtureTarget).Count -ne 3) { throw 'Valid pack graph rejected.' }
    Write-PackFixture @($dependencies[0],$dependencies[1])
    Expect-Rejection { Assert-RuntimePacks $assetsPath $fixtureTarget } 'Missing runtime/host pack: Microsoft\.NETCore\.App\.Host\.win-x64'
    Write-PackFixture @($dependencies[0],$dependencies[2])
    Expect-Rejection { Assert-RuntimePacks $assetsPath $fixtureTarget } 'Missing runtime/host pack: Microsoft\.WindowsDesktop\.App\.Runtime\.win-x64'
    $dependencies[2].version = '[10.0.8, 10.0.8]'; Write-PackFixture $dependencies
    Expect-Rejection { Assert-RuntimePacks $assetsPath $fixtureTarget } 'Wrong runtime'
    $dependencies[2].version = "[$fixtureTarget, $fixtureTarget]"; Write-PackFixture @($dependencies + $dependencies[0])
    Expect-Rejection { Assert-RuntimePacks $assetsPath $fixtureTarget } 'Duplicate runtime'

    $config = '{"runtimeOptions":{"includedFrameworks":[{"name":"Microsoft.NETCore.App","version":"10.0.15"},{"name":"Microsoft.WindowsDesktop.App","version":"10.0.15"}]}}' | ConvertFrom-Json
    $deps = '{"libraries":{"runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.15":{},"runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64/10.0.15":{}}}' | ConvertFrom-Json
    $metadata = @{RuntimeConfig=$config;Deps=$deps}
    Assert-BundleRuntime $metadata $fixtureTarget
    $config.runtimeOptions.includedFrameworks[1].version = '10.0.8'
    Expect-Rejection { Assert-BundleRuntime $metadata $fixtureTarget } 'Wrong or missing included'
    $config.runtimeOptions.includedFrameworks[1].version = $fixtureTarget
    $config.runtimeOptions.includedFrameworks = @($config.runtimeOptions.includedFrameworks[0])
    Expect-Rejection { Assert-BundleRuntime $metadata $fixtureTarget } 'Missing or duplicate included'
    $config.runtimeOptions.includedFrameworks = @([pscustomobject]@{name='Microsoft.NETCore.App';version=$fixtureTarget},[pscustomobject]@{name='Microsoft.WindowsDesktop.App';version=$fixtureTarget})
    $metadata.Deps = '{"libraries":{}}' | ConvertFrom-Json
    Expect-Rejection { Assert-BundleRuntime $metadata $fixtureTarget } 'Wrong or missing deps'

    $evidence = "RUNTIME expected=$fixtureTarget; NETCore=$fixtureTarget; WindowsForms=$fixtureTarget+fixture`nPASS expected NETCore and WindowsForms runtime patch`nRESULT 98 passed, 0 failed`n"
    if ((Assert-SCTestResult 0 $evidence '' $fixtureTarget) -ne 98) { throw 'Valid SC test evidence rejected.' }
    Expect-Rejection { Assert-SCTestResult 1 $evidence '' $fixtureTarget } 'SC test failed'
    Expect-Rejection { Assert-SCTestResult 0 ($evidence.Replace('0 failed','1 failed')) '' $fixtureTarget } 'failed SC test summary'
    Expect-Rejection { Assert-SCTestResult 0 'RESULT 98 passed, 0 failed' '' $fixtureTarget } 'SC runtime evidence'
    Expect-Rejection { Assert-SCTestResult 0 $evidence 'error' $fixtureTarget } 'SC test error output'
    $notice = Join-Path $taskFixture 'notice.md'; [IO.File]::WriteAllText($notice, 'Desktop Runtime 10.0.8')
    Expect-Rejection { Assert-NoticeTarget $notice $fixtureTarget } 'notice target'
    Write-Host "PASS runtime build guards: $guardChecks invalid fixtures rejected; Unicode candidate, valid packs/bundle/test evidence accepted"
    Invoke-Checksum '-RefreshChecksums' $true
    [IO.File]::AppendAllText((Join-Path $taskFixture 'release\win-x64\KlasorGecis.exe'), 'changed')
    Invoke-Checksum '-VerifyChecksums' $false
    Invoke-Checksum '-RefreshChecksums' $true
    Invoke-Checksum '-VerifyChecksums' $true
    [IO.File]::AppendAllText((Join-Path $taskFixture $taskSourceName), 'changed')
    Invoke-Checksum '-VerifyChecksums' $false
    Invoke-Checksum '-RefreshChecksums' $true
    [IO.File]::AppendAllText((Join-Path $taskFixture 'SHA256SUMS.txt'), ('0' * 64) + '  ../outside.txt')
    Invoke-Checksum '-VerifyChecksums' $false
    Write-Host 'PASS legacy/public README checksums, modified README/EXE/source detection, refresh and invalid path rejection'
}
finally {
    if ($null -ne $taskActiveLog) { $taskActiveLog.Dispose() }
    $taskResolved = [IO.Path]::GetFullPath($taskFixture)
    $taskTempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
    if (-not $taskResolved.StartsWith($taskTempRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe test cleanup path.' }
    if (Test-Path -LiteralPath $taskResolved) { Remove-Item -LiteralPath $taskResolved -Recurse -Force }
}
exit 0
