# Builds the Drive Impact paint meshes and masks, three Blender processes at a time.
#   .\run.ps1            everything
#   .\run.ps1 strokes    one group (groups below, or a comma list of parts)
param([string[]]$Groups = @("strokes,burst,textures", "splash1,splash2,blot", "splash3,splash4,splash5"))
$root = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$launcher = "$env:LOCALAPPDATA\Microsoft\WindowsApps\blender-launcher.exe"
$preview = "$PSScriptRoot\out"
New-Item -ItemType Directory -Force $preview | Out-Null
Get-ChildItem $preview -Filter *.done | Remove-Item
foreach ($g in $Groups) {
    $log = "$preview\log_" + ($g -split ",")[0] + ".txt"
    $a = "-b --factory-startup -P `"$PSScriptRoot\drive_impact.py`" --log-file `"$log`" -- $g `"$root\Assets\_Project\Art\VFX\Meshes\DriveImpact`" `"$root\Assets\_Project\Art\VFX\Textures`" `"$preview`""
    Start-Process $launcher -ArgumentList $a -WindowStyle Hidden -RedirectStandardOutput "$log.out" -RedirectStandardError "$log.err"
}
$want = ($Groups -join ",") -split ","
$until = (Get-Date).AddSeconds(100)
$started = Get-Date
while ((Get-Date) -lt $until -and ($want | Where-Object { -not (Test-Path "$preview\$_.done") })) {
    Start-Sleep -Milliseconds 500
    # Blender gone without finishing: it crashed
    if (((Get-Date) - $started).TotalSeconds -gt 8 -and -not (Get-Process blender -ErrorAction SilentlyContinue)) { break }
}
foreach ($p in $want) { "$p $(if (Test-Path "$preview\$p.done") { Get-Content "$preview\$p.done" -Raw } else { 'MISSING' })" }
