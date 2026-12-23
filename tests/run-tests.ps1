# Compiles src\Core together with the self-test and runs it.
# Paratext is not needed: Core has no reference to the Paratext plugin API.
# The legacy .NET Framework compiler is used in C# 5 mode, the same way the
# plugin itself is built on a Paratext 9.5 computer.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (!(Test-Path $csc)) { throw ".NET Framework C# compiler (csc.exe) was not found." }

$out = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $out | Out-Null
$testExe = Join-Path $out "TamilDivineName.SelfTest.exe"
$rsp = Join-Path $out "selftest.rsp"

$sources = @(Get-ChildItem (Join-Path $root "src\Core") -Filter *.cs -Recurse | ForEach-Object { $_.FullName })
$sources += @(Get-ChildItem (Join-Path $root "tests") -Filter *.cs | ForEach-Object { $_.FullName })

$lines = @(
    "/nologo",
    "/target:exe",
    "/platform:anycpu",
    "/langversion:5",
    "/warnaserror+",
    "/out:`"$testExe`"",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Web.Extensions.dll"
)
foreach ($s in $sources) { $lines += "`"$s`"" }
[System.IO.File]::WriteAllLines($rsp, $lines, (New-Object System.Text.UTF8Encoding($false)))

& $csc "@$rsp"
if ($LASTEXITCODE -ne 0) { throw "Test compile failed." }

& $testExe
exit $LASTEXITCODE
