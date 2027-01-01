$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$dir="Distribution\stage"
New-Item -ItemType Directory -Force "$dir/engine/vulkan"|Out-Null
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:Branding\Fox.ico /resource:Distribution\files.txt,files /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /out:Distribution\stage/KollCut.exe /r:System.Web.Extensions.dll src\LanguageCatalog.cs Distribution\Setup.cs
if($LASTEXITCODE){throw 'Compilation failed'}
Copy-Item 'KollCut Beta 1.7.1.exe' $dir
foreach($file in 'Worker.exe','Worker.dll','Worker.deps.json','Worker.runtimeconfig.json'){Copy-Item "Distribution\worker/$file" "$dir/engine/vulkan"}


