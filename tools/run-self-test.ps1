# 앱을 --self-test로 실행하고 결과를 확인한다. 실패하면 오류로 끝난다.
param(
    [Parameter(Mandatory)] [string] $Executable,
    [Parameter(Mandatory)] [string] $ResultDirectory,
    [switch] $ExpectPackaged
)
$ErrorActionPreference = 'Stop'

New-Item -ItemType Directory $ResultDirectory -Force | Out-Null
$ResultDirectory = (Resolve-Path $ResultDirectory).Path
$report = Join-Path $ResultDirectory 'report.json'
Remove-Item $report -ErrorAction Ignore

$process = Start-Process $Executable -ArgumentList '--self-test', "`"$ResultDirectory`"" -PassThru
# 핸들을 미리 잡아 두지 않으면 종료 코드를 읽지 못할 수 있다
$null = $process.Handle
if (-not $process.WaitForExit(120000)) {
    $process.Kill()
    throw '2분 안에 끝나지 않았습니다.'
}
if (-not (Test-Path $report)) { throw "report.json이 없습니다. 종료 코드: $($process.ExitCode)" }

Get-Content $report -Raw -Encoding utf8
$result = Get-Content $report -Raw -Encoding utf8 | ConvertFrom-Json
if ($process.ExitCode -ne 0 -or -not $result.passed) { throw "확인 실패. 종료 코드: $($process.ExitCode)" }
if ($ExpectPackaged -and -not $result.package) { throw 'MSIX로 설치한 앱이 아닌 상태로 실행됐습니다.' }
if (-not $ExpectPackaged -and $result.package) { throw '압축 파일로 실행했는데 패키지 이름이 있습니다.' }
