$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$env:TEMP=$PSScriptRoot
$env:TMP=$PSScriptRoot
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new(64,64)
$g=[Drawing.Graphics]::FromImage($b)
$g.SmoothingMode='AntiAlias'
$g.Clear([Drawing.Color]::FromArgb(104,82,229))
$g.DrawArc([Drawing.Pen]::new([Drawing.Color]::White,8),11,11,42,42,42,276)
$g.FillEllipse([Drawing.Brushes]::White,27,27,11,11)
$f=[IO.File]::Create("$PSScriptRoot\Studio.ico")
[Drawing.Icon]::FromHandle($b.GetHicon()).Save($f)
$f.Dispose()
$g.Dispose()
$b.Dispose()
& C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /lib:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Net.Http.dll,System.Security.dll,System.Web.Extensions.dll /codepage:65001 /target:winexe /win32icon:Studio.ico /out:COSStudio.exe Studio.cs Api.cs Tools.cs Flow.cs Review.cs Video.cs Lounge.cs
if($LASTEXITCODE){throw 'Build failed'}
$gate=Start-Process .\COSStudio.exe -ArgumentList '--test-video-review' -WindowStyle Hidden -Wait -PassThru
if($gate.ExitCode){throw 'Video review regression test failed'}
'Video review self-test passed'
$p=Start-Process .\COSStudio.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
if($p.ExitCode){throw 'Self-test failed'}
'GUI self-test passed'