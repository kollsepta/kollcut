param([switch]$PackageOnly)
if(!$PackageOnly){throw "Unsigned candidate only. Use -PackageOnly."}
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem
Copy-Item ../LICENSE.md stage/LICENSE.md -Force
$items=@('KollCut.exe','START HERE.txt','LICENSE.md','Release notes.md','Components.txt','KollCut Beta 1.5.11.exe','engine/vulkan/Worker.exe','engine/vulkan/Worker.dll','engine/vulkan/Worker.deps.json','engine/vulkan/Worker.runtimeconfig.json')
$items+=Get-ChildItem stage/Notices -File | ForEach-Object {"Notices/"+$_.Name}
$dest=Join-Path $pwd 'KollCut-Beta-1.5.11-Windows-x64-UNSIGNED.zip'
$zip=[IO.Compression.ZipFile]::Open($dest,'Create')
try{
foreach($item in $items){
$target=if($item -like "engine/*" -or $item -like "KollCut Beta*"){"Runtime/$item"}else{$item}
$bytes=[IO.File]::ReadAllBytes((Resolve-Path "stage/$item"))
foreach($s in @([Text.Encoding]::ASCII.GetString($bytes),[Text.Encoding]::Unicode.GetString($bytes),[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1))){
if($item -notlike "Notices/*" -and $s -match "@gmail"){throw "Check $item"}
if($s -match '[a-z]:[\\/]Users[\\/]|AppData[\\/]|\.codex[\\/]'){throw "Check $item"}
}
$entry=$zip.CreateEntry("KollCut/$target")
$stream=$entry.Open()
try{$stream.Write($bytes,0,$bytes.Length)}finally{$stream.Dispose()}
}
}finally{$zip.Dispose()}
Get-FileHash $dest
[IO.Compression.ZipFile]::ExtractToDirectory($dest,(Join-Path $pwd 'unsigned1511'))


if(!$PackageOnly){& "$PSScriptRoot\PublishDesktop.ps1" -Archive $dest}


