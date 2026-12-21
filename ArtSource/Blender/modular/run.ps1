param([Parameter(Mandatory)][string]$Script, [string]$Blend = "", [Parameter(ValueFromRemainingArguments)][string[]]$Rest)
# Runs one modular-character script in background Blender. Example:
#   .\run.ps1 build_body.py -Blend ..\out\Kaito.blend  <args passed to the script>
$launcher = "$env:LOCALAPPDATA\Microsoft\WindowsApps\blender-launcher.exe"
$a = @("-b", "--factory-startup")
if ($Blend) { $a = @("-b", "`"$((Resolve-Path $Blend).Path)`"") }
$a += @("-P", "`"$PSScriptRoot\$Script`"", "--") + ($Rest | ForEach-Object { "`"$_`"" })
$p = Start-Process -FilePath $launcher -ArgumentList $a -Wait -PassThru -NoNewWindow
"exit $($p.ExitCode)"
