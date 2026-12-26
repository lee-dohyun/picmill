# MSIX에 임시 인증서로 서명해 설치하고, 실행하고, 삭제한다.
# 이 PC의 신뢰 인증서를 잠시 바꾸므로 자동 빌드 환경에서만 실행한다.
param(
    [Parameter(Mandatory)] [string] $Package,
    [Parameter(Mandatory)] [string] $ResultDirectory
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if (-not $env:CI) { throw '자동 빌드 환경에서만 실행할 수 있습니다.' }
Import-Module Appx -UseWindowsPowerShell -WarningAction SilentlyContinue

$name = 'PicMill.Development'
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" |
    Sort-Object { [version] $_.Directory.Parent.Name } | Select-Object -Last 1

$certificate = New-SelfSignedCertificate -Type Custom -Subject 'CN=PicMill Development' -KeyUsage DigitalSignature `
    -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddDays(1) `
    -TextExtension '2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}'
$file = New-TemporaryFile
try {
    Export-Certificate -Cert $certificate -FilePath $file | Out-Null
    Import-Certificate -FilePath $file -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
    & $signtool.FullName sign /fd SHA256 /sha1 $certificate.Thumbprint $Package

    Add-AppxPackage (Resolve-Path $Package).Path
    $installed = Get-AppxPackage $name
    if (-not $installed) { throw '설치되지 않았습니다.' }
    "설치됨: $($installed.PackageFullName)"

    & "$PSScriptRoot\run-self-test.ps1" -Executable "$env:LOCALAPPDATA\Microsoft\WindowsApps\picmill.exe" -ResultDirectory $ResultDirectory -ExpectPackaged

    Remove-AppxPackage $installed.PackageFullName
    if (Get-AppxPackage $name) { throw '삭제되지 않았습니다.' }
    '삭제됨'
}
finally {
    Get-ChildItem "Cert:\CurrentUser\My\$($certificate.Thumbprint)", "Cert:\LocalMachine\TrustedPeople\$($certificate.Thumbprint)" -ErrorAction Ignore | Remove-Item
    Remove-Item $file
}
