$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
$c='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$s=(Get-Content .\LessonGuard.cs -Raw).Replace('[DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();','internal static IntPtr Simulated; static IntPtr GetForegroundWindow(){return Simulated;}').Replace('Process.GetProcessesByName("Antigravity")','new Process[0]')
if($s -match 'extern IntPtr GetForegroundWindow|Process.GetProcessesByName'){throw 'Isolation check failed'}
$s |Set-Content .\GuardNativeIsolated.cs -Encoding utf8
& "$c\csc.exe" /nologo /codepage:65001 /target:exe /out:WindowSample.exe /r:System.Windows.Forms.dll WindowSample.cs
if($LASTEXITCODE -ne 0){throw 'Sample compile failed'}
& "$c\csc.exe" /nologo /codepage:65001 /target:exe /out:GuardRun.exe "/lib:$c\WPF" /r:WindowsBase.dll GuardNativeIsolated.cs Signals.cs GuardRun.cs
if($LASTEXITCODE -ne 0){throw 'Harness compile failed'}
& .\GuardRun.exe
if($LASTEXITCODE -ne 0){throw 'Isolated native test failed'}
}finally{Pop-Location}
