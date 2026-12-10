#Requires -Version 4.0
<#
  Black Future '88 한글패치 적용기
  윈도우 기본 PowerShell 만으로 BepInEx(모드 로더)와 한글패치 플러그인을 게임 폴더에 설치합니다.
  게임 원본 파일은 수정하지 않습니다.
#>
[CmdletBinding()]
param([string]$GamePath = "", [switch]$Elevated, [switch]$Yes)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false } catch {}

$Root = Split-Path -Parent (Split-Path -Parent $PSCommandPath)
. (Join-Path $PSScriptRoot 'common.ps1')

$LoaderSrc = Join-Path $Root 'payload\loader'
$PluginSrc = Join-Path $Root 'payload\plugin'
$Man = Read-KeyValueFile (Join-Path $Root 'manifest.txt')

function Finish([int]$code) {
  if ($Elevated) { Read-Host '엔터를 누르면 창이 닫힙니다' | Out-Null }
  exit $code
}

function Confirm-Continue([string]$question) {
  if ($Yes) { return $true }
  $go = Read-Host ("    {0} (y/N)" -f $question)
  return ($go -match '^[yY]')
}

Say ''
Say '============================================================'
Say "  Black Future '88 한글패치"
if ($Man.patch_version) { Say ('  패치 버전 : ' + $Man.patch_version) }
if ($Man.game_build)    { Say ('  대상 게임 : Steam 빌드 ' + $Man.game_build) }
Say '============================================================'
Say ''

if (-not (Test-Path -LiteralPath $PluginSrc) -or -not (Test-Path -LiteralPath $LoaderSrc)) {
  Bad '[!] payload 폴더가 없습니다. 압축을 폴더째로 푼 뒤 실행했는지 확인하세요.'
  Bad '    (압축 파일 안에서 바로 실행하면 이 오류가 납니다)'
  Finish 1
}

# --------------------------------------------------------------- 게임 찾기
$Game = Resolve-GameOrAsk $GamePath $Root
if (-not $Game) { Bad '취소했습니다.'; Finish 1 }
Say ('게임 폴더 : ' + $Game)

if (-not (Test-Writable $Game)) {
  if ($Elevated) { Bad '[!] 관리자 권한으로도 게임 폴더에 쓸 수 없습니다.'; Finish 1 }
  Restart-Elevated $PSCommandPath $Game
  exit 0
}

if (Test-GameRunning) {
  Bad "[!] Black Future '88 이 실행 중입니다. 게임을 완전히 종료한 뒤 다시 실행하세요."
  Finish 1
}

# ------------------------------------------------------------------ 버전 확인
$asm = Join-Path $Game "BlackFuture'88_Data\Managed\Assembly-CSharp.dll"
if ($Man.assembly_sha256 -and (Test-Path -LiteralPath $asm)) {
  Say '게임 버전 확인 중...'
  $h = (Get-FileHash -LiteralPath $asm -Algorithm SHA256).Hash.ToLower()
  if ($h -ne $Man.assembly_sha256.ToLower()) {
    Warn ''
    Warn '[!] 이 패치가 만들어진 게임 버전과 다릅니다. (게임이 업데이트된 것 같습니다)'
    Warn '    적용해도 게임은 켜지지만, 한국어가 꺼지거나 일부가 영어로 나올 수 있습니다.'
    if (-not (Confirm-Continue '그래도 적용할까요?')) { Bad '취소했습니다.'; Finish 1 }
  } else {
    Say '게임 버전 확인 : 일치'
  }
}

# ----------------------------------------------------- 이전 설치 상태 읽기
$PluginDst = Join-Path $Game $PluginRel
$StatePath = Join-Path $PluginDst $StateName
$prev = Read-KeyValueFile $StatePath
$bepCore = Join-Path $Game 'BepInEx\core\BepInEx.dll'
$winhttp = Join-Path $Game 'winhttp.dll'

$installed = New-Object System.Collections.Generic.List[string]
$bepByPatch = ($prev.bepinex_by_patch -eq '1')

