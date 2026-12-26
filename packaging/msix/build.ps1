# 게시한 앱 폴더를 MSIX로 묶는다. Windows SDK의 makeappx가 필요하다.
param(
    [Parameter(Mandatory)] [string] $AppDirectory,
    [Parameter(Mandatory)] [string] $Output
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" |
    Sort-Object { [version] $_.Directory.Parent.Name } | Select-Object -Last 1
if (-not $makeappx) { throw 'makeappx.exe를 찾을 수 없습니다. Windows SDK를 설치하세요.' }

$layout = Join-Path ([IO.Path]::GetTempPath()) "picmill-msix-$([guid]::NewGuid())"
New-Item -ItemType Directory $layout | Out-Null
try {
    Copy-Item "$AppDirectory\*" $layout -Recurse
    Copy-Item "$PSScriptRoot\AppxManifest.xml" $layout
    Copy-Item "$PSScriptRoot\Assets" $layout -Recurse
    & $makeappx.FullName pack /d $layout /p $Output /o | Select-Object -Last 3
}
finally {
    Remove-Item $layout -Recurse -Force
}
