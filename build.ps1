param([string]$Out,[switch]$QA,[switch]$ReuseHook)
$ErrorActionPreference="Stop"
if(!$Out){$Out=Join-Path $PSScriptRoot 'dist'}
$Out=[IO.Path]::GetFullPath($Out)
Push-Location -LiteralPath $PSScriptRoot
try{
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$frame=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$compiler=Join-Path $frame 'csc.exe'
if($ReuseHook){
    if(!(Test-Path -LiteralPath .\StudyHook.exe -PathType Leaf)){throw 'The original StudyHook.exe is required for -ReuseHook'}
}else{
    & $compiler /nologo /target:winexe /codepage:65001 /optimize+ /r:System.Web.Extensions.dll /out:StudyHook.exe Hook.cs
    if($LASTEXITCODE){throw 'StudyHook build failed'}
}
& $compiler /nologo /target:winexe /langversion:5 /codepage:65001 /platform:x64 /optimize+ /win32icon:Review.ico /win32manifest:App.manifest /r:System.Windows.Forms.dll "/out:$Out\AntigravityLink.exe" LaunchLink.cs LaunchLink\Watcher.cs Signals.cs
if($LASTEXITCODE){throw 'AntigravityLink build failed'}
$opts=@('/nologo','/target:winexe','/langversion:5','/codepage:65001','/optimize+','/platform:x64','/win32manifest:App.manifest','/win32icon:Review.ico','/resource:StudyHook.exe,StudyHook.exe',"/lib:$frame\WPF,lib",'/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Wpf.dll')
Get-ChildItem -LiteralPath ui -File | ForEach-Object { $opts += "/resource:$($_.FullName),$($_.Name)" }
if($QA){$opts+='/define:QA';$name='QA3.exe'}else{$name='回到这题3.0.exe'}
$files=Get-ChildItem -File -Filter '*.cs' | Where-Object Name -ne 'Hook.cs' | ForEach-Object FullName
& $compiler @opts "/out:$Out\$name" @files
if($LASTEXITCODE){throw 'Application build failed'}
Copy-Item -Path lib\* -Destination $Out -Force
Copy-Item -LiteralPath WebGuard -Destination $Out -Recurse -Force
}finally{Pop-Location}
