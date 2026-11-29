param([Parameter(Mandatory = $true)][string]$ApplicationDirectory)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compilerPath = Join-Path $frameworkRoot 'csc.exe'
$runner = Join-Path $ApplicationDirectory 'PortableSmoke.exe'
$references = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Net.Http.dll', 'System.Web.Extensions.dll', 'System.Security.dll')
$arguments = @('/nologo', '/target:exe', '/platform:x64', '/utf8output', '/codepage:65001', '/main:LocalWispr.PortableSmoke', "/out:$runner")
$arguments += "/reference:$frameworkRoot\WPF\System.Speech.dll"
foreach ($reference in $references) { $arguments += "/reference:$frameworkRoot\$reference" }
foreach ($reference in @('UIAutomationClient.dll', 'UIAutomationTypes.dll', 'WindowsBase.dll')) { $arguments += "/reference:$frameworkRoot\WPF\$reference" }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'windows') -Filter '*.cs' | ForEach-Object { $_.FullName })
& $compilerPath @arguments @sources (Join-Path $projectRoot 'Tests\PortableSmoke.cs')
if ($LASTEXITCODE -ne 0) { throw 'Portable verification runner build failed.' }
& (Join-Path $ApplicationDirectory 'runtime\python\python.exe') -I -B (Join-Path $projectRoot 'Tests\SpeechProtocolTests.py') (Join-Path $ApplicationDirectory 'models\whisper-tiny') (Join-Path $ApplicationDirectory 'speech_worker.py')
if ($LASTEXITCODE -ne 0) { throw 'Bundled speech pipe protocol verification failed.' }
& $runner
if ($LASTEXITCODE -ne 0) { throw 'Portable verification failed; no release archive was created.' }
# The runner contains only fixed fixtures and can be used to verify a downloaded package.
