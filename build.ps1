param(
    [Parameter(Mandatory)][string]$GameRoot,
    [Parameter(Mandatory)][string]$KeelLibrary,
    [switch]$Legacy,
    [string]$Module,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'artifacts')
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'Sea Power_Data/Managed'
$references = foreach ($name in ('mscorlib netstandard System System.Core UnityEngine UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.AudioModule UnityEngine.ParticleSystemModule Unity.Mathematics Unity.Entities Unity.Collections Noesis.NoesisGUI UniRx Seapower-Scripts CommunityToolkit.Mvvm' -split ' ')) {
    Join-Path $managed "$name.dll"
}
$references += @("$GameRoot/BepInEx/core/BepInEx.dll", "$GameRoot/BepInEx/core/0Harmony.dll", $KeelLibrary)
$flags = @('/noconfig','/nologo','/nostdlib+','/target:library','/optimize+')
foreach ($ref in $references) { $flags += '/reference:' + (Get-Item -LiteralPath $ref).FullName }
if ($Legacy) {
    $compiler = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
} else {
    $compiler = 'dotnet'
    $sdk = dotnet --list-sdks | Where-Object { $_ -match '^8\.0\.400 \[' } | Select-Object -First 1
    if (!$sdk) { throw 'Install the .NET SDK 8.0.400 or use -Legacy for historical comparison.' }
    $roslyn = Join-Path ($sdk.Split('[')[1].TrimEnd(']')) '8.0.400/Roslyn/bincore/csc.dll'
    $flags = @($roslyn, '/deterministic+') + $flags
}
$modules = Get-Content -LiteralPath "$PSScriptRoot/modules.json" -Raw | ConvertFrom-Json
if ($Module -and $Module -notin $modules.PSObject.Properties.Name) { throw "Unknown module $Module" }
[void][IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($OutputDirectory))
$failed = @()
foreach ($item in $modules.PSObject.Properties) {
    $name = $item.Name
    if ($Module -and $name -ne $Module) { continue }
    $sources = @(foreach ($file in $item.Value) { Join-Path $PSScriptRoot "src/$name/$file" })
    & $compiler @flags "/out:$OutputDirectory/$name.dll" @sources
    if ($LASTEXITCODE -ne 0) { $failed += $name }
}
if ($failed.Count) { throw "Failed to compile $failed" }

