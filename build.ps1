param([switch]$LiveReadOnly)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
New-Item -Path 'dist' -ItemType Directory -Force | Out-Null
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("/r:$fw\WPF\WindowsBase.dll","/r:$fw\WPF\PresentationCore.dll","/r:$fw\WPF\PresentationFramework.dll","/r:$fw\System.Xaml.dll")
& "$fw\csc.exe" /nologo /platform:x64 /optimize+ /target:winexe /win32icon:P5T.ico /out:dist\P5T-Trainer.exe @refs /resource:P5T.ico,P5T.ico /resource:Panel.xaml,Panel.xaml Engine.cs Panel.cs
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
& "$fw\csc.exe" /nologo /platform:x64 /out:dev\Checks.exe /main:Check @refs /resource:P5T.ico,P5T.ico /resource:Panel.xaml,Panel.xaml Engine.cs Panel.cs dev\Checks.cs dev\UIChecks.cs
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
if($LiveReadOnly){ & .\dev\Checks.exe --live-read-only } else { & .\dev\Checks.exe }
exit $LASTEXITCODE
