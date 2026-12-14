$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if(!(Test-Path $csc)){$csc="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"}
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /win32icon:HolidaySpider.ico /resource:HolidaySpider.ico,tray /resource:SpiderAtlas.png,spider /out:CrimsonSpider.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll App.cs Spider.cs Desktop.cs Winter.cs WinterArt.cs Den.cs SceneTests.cs
if($LASTEXITCODE){throw 'Application build failed'}
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /win32icon:HolidaySpider.ico /out:CrimsonSpider-Setup.exe /resource:CrimsonSpider.exe,app /resource:Remove.ps1,remove /r:System.Windows.Forms.dll Setup.cs
if($LASTEXITCODE){throw 'Installer build failed'}

