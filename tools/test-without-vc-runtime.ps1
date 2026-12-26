# Visual C++ 런타임이 없는 PC처럼 만들고 앱을 실행한다. 시스템 파일의 이름을 잠시 바꾸므로 자동 빌드에서만 쓴다.
# 글자 추출만 실패하고 변환과 화면은 동작해야 한다. 글자 추출 기능을 넣을 때(#18) 이 조건을 다시 정한다.
param(
    [Parameter(Mandatory)] [string] $Executable,
    [Parameter(Mandatory)] [string] $ResultDirectory
)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw '자동 빌드에서만 실행할 수 있습니다.' }

$Executable = (Resolve-Path $Executable).Path
$system = "$env:SystemRoot\System32"
$files = Get-ChildItem "$system\msvcp140*.dll", "$system\vcruntime140*.dll"
if (-not $files) { throw '숨길 런타임이 없습니다.' }
$path = $env:Path
$hidden = @()
try {
    foreach ($file in $files) {
        takeown /f $file.FullName /a | Out-Null
        icacls $file.FullName /grant '*S-1-5-32-544:F' | Out-Null
        Rename-Item $file.FullName "$($file.Name).hidden"
        $hidden += $file
    }
    # 다른 프로그램 폴더에 있는 런타임도 찾지 못하게 한다
    $env:Path = "$system;$env:SystemRoot"
    try { & "$PSScriptRoot\run-self-test.ps1" -Executable $Executable -ResultDirectory $ResultDirectory | Out-Null } catch { "$_" }
}
finally {
    $env:Path = $path
    foreach ($file in $hidden) { Rename-Item "$($file.FullName).hidden" $file.Name }
}

$results = (Get-Content (Join-Path $ResultDirectory 'report.json') -Raw -Encoding utf8 | ConvertFrom-Json).results
$results | ForEach-Object { '{0} {1}: {2}' -f ($_.Passed ? '통과' : '실패'), $_.Name, ($_.Detail -split "`n")[0] }
$failed = @($results | Where-Object { -not $_.Passed } | ForEach-Object Name)
if ($results.Count -lt 6 -or $failed.Count -ne 1 -or $failed[0] -notlike '*글자 추출*') {
    throw "글자 추출만 실패해야 하는데 결과가 다릅니다: $($failed -join ', ')"
}
