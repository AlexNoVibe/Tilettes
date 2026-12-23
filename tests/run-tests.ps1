param(
    # Optional substring filter over test group names, e.g.
    #   powershell -File tests\run-tests.ps1 -Filter TestIniFile
    [string]$Filter = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$tmpDir = Join-Path $repoRoot "_tmp"
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$dll86 = Join-Path $tmpDir "check_x86.dll"
$dllTest = Join-Path $tmpDir "TilettesTests.dll"

try {
    $srcFiles = (Get-ChildItem -Path (Join-Path $repoRoot "src") -Filter "*.cs").FullName

    # Main suite plus any explicitly wired extra files (tests/Tests_*.cs).
    $testFiles = @(Join-Path $PSScriptRoot "TilettesTests.cs")
    $extraFiles = @(Get-ChildItem -Path $PSScriptRoot -Filter "Tests_*.cs" -ErrorAction SilentlyContinue)
    if ($extraFiles.Count -gt 0) {
        $testFiles += $extraFiles.FullName
    }

    # 1) Compile-check x86 (no .exe created)
    & $csc /nologo /target:library /platform:x86 /optimize+ "/out:$dll86" $srcFiles
    if ($LASTEXITCODE -ne 0) {
        throw "x86 compile check failed (exit $LASTEXITCODE)"
    }
    Write-Host "BUILD x86=OK"

    # 2) Compile x64 (with unit tests) and execute Runner.RunAll()
    & $csc /nologo /target:library /platform:x64 /optimize+ "/out:$dllTest" $srcFiles $testFiles
    if ($LASTEXITCODE -ne 0) {
        throw "x64 test compile failed (exit $LASTEXITCODE)"
    }
    Write-Host "BUILD x64=OK"

    $asm = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($dllTest))
    $runner = $asm.GetType("WinPanel.Tests.Runner")
    if ($Filter -ne "") {
        $runAll = $runner.GetMethod("RunAll", [Type[]]@([string]))
        $rc = [int]$runAll.Invoke($null, @($Filter))
    } else {
        $runAll = $runner.GetMethod("RunAll", [Type[]]@())
        $rc = [int]$runAll.Invoke($null, @())
    }
    if ($rc -ne 0) {
        exit $rc
    }
}
finally {
    Remove-Item $dll86, $dllTest -ErrorAction SilentlyContinue
}
