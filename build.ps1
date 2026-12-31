param([switch]$ShortcutOnly,[switch]$BuildOnly,[switch]$PublicBuild)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$appName = 'KollCut Beta 1.5.11.exe'
$brand='Fox'
$flags='/define:PUBLIC_BUILD'
if (!$PublicBuild) {
 $appName='KollCut.Dev 1.5.11.exe'
 $brand='Dev'
 $flags='/define:DEV_BUILD'
}
$icons=foreach($key in @('Septa','Red','Silver','Fox',$brand) | Select-Object -Unique){"/resource:Branding\$key.ico,$key.ico"}
if (!$ShortcutOnly) {
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe $flags "/win32icon:Branding\$brand.ico" @icons /r:Microsoft.CSharp.dll /platform:x64 /r:System.Web.Extensions.dll "/out:$appName" Compatibility.cs Engine.cs App.cs Sound.cs Timeline.cs Movie.cs Tracks.cs Workspace.cs Monitor.cs Style.cs Jobs.cs Stream.cs Sources.cs Composition.cs Layers.cs Events.cs OverlayAudio.cs Preview.cs Recovery.cs Conform.cs Sequence.cs Lane.cs Modes.cs Desk.cs Split.cs RowSizing.cs Selection.cs TabMotion.cs Recognition.cs Captions.cs CaptionEditor.cs Import12.cs Gpu.cs Mix12.cs Ripple.cs ClipRows.cs Beta123.cs Hardware.cs MusicTiming.cs GroupEdit.cs SourceStudio.cs MainSwap.cs Speakers.cs SubtitleTools.cs SubtitleOptions.cs Audio141.cs Edit141.cs Joined.cs Beta145.cs Creative.cs Design.cs MotionEditor.cs VisualTools.cs Appearance.cs HelpCenter.cs Logo.cs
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


