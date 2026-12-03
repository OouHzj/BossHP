[CmdletBinding()]
param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The 64-bit .NET Framework compiler is required.'
}
$outDir = (New-Item -ItemType Directory -Path $OutputDirectory -Force).FullName
$output = Join-Path $outDir 'BossHP.exe'
$source = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name
$resources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Data') -File | Sort-Object Name
$options = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    "/win32manifest:$(Join-Path $PSScriptRoot 'app.manifest')", "/out:$output"
)
foreach ($resource in $resources) {
    $options += "/resource:$($resource.FullName),$($resource.Name)"
}
& $compiler @options @($source.FullName)
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed ($LASTEXITCODE)." }
$docs = 'README.md', 'LICENSE', 'LICENSE-localization.txt', 'NOTICE'
$packageFiles = @($output) + @($docs | ForEach-Object { Join-Path $PSScriptRoot $_ })
$archive = Join-Path $outDir 'BossHP-win-x64.zip'
Compress-Archive -LiteralPath $packageFiles -DestinationPath $archive -Force
Write-Output $archive
