$ErrorActionPreference='Stop'
$source=Get-Content -LiteralPath '.\LessonGuard.cs' -Raw
$source=$source.Substring(0,$source.IndexOf('        [DllImport(')).Replace('Process.GetProcessesByName("Antigravity")','new Process[0]')
$source+=(Get-Content -LiteralPath .\GuardMock.txt -Raw)
if($source -match 'DllImport'){throw 'Native API unexpectedly present.'}
$source|Set-Content -LiteralPath .\GuardMock.cs -Encoding utf8
$f='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
& "$f\csc.exe" /nologo /langversion:5 /codepage:65001 /target:exe '/out:.\GuardMock.exe' "/lib:$f\WPF" /r:WindowsBase.dll .\GuardMock.cs
if($LASTEXITCODE -eq 0){ & .\GuardMock.exe }

