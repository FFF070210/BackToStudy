param([switch]$Browser)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$t=Join-Path $root ('checks-'+[Guid]::NewGuid().ToString('N').Substring(0,7))
New-Item -ItemType Directory -Force -Path $t | Out-Null
Copy-Item -Path "$PSScriptRoot\*" -Destination $t -Recurse
foreach($file in 'WebGuard','LaunchLink.cs','LaunchLink','LessonCards.cs','Store.cs','HubNotes.cs','ChatIndex.cs','LessonEngine.cs','BrowserGate.cs','LessonGuard.cs','Signals.cs','Hook.cs','Bridge.cs','示例闪卡.md','示例闪卡.json'){Copy-Item -LiteralPath "$root\$file" -Destination $t -Recurse}
Push-Location -LiteralPath $t
try{
$csc='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
function Invoke-ReviewCheck([string]$Name,[string[]]$Sources,[string[]]$Extra=@()){
 & $csc /nologo /codepage:65001 /r:System.Web.Extensions.dll /target:exe "/out:$Name.exe" @Extra @Sources
 if($LASTEXITCODE){throw "Compilation failed for $Name"}
 & ".\$Name.exe"
 if($LASTEXITCODE){throw "Check failed in $Name"}
}
Invoke-ReviewCheck "LessonTests" @('LessonEngine.cs','LessonTests.cs','Store.cs','HubNotes.cs','LessonCards.cs')
Invoke-ReviewCheck "HubTests" @('HubTests.cs','LessonEngine.cs','Store.cs','HubNotes.cs','ChatIndex.cs','LessonCards.cs')
Invoke-ReviewCheck "CardImportTests" @('CardImportTests.cs','LessonCards.cs')
& $csc /nologo /target:winexe /codepage:65001 /optimize+ /r:System.Web.Extensions.dll /out:StudyHook.exe Hook.cs
if($LASTEXITCODE){throw "Hook build failed"}
Invoke-ReviewCheck "ExtraTests" @('ExtraTests.cs','LessonEngine.cs','Store.cs','HubNotes.cs','LessonCards.cs','Bridge.cs') @('/resource:StudyHook.exe,StudyHook.exe')
& .\GuardRunMock.ps1
if($LASTEXITCODE){throw 'Window guard tests failed'}
& .\TestWindow.ps1
& $csc /nologo /target:winexe /codepage:65001 /define:LINK_TEST /platform:x64 /r:System.Windows.Forms.dll /out:AntigravityLink.exe LaunchLink.cs LaunchLink\Watcher.cs Signals.cs
if($LASTEXITCODE){throw 'Isolated startup helper build failed'}
Invoke-ReviewCheck 'LinkTests' @('LinkTests.cs','LaunchLink.cs') @('/r:System.Windows.Forms.dll','/define:LINK_TEST','/platform:x64')
if($Browser){
 New-Item -ItemType Directory -Force -Path preview | Out-Null
 foreach($f in 'BrowserGate.cs','WebGuard\manifest.json','WebGuard\worker.js'){
   (Get-Content -LiteralPath $f -Raw).Replace('37261','37863') | Set-Content -LiteralPath $f -Encoding utf8
 }
 & $csc /nologo /codepage:65001 /target:exe /out:GateProbe.exe GateProbe.cs BrowserGate.cs
 if($LASTEXITCODE){throw 'Gate build failed'}
 node gate-test.cjs
 if($LASTEXITCODE){throw 'Browser tests failed'}
}
}finally{Pop-Location}


