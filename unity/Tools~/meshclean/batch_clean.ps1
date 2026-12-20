<#
.SYNOPSIS
  Clean every .glb .gltf .obj .fbx in a folder with Blender 4.2 and write Unity-ready .fbx files.

.DESCRIPTION
  PowerShell front end for batch_clean.py (same folder), which runs clean_mesh.py headless in Blender once per file
  and prints a clean / flagged / failed summary. Defaults:
    input   unity\Tools~\meshclean\raw_assets\
    output  unity\Assets\Models\Cleaned\
  Needs Python 3.8+ (py launcher or python on PATH) and Blender 4.2 LTS (found automatically in
  C:\Program Files\Blender Foundation\Blender 4.2\, or pass -Blender / set $env:BLENDER).
  Exit code: 0 when nothing failed; 1 when a file failed (or was flagged, with -Strict); 2 when Blender is missing.

.EXAMPLE
  pwsh -File unity\Tools~\meshclean\batch_clean.ps1
.EXAMPLE
  pwsh -File unity\Tools~\meshclean\batch_clean.ps1 -GenerateLods
.EXAMPLE
  pwsh -File unity\Tools~\meshclean\batch_clean.ps1 -Remesh -VoxelSize 0.02 -ReprojectTextures -GenerateLods
.EXAMPLE
  pwsh -File unity\Tools~\meshclean\batch_clean.ps1 -InputDir D:\downloads\kitbash -Blender "D:\Blender 4.2\blender.exe"
#>
param(
  [string]$InputDir,
  [string]$OutputDir,
  [string]$Blender,
  [switch]$Remesh,
  [double]$VoxelSize = 0.01,
  [switch]$ReprojectTextures,
  [switch]$GenerateLods,
  [ValidateSet("fbx", "glb")][string]$Format = "fbx",
  [int]$Jobs = 0,
  [double]$MergeDistance = 0.0001,
  [double]$SmoothAngle = 30,
  [int]$MaxHoleSides = 32,
  [int]$BakeSize = 2048,
  [switch]$NoFillHoles,
  [switch]$Strict
)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$script = Join-Path $here "batch_clean.py"

$python = $null
foreach ($cand in @("py", "python", "python3")) {
  if (Get-Command $cand -ErrorAction SilentlyContinue) { $python = $cand; break }
}
if (-not $python) { Write-Error "Python 3 not found (install it from python.org or the Microsoft Store)."; exit 2 }

$inv = [System.Globalization.CultureInfo]::InvariantCulture   # 0.01, never 0,01, on any Windows locale
$argv = @()
if ($python -eq "py") { $argv += "-3" }
$argv += @($script, "--format", $Format,
  "--voxel-size", $VoxelSize.ToString($inv),
  "--merge-distance", $MergeDistance.ToString($inv),
  "--smooth-angle", $SmoothAngle.ToString($inv),
  "--max-hole-sides", "$MaxHoleSides",
  "--bake-size", "$BakeSize")
if ($InputDir)          { $argv += @("--input", $InputDir) }
if ($OutputDir)         { $argv += @("--output", $OutputDir) }
if ($Blender)           { $argv += @("--blender", $Blender) }
if ($Jobs -gt 0)        { $argv += @("--jobs", "$Jobs") }
if ($Remesh)            { $argv += "--remesh" }
if ($ReprojectTextures) { $argv += "--reproject-textures" }
if ($GenerateLods)      { $argv += "--generate-lods" }
if ($NoFillHoles)       { $argv += "--no-fill-holes" }
if ($Strict)            { $argv += "--strict" }

& $python @argv
exit $LASTEXITCODE
