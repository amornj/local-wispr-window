param(
    [string]$PythonPath = 'python',
    [string]$AssetDirectory = '',
    [switch]$DownloadAssets,
    [string]$OutputDirectory = ''
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
if (-not $AssetDirectory) { $AssetDirectory = Join-Path $projectRoot '.build\lightweight-assets' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $projectRoot 'dist\LocalWispr-Lightweight-Windows-x64' }
$AssetDirectory = [IO.Path]::GetFullPath($AssetDirectory)
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if ((Test-Path -LiteralPath $OutputDirectory) -and (Get-ChildItem -LiteralPath $OutputDirectory -Force | Select-Object -First 1)) {
    throw 'Use a new or empty output directory; existing packages are never removed automatically.'
}
if ($DownloadAssets) {
    & $PythonPath (Join-Path $PSScriptRoot 'download-lightweight-assets.py') $AssetDirectory
    if ($LASTEXITCODE -ne 0) { throw 'Required release assets could not be downloaded.' }
}
$lock = Get-Content -LiteralPath (Join-Path $projectRoot 'windows\assets-lightweight.json') -Raw | ConvertFrom-Json
$qwen = Join-Path $AssetDirectory ('models\' + $lock.qwen.file)
$speech = Join-Path $AssetDirectory 'models\whisper-tiny\model.bin'
foreach ($check in @(@($qwen, $lock.qwen.sha256), @($speech, $lock.speech.model_sha256))) {
    if (-not (Test-Path -LiteralPath $check[0])) { throw "Missing bundled model: $($check[0]). Use -DownloadAssets on an internet-connected build machine." }
    if ((Get-FileHash -LiteralPath $check[0] -Algorithm SHA256).Hash.ToLowerInvariant() -ne $check[1]) { throw "Model checksum mismatch: $($check[0])" }
}
$llamaServers = @(Get-ChildItem -LiteralPath (Join-Path $AssetDirectory 'llama-source') -Recurse -File -Filter llama-server.exe)
if ($llamaServers.Count -ne 1) { throw 'Expected one CPU llama-server.exe in the verified runtime archive.' }
& (Join-Path $PSScriptRoot 'build-windows.ps1') -Test -OutputDirectory $OutputDirectory
$pythonOutput = Join-Path $OutputDirectory 'runtime\python'
& $PythonPath (Join-Path $PSScriptRoot 'package-python.py') $pythonOutput
if ($LASTEXITCODE -ne 0) { throw 'Private Python packaging failed.' }
$llamaOutput = Join-Path $OutputDirectory 'runtime\llama'
New-Item -ItemType Directory -Path $llamaOutput -Force | Out-Null
$llamaInput = $llamaServers[0].DirectoryName
foreach ($pattern in @('llama-server.exe', 'llama-server-impl.dll', 'llama-common.dll', 'llama.dll', 'mtmd.dll', 'ggml.dll', 'ggml-base.dll', 'ggml-cpu*.dll', 'libomp*.dll')) {
    $files = @(Get-ChildItem -LiteralPath $llamaInput -File -Filter $pattern)
    if (-not $files.Count) { throw "The CPU server archive is missing $pattern" }
    $files | Copy-Item -Destination $llamaOutput -Force
}
# App-local Visual C++ runtime dependencies; no system-wide runtime installation.
foreach ($name in @('vcruntime140.dll', 'vcruntime140_1.dll', 'msvcp140.dll', 'vcomp140.dll')) {
    $dll = Join-Path $env:WINDIR "System32\$name"
    if (-not (Test-Path -LiteralPath $dll)) { throw "Build machine is missing $name" }
    Copy-Item -LiteralPath $dll -Destination $llamaOutput -Force
    Copy-Item -LiteralPath $dll -Destination $pythonOutput -Force
}
Copy-Item -LiteralPath (Join-Path $AssetDirectory 'models') -Destination $OutputDirectory -Recurse
Copy-Item -LiteralPath (Join-Path $AssetDirectory 'licenses') -Destination $OutputDirectory -Recurse
Copy-Item -LiteralPath (Join-Path $projectRoot 'windows\assets-lightweight.json') -Destination $OutputDirectory
Copy-Item -LiteralPath (Join-Path $projectRoot 'windows\PORTABLE-README.txt') -Destination (Join-Path $OutputDirectory 'START-HERE.txt')
Copy-Item -LiteralPath (Join-Path $projectRoot 'windows\THIRD-PARTY-NOTICES.md') -Destination $OutputDirectory
& (Join-Path $PSScriptRoot 'verify-lightweight.ps1') -ApplicationDirectory $OutputDirectory
$archive = $OutputDirectory + '.zip'
if (Test-Path -LiteralPath $archive) { throw "Archive already exists: $archive" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($OutputDirectory, $archive, [IO.Compression.CompressionLevel]::Optimal, $true)
if ((Get-Item -LiteralPath $archive).Length -gt 800000000) { throw 'Package exceeds the 0.8 GB offline download budget; do not publish this build.' }
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($archive + '.sha256', "$hash  $([IO.Path]::GetFileName($archive))`n", [Text.Encoding]::ASCII)
Write-Output "Release ready: $archive"
