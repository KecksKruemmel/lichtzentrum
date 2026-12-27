$ErrorActionPreference = 'Stop'
$ordner = "$env:LOCALAPPDATA\Programs\Lichtzentrum"
$exe = "$ordner\Lichtzentrum.exe"
if (Get-Process Lichtzentrum -ErrorAction SilentlyContinue) {
  Start-Process "$PSScriptRoot\bin\Lichtzentrum.exe" 'ende' -Wait
  Wait-Process Lichtzentrum -Timeout 5 -ErrorAction SilentlyContinue
}
$neu = -not (Test-Path $exe)
[void](New-Item $ordner -ItemType Directory -Force)
Copy-Item "$PSScriptRoot\bin\Lichtzentrum.exe" $exe -Force
if ($neu) { Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' Lichtzentrum "`"$exe`" --still" }
$shell = New-Object -ComObject WScript.Shell
$tisch = [Environment]::GetFolderPath('Desktop')
$start = [Environment]::GetFolderPath('Programs')
foreach ($v in @("$start\Lichtzentrum.lnk", ''), @("$tisch\Lichtzentrum.lnk", ''), @("$tisch\Licht an.lnk", 'an'), @("$tisch\Licht aus.lnk", 'aus')) {
  $l = $shell.CreateShortcut($v[0]); $l.TargetPath = $exe; $l.Arguments = $v[1]; $l.WorkingDirectory = $ordner; $l.Description = 'Lichtzentrum'; $l.Save()
}
Start-Process $exe '--still'
"installiert: $exe"
