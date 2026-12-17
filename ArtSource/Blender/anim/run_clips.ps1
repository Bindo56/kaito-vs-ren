param(
    [string]$Blend = "$PSScriptRoot\..\out\Kaito.blend",
    [string]$Out = "$PSScriptRoot\out",
    [string]$FbxDir = "$PSScriptRoot\..\..\..\Assets\_Project\Art\Animations\Shared",
    [string]$Module = "clips_basic",
    [switch]$NoPreview
)
# Builds the clips in background Blender (Store install launches through blender-launcher).
$launcher = "$env:LOCALAPPDATA\Microsoft\WindowsApps\blender-launcher.exe"
$args = @("-b", "`"$Blend`"", "--factory-startup", "-P", "`"$PSScriptRoot\build_clips.py`"", "--", "`"$Out`"", "`"$FbxDir`"", $Module)
if ($NoPreview) { $args += "--no-preview" }
$p = Start-Process -FilePath $launcher -ArgumentList $args -Wait -PassThru -NoNewWindow
"exit $($p.ExitCode)"
