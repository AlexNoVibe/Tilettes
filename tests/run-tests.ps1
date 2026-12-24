param(
    # Optional substring filter over test group names, e.g.
    #   powershell -File tests\run-tests.ps1 -Filter TestIniFile
    [string]$Filter = "",
    # Skip the x86 PowerShell run (the x86 compile check always runs).
    [switch]$SkipX86,
    # Run optional non-failing optimization baseline benchmarks after x64 tests.
    [switch]$Bench,
    # Internal mode: execute an already-compiled test DLL in the current PowerShell process.
    [string]$RunAssembly = ""
)

$ErrorActionPreference = "Stop"

function Invoke-TestAssemblyInProcess([string]$DllPath, [string]$FilterValue) {
    $asm = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($DllPath))
    $runner = $asm.GetType("WinPanel.Tests.Runner")
    if ($FilterValue -ne "") {
        $runAll = $runner.GetMethod("RunAll", [Type[]]@([string]))
        return [int]$runAll.Invoke($null, @($FilterValue))
    } else {
        $runAll = $runner.GetMethod("RunAll", [Type[]]@())
        return [int]$runAll.Invoke($null, @())
    }
}

if ($RunAssembly -ne "") {
    exit (Invoke-TestAssemblyInProcess $RunAssembly $Filter)
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$tmpDir = Join-Path $repoRoot "_tmp"
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$dll86 = Join-Path $tmpDir "check_x86.dll"
$dllTest64 = Join-Path $tmpDir "TilettesTests.dll"
$dllTest86 = Join-Path $tmpDir "TilettesTests_x86.dll"

try {
    $srcFiles = (Get-ChildItem -Path (Join-Path $repoRoot "src") -Filter "*.cs").FullName

    # Main suite plus any explicitly wired extra files (tests/Tests_*.cs).
    $testFiles = @(Join-Path $PSScriptRoot "TilettesTests.cs")
    $extraFiles = @(Get-ChildItem -Path $PSScriptRoot -Filter "Tests_*.cs" -ErrorAction SilentlyContinue)
    if ($extraFiles.Count -gt 0) {
        $testFiles += $extraFiles.FullName
    }

    # 1) Compile-check x86 (pure src/*.cs, /warn:4, no .exe created)
    & $csc /nologo /target:library /platform:x86 /warn:4 /optimize+ "/out:$dll86" $srcFiles
    if ($LASTEXITCODE -ne 0) {
        throw "x86 compile check failed (exit $LASTEXITCODE)"
    }
    Write-Host "BUILD x86=OK"

    # 1b) Static handle-pairing audit on src/*.cs (GetHdc/ReleaseHdc, GetDC/ReleaseDC, token CloseHandle)
    # Strip comments, string literals, and char literals before matching so prose/literals do not cause false results.
    $stripRx = [regex]'//[^\r\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|''(?:\\u[0-9a-fA-F]{4}|\\x[0-9a-fA-F]{1,4}|\\.|[^''\\])'''
    $handleIssues = @()
    foreach ($sf in $srcFiles) {
        $raw = [System.IO.File]::ReadAllText($sf)
        $text = $stripRx.Replace($raw, "")
        $name = [System.IO.Path]::GetFileName($sf)
        $getHdc = ([regex]::Matches($text, '\bGetHdc\s*\(')).Count
        $relHdc = ([regex]::Matches($text, '\bReleaseHdc\s*\(')).Count
        if ($getHdc -ne $relHdc) {
            $handleIssues += "${name}: GetHdc=$getHdc ReleaseHdc=$relHdc"
        }
        $getDc = ([regex]::Matches($text, '\bGetDC\s*\(')).Count
        $relDc = ([regex]::Matches($text, '\bReleaseDC\s*\(')).Count
        if ($getDc -ne $relDc) {
            $handleIssues += "${name}: GetDC=$getDc ReleaseDC=$relDc"
        }
        $hasToken = ($text -match '\bOpenProcessToken\s*\(') -or ($text -match '\bDuplicateTokenEx\s*\(')
        $hasClose = ($text -match '\bCloseHandle\s*\(')
        if ($hasToken -and -not $hasClose) {
            $handleIssues += "${name}: token API without CloseHandle"
        }
        if ($name -ne "apputil.cs" -and ($text -match '\bFromHrgn\s*\(')) {
            $handleIssues += "${name}: raw Region.FromHrgn outside GdiRegion"
        }
    }
    if ($handleIssues.Count -gt 0) {
        throw ("Handle-pairing check failed: " + ($handleIssues -join "; "))
    }
    Write-Host "STATIC HANDLES=OK"

    # 2) Compile x64 (with unit tests, /warn:4) and execute Runner.RunAll()
    & $csc /nologo /target:library /platform:x64 /warn:4 /optimize+ "/out:$dllTest64" $srcFiles $testFiles
    if ($LASTEXITCODE -ne 0) {
        throw "x64 test compile failed (exit $LASTEXITCODE)"
    }
    Write-Host "BUILD x64=OK"

    $ps64 = Join-Path $env:SystemRoot "System32\WindowsPowerShell\v1.0\powershell.exe"
    $ps86 = Join-Path $env:SystemRoot "SysWOW64\WindowsPowerShell\v1.0\powershell.exe"
    $selfScript = $PSCommandPath

    # 3) Run x64 tests (in-process when already x64, else via System32 PowerShell)
    Write-Host "=== RUN x64 ==="
    if ([IntPtr]::Size -eq 8) {
        $rc64 = Invoke-TestAssemblyInProcess $dllTest64 $Filter
    } else {
        $args64 = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $selfScript, "-RunAssembly", $dllTest64)
        if ($Filter -ne "") { $args64 += @("-Filter", $Filter) }
        & $ps64 @args64
        $rc64 = $LASTEXITCODE
    }
    if ($rc64 -ne 0) {
        exit $rc64
    }

    if ($Bench) {
        if ([IntPtr]::Size -eq 8) {
            Write-Host "=== BENCH x64 ==="
            $benchAsm = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($dllTest64))
            $benchType = $benchAsm.GetType("WinPanel.Tests.Tests_OptimizationGuards")
            if ($benchType -ne $null) {
                $benchType.GetMethod("RunBench", [Type[]]@()).Invoke($null, @()) | Out-Null
            }
        } else {
            Write-Host "=== BENCH x64=SKIP (requires 64-bit PowerShell host) ==="
        }
    }

    # 4) Run x86 tests under SysWOW64 PowerShell when available
    if (-not $SkipX86) {
        if (-not (Test-Path $ps86)) {
            Write-Host "RUN x86=SKIP (SysWOW64 PowerShell not found)"
        } else {
            & $csc /nologo /target:library /platform:x86 /warn:4 /optimize+ "/out:$dllTest86" $srcFiles $testFiles
            if ($LASTEXITCODE -ne 0) {
                throw "x86 test compile failed (exit $LASTEXITCODE)"
            }
            Write-Host "BUILD x86-tests=OK"
            Write-Host "=== RUN x86 ==="
            if ([IntPtr]::Size -eq 4) {
                $rc86 = Invoke-TestAssemblyInProcess $dllTest86 $Filter
            } else {
                $args86 = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $selfScript, "-RunAssembly", $dllTest86)
                if ($Filter -ne "") { $args86 += @("-Filter", $Filter) }
                & $ps86 @args86
                $rc86 = $LASTEXITCODE
            }
            if ($rc86 -ne 0) {
                exit $rc86
            }
        }
    }
}
finally {
    Remove-Item $dll86, $dllTest64, $dllTest86 -ErrorAction SilentlyContinue
}
