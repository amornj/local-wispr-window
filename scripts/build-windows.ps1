[CmdletBinding()]
param([switch]$Test, [switch]$Integration, [string]$OutputDirectory = '')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($env:OS -ne 'Windows_NT') { throw 'This build requires 64-bit Windows and .NET Framework 4.8.' }
$projectRoot = Split-Path -Parent $PSScriptRoot
$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compilerPath = Join-Path $frameworkRoot 'csc.exe'
if (-not (Test-Path -LiteralPath $compilerPath)) { throw 'Enable .NET Framework 4.8 in Windows before building.' }
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $projectRoot 'dist\LocalWispr-Windows' }
elseif (-not [System.IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory = Join-Path $projectRoot $OutputDirectory }
$outputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
# Use the same Framework runtime for icon generation under PowerShell 5.1 and 7.
$toolDirectory = Join-Path $projectRoot '.build\windows-tools'
New-Item -ItemType Directory -Force -Path $toolDirectory | Out-Null
$iconTool = Join-Path $toolDirectory 'CreateIcon.exe'
& $compilerPath /nologo /target:exe "/out:$iconTool" "/reference:$frameworkRoot\System.Drawing.dll" (Join-Path $projectRoot 'windows\AppIcon.cs') (Join-Path $PSScriptRoot 'CreateIcon.cs')
if ($LASTEXITCODE -ne 0) { throw 'Icon tool build failed.' }
$iconPath = Join-Path $outputDirectory 'LocalWispr.ico'
& $iconTool $iconPath
if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'windows') -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
$references = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Net.Http.dll', 'System.Web.Extensions.dll', 'System.Security.dll')
$arguments = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/warn:4', '/utf8output', '/codepage:65001', "/out:$outputDirectory\LocalWispr.exe", "/win32manifest:$projectRoot\windows\app.manifest")
$arguments += "/win32icon:$iconPath"
foreach ($reference in $references) { $arguments += "/reference:$frameworkRoot\$reference" }
foreach ($reference in @('UIAutomationClient.dll', 'UIAutomationTypes.dll', 'WindowsBase.dll')) { $arguments += "/reference:$frameworkRoot\WPF\$reference" }
& $compilerPath @arguments @sources
if ($LASTEXITCODE -ne 0) { throw 'Windows build failed.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'windows\speech_worker.py') -Destination $outputDirectory -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'windows\README.md') -Destination $outputDirectory -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'windows\requirements.txt') -Destination $outputDirectory -Force
@'
<?xml version="1.0" encoding="utf-8"?>
<configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8" /></startup></configuration>
'@ | Set-Content -LiteralPath (Join-Path $outputDirectory 'LocalWispr.exe.config') -Encoding UTF8
Write-Output "Built $outputDirectory\LocalWispr.exe"
if ($Test -or $Integration) {
    $testDirectory = Join-Path $projectRoot '.build\windows-tests'
    New-Item -ItemType Directory -Force -Path $testDirectory | Out-Null
    $testArguments = @('/nologo', '/target:exe', '/platform:x64', '/utf8output', '/codepage:65001', "/out:$testDirectory\WindowsTests.exe", "/reference:$frameworkRoot\WPF\System.Speech.dll")
    foreach ($reference in $references) { $testArguments += "/reference:$frameworkRoot\$reference" }
    foreach ($reference in @('UIAutomationClient.dll', 'UIAutomationTypes.dll', 'WindowsBase.dll')) { $testArguments += "/reference:$frameworkRoot\WPF\$reference" }
    $testArguments += '/main:LocalWispr.WindowsTests'
    & $compilerPath @testArguments @sources (Join-Path $projectRoot 'Tests\WindowsTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    Copy-Item -LiteralPath (Join-Path $projectRoot 'windows\speech_worker.py') -Destination $testDirectory -Force
    if ($Test) {
        & (Join-Path $testDirectory 'WindowsTests.exe')
        if ($LASTEXITCODE -ne 0) { throw 'Windows tests failed.' }
    }
    if ($Integration) {
        $integrationArguments = $testArguments | Where-Object { $_ -notlike '/main:*' -and $_ -notlike '/out:*' -and $_ -notlike '/target:*' }
        $integrationArguments += @('/target:winexe', '/main:LocalWispr.WindowsVerification', "/out:$testDirectory\WindowsVerification.exe")
        & $compilerPath @integrationArguments @sources (Join-Path $projectRoot 'Tests\WindowsVerification.cs')
        if ($LASTEXITCODE -ne 0) { throw 'Integration runner build failed.' }
        Write-Output "Built $testDirectory\WindowsVerification.exe (starts a local model and checks fixed English/Thai and voice fixtures)."
    }
}
