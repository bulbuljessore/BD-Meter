<#
  Builds everything for a release into .\release:
    BDMeter-<ver>-portable-win-x64.zip   GitHub: unzip and run, nothing to install
    BDMeter-<ver>-setup-win-x64.exe      GitHub: per-user installer (only if Inno Setup 6 is installed)
    BDMeter-<ver>-x64.msix               Microsoft Store upload (the Store signs it)

  The app is published self-contained, so users do not need to install .NET.

  For the Store, pass the identity Partner Center gives you (Product management > Product identity):
    .\build-release.ps1 -Version 1.0.0 -IdentityName "12345YourName.BDMeter" -Publisher "CN=XXXXXXXX-XXXX-..." -PublisherDisplay "Your name"
#>
param(
    [string]$Version = "1.0.0",
    [string]$IdentityName = "BDMeter.Dev",
    [string]$Publisher = "CN=BDMeterDev",
    [string]$PublisherDisplay = "BD Meter"
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$out = Join-Path $root "release"
$app = Join-Path $out "app"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory $app | Out-Null

Write-Host "1/4  Publishing (self-contained, win-x64)"
dotnet publish "$root\DHKMeter.csproj" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:Version=$Version -p:AssemblyVersion="${Version}.0" -p:FileVersion="${Version}.0" -o $app
if ($LASTEXITCODE -ne 0) { throw "publish failed" }

Write-Host "2/4  Portable zip"
$zip = Join-Path $out "BDMeter-$Version-portable-win-x64.zip"
Compress-Archive -Path "$app\*" -DestinationPath $zip
Copy-Item "$root\README.md", "$root\LICENSE" $out -ErrorAction SilentlyContinue

Write-Host "3/4  MSIX for the Microsoft Store"
$kit = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory | Where-Object Name -like "10.*" |
       Sort-Object Name -Descending | ForEach-Object { Join-Path $_.FullName "x64" } |
       Where-Object { Test-Path (Join-Path $_ "makeappx.exe") } | Select-Object -First 1
if (-not $kit) { Write-Warning "Windows SDK not found: skipping the MSIX" }
else {
    $layout = Join-Path $out "msix-layout"
    Copy-Item $app $layout -Recurse
    Copy-Item "$root\packaging\msix\Assets" (Join-Path $layout "Assets") -Recurse
    $msixVersion = (($Version -split '\.') + @('0', '0', '0'))[0..2] -join '.'
    (Get-Content "$root\packaging\msix\AppxManifest.template.xml" -Raw) `
        -replace '\$IDENTITY_NAME\$', $IdentityName -replace '\$PUBLISHER\$', $Publisher `
        -replace '\$PUBLISHER_DISPLAY\$', $PublisherDisplay -replace '\$VERSION\$', "$msixVersion.0" |
        Set-Content (Join-Path $layout "AppxManifest.xml") -Encoding utf8
    $pri = Join-Path $out "priconfig.xml"
    & "$kit\makepri.exe" createconfig /cf $pri /dq en-US /o | Out-Null
    & "$kit\makepri.exe" new /pr $layout /cf $pri /mn (Join-Path $layout "AppxManifest.xml") /of (Join-Path $layout "resources.pri") /o | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "makepri failed" }
    Remove-Item $pri
    $msix = Join-Path $out "BDMeter-$Version-x64.msix"
    & "$kit\makeappx.exe" pack /d $layout /p $msix /o | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "makeappx failed" }
    Remove-Item $layout -Recurse -Force
}

Write-Host "4/4  Installer (Inno Setup)"
$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
          "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Warning "Inno Setup 6 not installed: skipping the installer (the zip and MSIX are ready)" }
else {
    & $iscc "/DAppVersion=$Version" "/DSourceDir=$app" "/DOutDir=$out" "$root\packaging\inno\BDMeter.iss" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed" }
}

Get-ChildItem $out -File | Select-Object Name, @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
