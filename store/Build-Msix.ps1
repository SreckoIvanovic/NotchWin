# Builds the Microsoft Store package: store\out\NotchWin-<version>-x64.msix
# The package is left unsigned: Partner Center signs it when you submit it to the Store.
# The same program for people who don't use the Store is in store\out\publish, as it is and zipped.
#
#   powershell -ExecutionPolicy Bypass -File store\Build-Msix.ps1

$ErrorActionPreference = 'Stop'
$root   = Split-Path $PSScriptRoot -Parent
$out    = Join-Path $PSScriptRoot 'out'
$layout = Join-Path $out 'layout'

# Version from NotchWin.csproj (1.2.3 -> 1.2.3.0; the Store needs the last part to be 0)
[xml]$proj = Get-Content (Join-Path $root 'NotchWin.csproj')
$version = ($proj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
$msixVersion = "$version.0"

# makeappx.exe from the newest installed Windows SDK
$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
if (-not $makeappx) { throw 'makeappx.exe not found: install the Windows SDK.' }

Write-Host "Building NotchWin $version..." -ForegroundColor Cyan
# Only what this script makes itself: the folder also has earlier packages, the trailer and the screenshots
foreach ($old in (Join-Path $out 'publish'), $layout) { if (Test-Path $old) { Remove-Item $old -Recurse -Force } }
& dotnet publish (Join-Path $root 'NotchWin.csproj') -c Release -r win-x64 -o (Join-Path $out 'publish') --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Compress-Archive (Join-Path $out 'publish\NotchWin.exe') (Join-Path $out 'publish\NotchWin.zip')

New-Item -ItemType Directory -Force (Join-Path $layout 'Assets') | Out-Null
Copy-Item (Join-Path $out 'publish\NotchWin.exe') $layout

# Manifest with the version filled in
(Get-Content (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw).Replace('$VERSION$', $msixVersion) |
    Set-Content (Join-Path $layout 'AppxManifest.xml') -Encoding UTF8

# Logos, drawn from Assets\NotchWin.png
Add-Type -AssemblyName System.Drawing
$icon = [System.Drawing.Image]::FromFile((Join-Path $root 'Assets\NotchWin.png'))
function New-Logo([string]$name, [int]$width, [int]$height, [double]$scale) {
    $bmp = New-Object System.Drawing.Bitmap $width, $height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $size = [int]([Math]::Min($width, $height) * $scale)
    $g.DrawImage($icon, [int](($width - $size) / 2), [int](($height - $size) / 2), $size, $size)
    $g.Dispose()
    $bmp.Save((Join-Path $layout "Assets\$name"), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
New-Logo 'StoreLogo.png'          50  50  1.0
New-Logo 'Square44x44Logo.png'    44  44  1.0
New-Logo 'Square44x44Logo.targetsize-44_altform-unplated.png' 44 44 1.0   # taskbar / Start without a tile plate
New-Logo 'Square150x150Logo.png' 150 150  0.66
New-Logo 'Wide310x150Logo.png'   310 150  0.66
$icon.Dispose()

$msix = Join-Path $out "NotchWin-$msixVersion-x64.msix"
& $makeappx.FullName pack /d $layout /p $msix /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'makeappx failed' }

Write-Host ""
Write-Host "Package ready: $msix" -ForegroundColor Green
Write-Host "Upload it in Partner Center: your app > Packages."
