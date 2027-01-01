param([switch]$ShortcutOnly,[switch]$BuildOnly,[switch]$PublicBuild)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$appName = 'KollCut Beta 1.7.1.exe'
$brand='Fox'
$flags='/define:PUBLIC_BUILD'
if (!$PublicBuild) {
 $appName='KollCut.Dev 1.7.1.exe'
 $brand='Dev'
 $flags='/define:DEV_BUILD'
}
$icons=foreach($key in @('Septa','Red','Silver','Fox',$brand) | Select-Object -Unique){"/resource:Branding\$key.ico,$key.ico"}
if (!$ShortcutOnly) {
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe $flags "/win32icon:Branding\$brand.ico" @icons /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll /platform:x64 /r:System.Web.Extensions.dll "/out:$appName" src\Compatibility.cs src\Engine.cs src\App.cs src\Sound.cs src\Timeline.cs src\Movie.cs src\Tracks.cs src\Workspace.cs src\Monitor.cs src\Style.cs src\Jobs.cs src\Stream.cs src\Sources.cs src\Composition.cs src\Layers.cs src\Events.cs src\OverlayAudio.cs src\Preview.cs src\Recovery.cs src\Conform.cs src\Sequence.cs src\Lane.cs src\Modes.cs src\Desk.cs src\Split.cs src\RowSizing.cs src\Selection.cs src\TabMotion.cs src\Recognition.cs src\Captions.cs src\CaptionEditor.cs src\Import12.cs src\Gpu.cs src\Mix12.cs src\Ripple.cs src\ClipRows.cs src\Beta123.cs src\Hardware.cs src\MusicTiming.cs src\GroupEdit.cs src\SourceStudio.cs src\MainSwap.cs src\Speakers.cs src\SubtitleTools.cs src\SubtitleOptions.cs src\Audio141.cs src\Edit141.cs src\Joined.cs src\Beta145.cs src\Creative.cs src\Design.cs src\MotionEditor.cs src\VisualTools.cs src\Appearance.cs src\HelpCenter.cs src\Logo.cs src\LanguageCatalog.cs src\Languages.cs src\Translation.cs src\Multicaptions.cs src\DarkScroll.cs src\Updates.cs src\UpdateDialog.cs src\Effects170.cs src\Subject170.cs src\Replay170.cs
if($LASTEXITCODE){throw 'Build failed'}
}
$exe = Get-Item -LiteralPath (Join-Path $PSScriptRoot $appName)
if (!$exe.Length) { throw 'Empty KollCut executable' }
if ($BuildOnly -or $PublicBuild) { return }
$homeDir = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'KollCut'
New-Item -ItemType Directory -Force -Path $homeDir | Out-Null
$path = Join-Path $homeDir 'KollCut.Dev.lnk'
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($path)
$link.TargetPath = $exe.FullName
$link.WorkingDirectory = $PSScriptRoot
$link.Arguments = ''
$chosen='Fox'
$settings=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'KollCut\Editor123.json'
if(Test-Path -LiteralPath $settings){
 try{
  $pref=Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json
  if($pref.SeptaRed){$chosen='Red'}
  if($pref.SilverStrip){$chosen='Silver'}
  if($pref.LogoId -in 1,2,3,4,5){$chosen=@('','Septa','Red','Silver','Fox','Dev')[[int]$pref.LogoId]}
 }catch{}
}
$link.IconLocation = "$(Join-Path $PSScriptRoot "Branding\$chosen.ico"),0"
$link.Description = $exe.BaseName
$link.Save()
$check = $shell.CreateShortcut($path)
if (!(Test-Path -LiteralPath $path) -or $check.TargetPath -ne $exe.FullName -or $check.WorkingDirectory -ne $PSScriptRoot) {
    throw 'Desktop shortcut verification failed'
}
Write-Output "$path -> $($check.TargetPath)"



