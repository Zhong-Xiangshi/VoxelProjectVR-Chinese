$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $scriptDir
$gameDir = Split-Path -Parent $rootDir
$managedDir = Join-Path $gameDir "Voxel Project_Data\Managed"
$bepCoreDir = Join-Path $rootDir "Patch\BepInEx\core"
$outDir = Join-Path $rootDir "Patch\BepInEx\plugins\VoxelProjectChinese"

New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# Locate Roslyn csc.exe or Framework64 csc.exe
$csc = "C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
if (!(Test-Path $csc)) {
    $csc = Get-ChildItem "C:\Program Files*\Microsoft Visual Studio" -Recurse -Filter "csc.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
}
if (!$csc -or !(Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
}
Write-Host "Using compiler: $csc"

$refs = @(
    (Join-Path $managedDir "mscorlib.dll"),
    (Join-Path $managedDir "netstandard.dll"),
    (Join-Path $managedDir "System.dll"),
    (Join-Path $managedDir "System.Core.dll"),
    (Join-Path $managedDir "Newtonsoft.Json.dll"),
    (Join-Path $managedDir "UnityEngine.dll"),
    (Join-Path $managedDir "UnityEngine.CoreModule.dll"),
    (Join-Path $managedDir "UnityEngine.TextRenderingModule.dll"),
    (Join-Path $managedDir "UnityEngine.TextCoreFontEngineModule.dll"),
    (Join-Path $managedDir "UnityEngine.TextCoreTextEngineModule.dll"),
    (Join-Path $managedDir "UnityEngine.UI.dll"),
    (Join-Path $managedDir "Unity.TextMeshPro.dll"),
    (Join-Path $bepCoreDir "BepInEx.dll"),
    (Join-Path $bepCoreDir "0Harmony.dll")
)

$argsList = @(
    "/target:library",
    "/nostdlib+",
    "/noconfig",
    "/optimize+",
    "/langversion:latest",
    "/out:$(Join-Path $outDir 'VoxelProjectChinese.dll')"
)

foreach ($r in $refs) {
    if (Test-Path $r) {
        $argsList += "/r:$r"
    } else {
        Write-Warning "Optional reference not found: $r"
    }
}

$argsList += (Join-Path $scriptDir "VoxelProjectChinesePlugin.cs")

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}
Write-Host "Build succeeded: $(Join-Path $outDir 'VoxelProjectChinese.dll')"
