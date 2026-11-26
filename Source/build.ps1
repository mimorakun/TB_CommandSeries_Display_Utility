param([string]$OutputDirectory = (Join-Path $PSScriptRoot '../Build'))
$ErrorActionPreference = 'Stop'
# Keep the embedded editor pages in sync with their readable CSS/JavaScript sources.
foreach ($studioName in @('kb7-background','mouse-display-studio')) {
    $studioPagePath = Join-Path $PSScriptRoot ('Web/' + $studioName + '.html')
    $studioPage = [System.IO.File]::ReadAllText($studioPagePath)
    $studioStyle = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot ('Web/' + $studioName + '.css')))
    $studioScript = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot ('Web/' + $studioName + '.js')))
    if ($studioName -eq 'kb7-background') { $studioScript = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Web/window-grid.js')) + [Environment]::NewLine + $studioScript }
    $studioPage = [regex]::Replace($studioPage, '<style>[\s\S]*?</style>', [System.Text.RegularExpressions.MatchEvaluator]{param($match) '<style>' + $studioStyle + '</style>'})
    $studioPage = [regex]::Replace($studioPage, '<script>[\s\S]*?</script>', [System.Text.RegularExpressions.MatchEvaluator]{param($match) '<script>' + $studioScript + '</script>'})
    $studioPage = $studioPage.Replace("`r`n", "`n").Replace("`r", "`n")
    [System.IO.File]::WriteAllText($studioPagePath, $studioPage, (New-Object System.Text.UTF8Encoding($false)))
}


$taskCompiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (-not (Test-Path -LiteralPath $taskCompiler)) { throw '.NET Framework 4 の64ビットコンパイラーが見つかりません。' }
$taskOutput = [System.IO.Path]::GetFullPath($OutputDirectory)
$taskLibrary = Join-Path $taskOutput 'lib'
New-Item -ItemType Directory -Force -Path $taskLibrary | Out-Null
$taskModules = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'modules.json') -Raw | ConvertFrom-Json
$taskFramework = @('/reference:System.Security.dll','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll','/reference:System.Web.Extensions.dll','/reference:System.IO.Compression.dll')
foreach ($taskWpf in @('UIAutomationClient.dll','UIAutomationTypes.dll','WindowsBase.dll')) { $taskFramework += '/reference:' + (Join-Path $env:WINDIR ('Microsoft.NET/Framework64/v4.0.30319/WPF/' + $taskWpf)) }
foreach ($taskModule in $taskModules.PSObject.Properties) {
    $taskName = $taskModule.Name
    $taskDescription = $taskModule.Value
    $taskArguments = @('/nologo','/codepage:65001','/target:library','/platform:x64','/optimize+',('/out:' + (Join-Path $taskLibrary ($taskName + '.dll')))) + $taskFramework
    foreach ($taskDependency in $taskDescription.Depends) { $taskArguments += '/reference:' + (Join-Path $taskLibrary ($taskDependency + '.dll')) }
    if ($taskName -eq 'DisplayDesk.Desktop') { foreach ($taskSdk in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll')) { $taskArguments += '/reference:' + (Join-Path $PSScriptRoot ('vendor/' + $taskSdk)) } }
    foreach ($taskResource in $taskDescription.Resources) { $taskArguments += '/resource:' + (Join-Path $PSScriptRoot $taskResource.Path) + ',' + $taskResource.Name }
    $taskArguments += (Join-Path $PSScriptRoot 'AssemblyAccess.cs')
    foreach ($taskSource in $taskDescription.Sources) { $taskArguments += Join-Path $PSScriptRoot $taskSource }
    & $taskCompiler @taskArguments
    if ($LASTEXITCODE -ne 0) { throw ('ライブラリのビルドに失敗しました: ' + $taskName) }
    Write-Output ('作成しました: ' + $taskName + '.dll')
}
$taskLauncherArguments = @('/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+',('/out:' + (Join-Path $taskOutput 'DisplayDesk.exe')),('/reference:' + (Join-Path $taskLibrary 'DisplayDesk.Desktop.dll')),(Join-Path $PSScriptRoot 'AssemblyAccess.cs'),(Join-Path $PSScriptRoot 'Launcher.cs'))
& $taskCompiler @taskLauncherArguments
if ($LASTEXITCODE -ne 0) { throw '起動アプリのビルドに失敗しました。' }
$taskCpuArguments = @('/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+',('/out:' + (Join-Path $taskOutput 'DeviceDesk-CPU-Host.exe')),('/win32manifest:' + (Join-Path $PSScriptRoot 'CpuTemperatureHost.manifest')),('/reference:' + (Join-Path $taskLibrary 'DisplayDesk.Sensors.dll')),('/reference:' + (Join-Path $taskLibrary 'DisplayDesk.Foundation.dll')),'/reference:System.Windows.Forms.dll','/reference:System.Web.Extensions.dll',(Join-Path $PSScriptRoot 'AssemblyAccess.cs'),(Join-Path $PSScriptRoot 'CpuTemperatureEntry.cs'))
& $taskCompiler @taskCpuArguments
if ($LASTEXITCODE -ne 0) { throw 'CPU温度補助のビルドに失敗しました。' }
foreach ($taskConfig in @('DisplayDesk.exe.config','DeviceDesk-CPU-Host.exe.config')) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $taskConfig) -Destination (Join-Path $taskOutput $taskConfig) -Force }
foreach ($taskSdk in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll')) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('vendor/' + $taskSdk)) -Destination (Join-Path $taskLibrary $taskSdk) -Force }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'vendor/WebView2Loader.dll') -Destination (Join-Path $taskOutput 'WebView2Loader.dll') -Force
Write-Output ('分離版を作成しました: ' + $taskOutput)
