[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$output = (New-Item -ItemType Directory -Force (Join-Path $project 'dist\offline-tests')).FullName
$exe = Join-Path $output 'BossHP.OfflineTests.exe'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = (Get-ChildItem -LiteralPath $project -Filter '*.cs' -File |
    Where-Object Name -ne 'AssemblyInfo.cs').FullName
$options = @(
    '/nologo', '/platform:x64', '/codepage:65001', '/main:BossHP.Tests.OfflineRegression',
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    "/resource:$(Join-Path $project 'Data\MonsterNames.txt'),MonsterNames.txt",
    "/out:$exe"
)
& $compiler @options @source (Join-Path $PSScriptRoot 'OfflineRegression.cs')
if ($LASTEXITCODE -ne 0) { throw 'Offline regression compilation failed.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Offline regression failed.' }
