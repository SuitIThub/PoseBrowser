# Backs up everything PoseBrowser Next touches before an in-game test:
#   plugins/HS2-Sandbox (all DLLs), config/com.hs2.sandbox (tags, groups, items, history, ...), UserData/studio/pose.
# Usage: powershell -File tools/backup-pb-data.ps1 [-GameRoot "D:\Honey Select"]
param([string]$GameRoot = "D:\Honey Select")
$ErrorActionPreference = "Stop"
$stamp = Get-Date -Format "yyyyMMdd-HHmm"
$dest = Join-Path $GameRoot "BepInEx\_backup\pb-data-$stamp"
$sources = @(
    @{ Name = "plugins-HS2-Sandbox"; Path = Join-Path $GameRoot "BepInEx\plugins\HS2-Sandbox" },
    @{ Name = "config-com.hs2.sandbox"; Path = Join-Path $GameRoot "BepInEx\config\com.hs2.sandbox" },
    @{ Name = "UserData-studio-pose"; Path = Join-Path $GameRoot "UserData\studio\pose" }
)
$failed = $false
foreach ($s in $sources) {
    if (-not (Test-Path $s.Path)) { Write-Host "MISSING source $($s.Path)"; $failed = $true; continue }
    $target = Join-Path $dest $s.Name
    robocopy $s.Path $target /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Write-Host "robocopy failed for $($s.Path) ($LASTEXITCODE)"; $failed = $true; continue }
    $a = (Get-ChildItem $s.Path -Recurse -File -Force | Measure-Object).Count
    $b = (Get-ChildItem $target -Recurse -File -Force | Measure-Object).Count
    Write-Host ("{0,-24} source {1,6}  copy {2,6}  {3}" -f $s.Name, $a, $b, $(if ($a -eq $b) { "OK" } else { "MISMATCH" }))
    if ($a -ne $b) { $failed = $true }
}
Write-Host "Backup: $dest"
if ($failed) { exit 1 }
