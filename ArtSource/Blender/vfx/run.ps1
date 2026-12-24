# Builds the paint meshes and masks of the graffiti effects, three Blender processes at a time.
#   .\run.ps1            everything
#   .\run.ps1 strokes    one group (groups below, or a comma list of parts); parts named rush_ are the Drive Rush, hit_ the hit sparks, fire_ the fire kit, text_ the letters, ki_ the ki kit, move_ parry, dust, K.O. and mist
param([string[]]$Groups = @("strokes,burst,textures", "splash1,splash2,blot", "splash3,splash4,splash5", "rush_strokes,rush_cloud,rush_splat", "hit_flick,hit_splash,hit_lines", "hit_streak,hit_guard,hit_half,hit_smear", "fire_ball", "fire_trail,fire_lick,fire_wisp", "fire_burst,fire_splash", "fire_guard,fire_fade,fire_floor,fire_textures", "text_letters", "text_plates", "ki_ball", "ki_trail,ki_gather", "ki_burst,ki_splash", "ki_guard,ki_fade,ki_floor", "fire_rise", "fire_swirl", "fire_limb,fire_foot", "ki_rise", "ki_swirl", "ki_limb,ki_foot", "fire_storm", "ki_storm,ki_wisp", "move_parry,move_mist", "move_ko", "move_land,move_fall"))
$root = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$launcher = "$env:LOCALAPPDATA\Microsoft\WindowsApps\blender-launcher.exe"
$preview = "$PSScriptRoot\out"
New-Item -ItemType Directory -Force $preview | Out-Null
Get-ChildItem $preview -Filter *.done | Remove-Item
foreach ($g in $Groups) {
    $script, $folder = if ($g -like "rush_*") { "drive_rush.py", "DriveRush" } elseif ($g -like "hit_*") { "hit_sparks.py", "HitSparks" } elseif ($g -like "fire_*") { "fire.py", "Fire" } elseif ($g -like "ki_*") { "ki.py", "Ki" } elseif ($g -like "move_*") { "moves.py", "Moves" } elseif ($g -like "text_*") { "lettering.py", "Lettering" } else { "drive_impact.py", "DriveImpact" }
    $log = "$preview\log_" + ($g -split ",")[0] + ".txt"
    $a = "-b --factory-startup -P `"$PSScriptRoot\$script`" --log-file `"$log`" -- $g `"$root\Assets\_Project\Art\VFX\Meshes\$folder`" `"$root\Assets\_Project\Art\VFX\Textures`" `"$preview`""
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
