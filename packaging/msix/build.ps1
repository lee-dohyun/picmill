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
$makepri = Join-Path $makeappx.DirectoryName makepri.exe

$work = Join-Path ([IO.Path]::GetTempPath()) "picmill-msix-$([guid]::NewGuid())"
$layout = Join-Path $work layout
$images = Join-Path $work images
New-Item -ItemType Directory $layout, $images | Out-Null
try {
    # 화면 배율과 크기에 맞는 이미지를 Windows가 고르도록 목록(resources.pri)을 만든다
    Copy-Item "$PSScriptRoot\AppxManifest.xml", "$PSScriptRoot\Assets" $images -Recurse
    & $makepri createconfig /cf "$work\priconfig.xml" /dq ko-KR /pv 10.0.0 /o | Out-Null
    & $makepri new /pr $images /cf "$work\priconfig.xml" /mn "$images\AppxManifest.xml" /of "$images\resources.pri" /o | Select-Object -Last 3

    Copy-Item "$AppDirectory\*" $layout -Recurse
    Copy-Item "$images\*" $layout -Recurse
    & $makeappx.FullName pack /d $layout /p $Output /o | Select-Object -Last 3
}
finally {
    Remove-Item $work -Recurse -Force
}