# -------------------------------------------------------- BepInEx(모드 로더)
if ((Test-Path -LiteralPath $bepCore) -and -not $bepByPatch) {
  Say '모드 로더   : 이미 설치된 BepInEx 를 그대로 사용합니다'
} else {
  if (-not $bepByPatch -and (Test-Path -LiteralPath $winhttp)) {
    Warn '[!] 게임 폴더에 BepInEx 가 아닌 winhttp.dll 이 있습니다. (다른 모드나 도구일 수 있습니다)'
    if (-not (Confirm-Continue 'winhttp.dll.ko_bak 으로 보관하고 계속할까요?')) { Bad '취소했습니다.'; Finish 1 }
    Move-Item -LiteralPath $winhttp -Destination ($winhttp + '.ko_bak') -Force
  }
  Say ('모드 로더   : BepInEx {0} 설치' -f $Man.bepinex_version)
  $srcFull = (Resolve-Path -LiteralPath $LoaderSrc).Path
  foreach ($f in (Get-ChildItem -LiteralPath $srcFull -Recurse -File -Force)) {
    $rel = $f.FullName.Substring($srcFull.Length).TrimStart('\')
    $dst = Join-Path $Game $rel
    $dir = Split-Path -Parent $dst
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    Copy-Item -LiteralPath $f.FullName -Destination $dst -Force
    $installed.Add($rel)
  }
  $bepByPatch = $true
}

# ------------------------------------------------------------- 한글패치 플러그인
if (-not (Test-Path -LiteralPath $PluginDst)) { New-Item -ItemType Directory -Path $PluginDst -Force | Out-Null }
$koDst = Join-Path $PluginDst 'KO.txt'
$koSrc = Join-Path $PluginSrc 'KO.txt'
if ((Test-Path -LiteralPath $koDst) -and
    ((Get-FileHash -LiteralPath $koDst).Hash -ne (Get-FileHash -LiteralPath $koSrc).Hash)) {
  Copy-Item -LiteralPath $koDst -Destination ($koDst + '.bak') -Force
  Say '번역 파일   : 기존 KO.txt 를 KO.txt.bak 으로 보관했습니다'
}
foreach ($f in (Get-ChildItem -LiteralPath $PluginSrc -File)) {
  Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $PluginDst $f.Name) -Force
}
Say '한글패치    : 설치'

# -------------------------------------------------------------------- 상태 기록
$stateLines = New-Object System.Collections.Generic.List[string]
$stateLines.Add('patch_version=' + $Man.patch_version)
$stateLines.Add('bepinex_by_patch=' + $(if ($bepByPatch) { '1' } else { '0' }))
$stateLines.Add('installed_at=' + (Get-Date -Format 'yyyy-MM-dd HH:mm'))
$files = @($prev.file) + @($installed) | Where-Object { $_ } | Select-Object -Unique
foreach ($f in $files) { $stateLines.Add('file=' + $f) }
[IO.File]::WriteAllLines($StatePath, $stateLines.ToArray(), (New-Object Text.UTF8Encoding $false))

# -------------------------------------------------------------------- 검증
Say '결과 검사 중...'
$need = @('winhttp.dll', 'BepInEx\core\BepInEx.dll', (Join-Path $PluginRel 'BF88KoreanPatch.dll'), (Join-Path $PluginRel 'KO.txt'))
$missing = @($need | Where-Object { -not (Test-Path -LiteralPath (Join-Path $Game $_)) })
if ($missing.Count -gt 0) {
  Bad ('[!] 설치가 끝나지 않았습니다. 빠진 파일: ' + ($missing -join ', '))
  Bad '    되돌리기.bat 을 실행한 뒤 다시 시도하세요.'
  Finish 1
}

Say ''
Good '완료! 게임을 실행하면 한국어로 나옵니다.'
Say ''
Say '  · 첫 실행은 모드 로더 준비 때문에 몇 초 더 걸릴 수 있습니다.'
Say '  · 한국어가 안 나오면 : 게임 옵션 > LANGUAGE 에서 한국어 선택'
Say ('  · 번역 직접 고치기   : ' + $koDst)
Say '                         메모장으로 고치고 저장 → 게임으로 돌아오면(알트탭) 반영'
Say '  · 원래대로 되돌리기  : 되돌리기.bat 실행'
Say ''
Finish 0
