param(
    [Parameter(Mandatory = $true)][string]$GameDir
)
$ErrorActionPreference = 'Stop'
$repoRoot = $PSScriptRoot
$projectPath = Join-Path $repoRoot 'SledgePause.csproj'
$gamePath = (Resolve-Path -LiteralPath $GameDir).Path
if (!(Test-Path -LiteralPath (Join-Path $gamePath 'BepInEx\interop\Assembly-CSharp.dll'))) {
    throw 'Select an initialized SPT 5.0.0 folder (launch the game once first).'
}
& dotnet restore $projectPath --configfile (Join-Path $repoRoot 'NuGet.Config')
if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
& dotnet build $projectPath -c Release --no-restore "-p:GameDir=$gamePath"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$version = ([xml](Get-Content -LiteralPath $projectPath -Raw)).Project.PropertyGroup.Version
$packageRoot = Join-Path $repoRoot "dist\SledgePause-$version-preview"
$pluginFolder = Join-Path $packageRoot 'BepInEx\plugins\SledgePause'
New-Item -ItemType Directory -Path $pluginFolder -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $repoRoot 'bin\Release\net10.0\SledgePause.dll') -Destination $pluginFolder -Force
foreach ($name in @('README.md','CHANGELOG.md','TESTING.md','LICENSE')) {
    $source = Join-Path $repoRoot $name
    if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination $packageRoot -Force }
}
$archive = Join-Path $repoRoot "dist\SledgePause-$version-preview.zip"
Compress-Archive -Path (Join-Path $packageRoot '*') -DestinationPath $archive -Force
Write-Output $archive

