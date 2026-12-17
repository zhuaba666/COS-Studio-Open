$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& "$PSScriptRoot\build.ps1"
$framework="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
foreach($case in @('Tests','Integration')){
 $source=if($case -eq 'Tests'){'Test.cs'}else{'Integration.cs'}
 $script=if($case -eq 'Tests'){'mock.py'}else{'integration.py'}
 & "$framework\csc.exe" /nologo "/lib:$framework\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Net.Http.dll,System.Security.dll,System.Web.Extensions.dll,System.Drawing.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll /codepage:65001 "/main:$case" "/out:$case.exe" Studio.cs Api.cs Tools.cs Flow.cs Review.cs Video.cs Lounge.cs $source
 if($LASTEXITCODE){throw 'Test compilation failed'}
 python -B $script
 if($LASTEXITCODE){throw "Test failed $case"}
}
