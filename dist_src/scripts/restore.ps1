#Requires -Version 4.0
<# Black Future '88 한글패치 되돌리기 — 패치가 설치한 파일만 지웁니다. 게임 원본 파일은 처음부터 건드리지 않았습니다. #>
[CmdletBinding()]
param([string]$GamePath = "", [switch]$Elevated)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false } catch {}

$Root = Split-Path -Parent (Split-Path -Parent $PSCommandPath)
. (Join-Path $PSScriptRoot 'common.ps1')

function Finish([int]$code) {
  if ($Elevated) { Read-Host '엔터를 누르면 창이 닫힙니다' | Out-Null }
  exit $code
}

Say ''
Say '============================================================'
Say "  Black Future '88 한글패치 되돌리기"
Say '============================================================'
Say ''

$Game = Resolve-GameOrAsk $GamePath $Root
if (-not $Game) { Bad '취소했습니다.'; Finish 1 }
Say ('게임 폴더 : ' + $Game)

$PluginDst = Join-Path $Game $PluginRel
$StatePath = Join-Path $PluginDst $StateName
if (-not (Test-Path -LiteralPath $PluginDst)) {
  Say '설치된 한글패치가 없습니다.'
  Finish 0
}

if (-not (Test-Writable $Game)) {
  if ($Elevated) { Bad '[!] 관리자 권한으로도 게임 폴더에 쓸 수 없습니다.'; Finish 1 }
  Restart-Elevated $PSCommandPath $Game
  exit 0
}

if (Test-GameRunning) {
  Bad "[!] Black Future '88 이 실행 중입니다. 게임을 완전히 종료한 뒤 다시 실행하세요."
  Finish 1
}

$state = Read-KeyValueFile $StatePath

# 직접 고친 번역은 지우기 전에 압축을 푼 패치 폴더에 남겨 둔다
$koDst = Join-Path $PluginDst 'KO.txt'
$koPkg = Join-Path $Root 'payload\plugin\KO.txt'
$stamp = Get-Date -Format 'yyyyMMdd_HHmm'
if ((Test-Path -LiteralPath $koDst) -and (Test-Path -LiteralPath $koPkg) -and
    ((Get-FileHash -LiteralPath $koDst).Hash -ne (Get-FileHash -LiteralPath $koPkg).Hash)) {
  $keep = Join-Path $Root ("KO_내가고친번역_$stamp.txt")
  Copy-Item -LiteralPath $koDst -Destination $keep -Force
  Say ('직접 고친 번역을 보관했습니다 : ' + $keep)
}
if (Test-Path -LiteralPath ($koDst + '.bak')) {
  $keep = Join-Path $Root ("KO_내가고친번역_${stamp}_업데이트전.txt")
  Copy-Item -LiteralPath ($koDst + '.bak') -Destination $keep -Force
  Say ('업데이트 전에 고친 번역을 보관했습니다 : ' + $keep)
}

# 1) 한글패치 플러그인과 설정
Remove-Item -LiteralPath $PluginDst -Recurse -Force
$cfg = Join-Path $Game $ConfigRel
if (Test-Path -LiteralPath $cfg) { Remove-Item -LiteralPath $cfg -Force }
Say '한글패치    : 제거'

# 2) BepInEx 는 이 패치가 설치했고, 다른 모드가 없을 때만 지운다
if ($state.bepinex_by_patch -eq '1') {
  $others = @()
  foreach ($sub in @('BepInEx\plugins', 'BepInEx\patchers')) {
    $d = Join-Path $Game $sub
    if (Test-Path -LiteralPath $d) { $others += @(Get-ChildItem -LiteralPath $d -Force) }
  }
  if ($others.Count -gt 0) {
    Warn ('모드 로더   : 다른 모드가 있어 BepInEx 는 남겨 둡니다 (' + (($others | ForEach-Object { $_.Name }) -join ', ') + ')')
  } else {
    foreach ($rel in @($state.file)) {
      if (-not $rel) { continue }
      $p = Join-Path $Game $rel
      if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force }
    }
    $bep = Join-Path $Game 'BepInEx'
    if (Test-Path -LiteralPath $bep) { Remove-Item -LiteralPath $bep -Recurse -Force }
    $bak = Join-Path $Game 'winhttp.dll.ko_bak'
    if (Test-Path -LiteralPath $bak) { Move-Item -LiteralPath $bak -Destination (Join-Path $Game 'winhttp.dll') -Force }
    Say '모드 로더   : BepInEx 제거'
  }
} else {
  Say '모드 로더   : 원래 있던 BepInEx 라서 남겨 둡니다'
}

Say ''
Good '원래대로 되돌렸습니다.'
Say '  · 게임 설정의 언어는 영어로 저장돼 있어 그대로 실행됩니다.'
Say ''
Finish 0
