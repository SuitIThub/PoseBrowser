# Builds the Pose Browser for HS2, AI and KKS and runs the tests.
# Optional: -Install "D:\Honey Select\BepInEx\plugins\HS2-Sandbox" copies the HS2 DLL there.
param([string]$Install)
$ErrorActionPreference = "Stop"
dotnet build "$PSScriptRoot\PoseBrowser.sln" -c Release
if ($LASTEXITCODE) { exit $LASTEXITCODE }
dotnet test "$PSScriptRoot\tests\PoseBrowser.Tests" -c Release --no-build
if ($LASTEXITCODE) { exit $LASTEXITCODE }
if ($Install) {
    Copy-Item "$PSScriptRoot\targets\HS2\PoseBrowser\bin\Release\HS2Sandbox.PoseBrowser.dll" $Install -Force
    Write-Host "Installed to $Install"
}
