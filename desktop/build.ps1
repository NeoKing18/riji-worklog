$ErrorActionPreference = 'Stop'
$desktopRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot    = Split-Path -Parent $desktopRoot

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
  throw "未找到 .NET Framework 4.x 编译器：$csc"
}

$sdkDir = Join-Path $desktopRoot 'sdk'
$wvDir  = Join-Path $sdkDir 'wv2'
$wvCore = Join-Path $wvDir 'lib\net462\Microsoft.Web.WebView2.Core.dll'
$wvWin  = Join-Path $wvDir 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'
$wvNat  = Join-Path $wvDir 'runtimes\win-x64\native\WebView2Loader.dll'

# Auto-download official Microsoft WebView2 SDK if not present locally
if (-not (Test-Path $wvCore) -or -not (Test-Path $wvWin) -or -not (Test-Path $wvNat)) {
  Write-Host 'Downloading official Microsoft.Web.WebView2 SDK (1.0.2903.40)...'
  New-Item -ItemType Directory -Path $sdkDir -Force | Out-Null
  $nupkg = Join-Path $sdkDir 'webview2.zip'
  Invoke-WebRequest -Uri 'https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/1.0.2903.40' -OutFile $nupkg -TimeoutSec 60
  Expand-Archive -Path $nupkg -DestinationPath $wvDir -Force
}

$ico    = Join-Path $desktopRoot 'assets\app.ico'
$appPng = Join-Path $desktopRoot 'assets\app-icon-128.png'
$nkLogo = Join-Path $desktopRoot 'assets\logo-128.png'
$html   = Join-Path $repoRoot 'web\worklog.html'
$appSrc = Join-Path $desktopRoot 'src\Program.cs'
$setSrc = Join-Path $desktopRoot 'src\Setup.cs'
$dist   = Join-Path $desktopRoot 'dist'
$appExe = Join-Path $dist '日迹工作日志.exe'
$setExe = Join-Path $dist '日迹工作日志_安装包_v1.1.exe'

New-Item -ItemType Directory -Path $dist -Force | Out-Null

# 1. Build main desktop application EXE
& $csc `
  /nologo `
  /target:winexe `
  /platform:x64 `
  /optimize+ `
  /utf8output `
  /out:$appExe `
  /win32icon:$ico `
  /r:System.dll `
  /r:System.Core.dll `
  /r:System.Drawing.dll `
  /r:System.Windows.Forms.dll `
  /r:System.Web.Extensions.dll `
  /r:$wvCore `
  /r:$wvWin `
  /res:"$html,worklog.html" `
  /res:"$wvCore,Microsoft.Web.WebView2.Core.dll" `
  /res:"$wvWin,Microsoft.Web.WebView2.WinForms.dll" `
  /res:"$wvNat,WebView2Loader.dll" `
  $appSrc

if ($LASTEXITCODE -ne 0) { throw "App build failed with code $LASTEXITCODE" }

# 2. Build Windows Setup Installer EXE
& $csc `
  /nologo `
  /target:winexe `
  /platform:x64 `
  /optimize+ `
  /utf8output `
  /out:$setExe `
  /win32icon:$ico `
  /r:System.dll `
  /r:System.Core.dll `
  /r:System.Drawing.dll `
  /r:System.Windows.Forms.dll `
  /res:"$appExe,app_payload.exe" `
  /res:"$appPng,app_icon.png" `
  /res:"$nkLogo,neoking_logo.png" `
  $setSrc

if ($LASTEXITCODE -ne 0) { throw "Setup build failed with code $LASTEXITCODE" }

foreach ($f in @($appExe, $setExe)) {
  $fi = Get-Item $f
  Write-Host ("Built: {0} ({1:N2} MB)" -f $fi.FullName, ($fi.Length / 1MB))
}
