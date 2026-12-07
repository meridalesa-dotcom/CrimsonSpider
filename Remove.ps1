$ErrorActionPreference='Stop'
$dir=[IO.Path]::Combine([Environment]::GetFolderPath('LocalApplicationData'),'CrimsonSpider')
if ([IO.Path]::GetFullPath($PSScriptRoot) -ne $dir) {throw 'Unexpected application directory'}
try {
    $event=[Threading.EventWaitHandle]::OpenExisting('Local\CrimsonSpider.Stop')
    try {$null=$event.Set()} finally {$event.Dispose()}
} catch [Threading.WaitHandleCannotBeOpenedException] {}
$exe=Join-Path $dir 'CrimsonSpider.exe'
Get-Process -Name CrimsonSpider -ErrorAction SilentlyContinue | Where-Object Path -eq $exe | ForEach-Object {if(!$_.WaitForExit(6000)){throw 'Close Crimson Spider before uninstalling.'}}
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name CrimsonSpider -ErrorAction SilentlyContinue
foreach($file in 'CrimsonSpider.exe','mode.txt','CrimsonSpider.exe.new','Remove.ps1.new','Remove.ps1'){
    $path=Join-Path $dir $file
    if(Test-Path -LiteralPath $path){Remove-Item -LiteralPath $path}
}
Remove-Item -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CrimsonSpider' -ErrorAction SilentlyContinue
if (!(Get-ChildItem -LiteralPath $dir -Force)){[IO.Directory]::Delete($dir)}
