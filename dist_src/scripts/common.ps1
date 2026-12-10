# Black Future '88 한글패치 — 적용/되돌리기 공용 함수 (Windows PowerShell 5.1 호환)

$script:AppId      = '751820'
$script:ExeName    = "BlackFuture'88.exe"
$script:ProcName   = "BlackFuture'88"
$script:DefaultDir = "Black Future '88"
$script:PluginRel  = 'BepInEx\plugins\BF88KoreanPatch'
$script:ConfigRel  = 'BepInEx\config\bf88.koreanpatch.cfg'
$script:StateName  = 'install_state.txt'

function Say($t)  { Write-Host $t }
function Warn($t) { Write-Host $t -ForegroundColor Yellow }
function Bad($t)  { Write-Host $t -ForegroundColor Red }
function Good($t) { Write-Host $t -ForegroundColor Green }

function JoinP([string]$a, [string]$b) {
  if (-not $a) { return $b }
  return ($a.TrimEnd('\', '/') + '\' + $b)
}

function Read-KeyValueFile([string]$path) {
  $map = @{}
  if (Test-Path -LiteralPath $path) {
    foreach ($line in (Get-Content -LiteralPath $path -Encoding UTF8)) {
      $l = $line -replace "^\uFEFF", ''
      if ($l -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*?)\s*$') {
        if ($Matches[1] -eq 'file') { $map['file'] = @($map['file']) + $Matches[2] | Where-Object { $_ } }
        else { $map[$Matches[1]] = $Matches[2] }
      }
    }
  }
  return $map
}

function Get-SteamLibraries {
  $libs = New-Object System.Collections.Generic.List[string]
  foreach ($k in @('HKCU:\Software\Valve\Steam',
                   'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam',
                   'HKLM:\SOFTWARE\Valve\Steam')) {
    try {
      $p = Get-ItemProperty -Path $k -ErrorAction Stop
      foreach ($v in @($p.SteamPath, $p.InstallPath)) { if ($v) { $libs.Add(($v -replace '/', '\')) } }
    } catch {}
  }
  $extra = New-Object System.Collections.Generic.List[string]
  foreach ($l in $libs) {
    $vdf = JoinP $l 'steamapps\libraryfolders.vdf'
    if (Test-Path -LiteralPath $vdf) {
      $txt = Get-Content -LiteralPath $vdf -Raw -ErrorAction SilentlyContinue
      if ($txt) {
        foreach ($m in [regex]::Matches($txt, '"path"\s*"([^"]+)"')) { $extra.Add(($m.Groups[1].Value -replace '\\\\', '\')) }
      }
    }
  }
  foreach ($d in @('C:\Program Files (x86)\Steam', 'C:\Program Files\Steam',
                   'D:\Steam', 'D:\SteamLibrary', 'E:\Steam', 'E:\SteamLibrary')) { $extra.Add($d) }
  ($libs + $extra) | Where-Object { $_ } | Select-Object -Unique
}

function Test-GameDir([string]$dir) {
  if (-not $dir) { return $false }
  try { return (Test-Path -LiteralPath (Join-Path $dir $script:ExeName)) } catch { return $false }
}

function Find-Game([string]$Hint, [string]$Root) {
  $cands = New-Object System.Collections.Generic.List[string]
  if ($Hint) {
    $h = $Hint.Trim().Trim('"')
    if ($h -like '*.exe') { $h = Split-Path -Parent $h }
    $cands.Add($h)
  }
  if ($Root) {
    $cands.Add($Root)
    $cands.Add((Split-Path -Parent $Root))
  }
  foreach ($lib in (Get-SteamLibraries)) {
    # appmanifest 의 installdir 이 가장 정확하다
    $acf = JoinP $lib ("steamapps\appmanifest_{0}.acf" -f $script:AppId)
    if (Test-Path -LiteralPath $acf) {
      $m = [regex]::Match((Get-Content -LiteralPath $acf -Raw), '"installdir"\s*"([^"]+)"')
      if ($m.Success) { $cands.Add((JoinP $lib ('steamapps\common\' + $m.Groups[1].Value))) }
    }
    $cands.Add((JoinP $lib ('steamapps\common\' + $script:DefaultDir)))
  }
  foreach ($c in $cands) {
    if (Test-GameDir $c) { return (Resolve-Path -LiteralPath $c).Path }
  }
  return $null
}

function Resolve-GameOrAsk([string]$Hint, [string]$Root) {
  $game = Find-Game $Hint $Root
  while (-not $game) {
    Warn "[!] Black Future '88 폴더를 자동으로 찾지 못했습니다."
    Say  "    스팀 라이브러리에서 Black Future '88 > 관리 > 로컬 파일 보기 로 폴더를 연 뒤,"
    Say  '    주소창의 경로를 복사해 아래에 붙여넣으세요. (그냥 Enter 치면 취소)'
    $typed = Read-Host '    게임 폴더 경로'
    if (-not $typed) { return $null }
    $game = Find-Game $typed $null
  }
  return $game
}

function Test-GameRunning {
  return [bool](Get-Process -Name $script:ProcName -ErrorAction SilentlyContinue)
}

function Test-Writable([string]$dir) {
  $probe = Join-Path $dir ('.ko_write_test_' + [Guid]::NewGuid().ToString('N') + '.tmp')
  try {
    [IO.File]::WriteAllText($probe, 'x')
    Remove-Item -LiteralPath $probe -Force
    return $true
  } catch { return $false }
}

function Restart-Elevated([string]$ScriptPath, [string]$Game) {
  Warn '[!] 게임 폴더에 쓸 권한이 없습니다. 관리자 권한으로 다시 실행합니다...'
  $psArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$ScriptPath`"",
              '-GamePath', "`"$Game`"", '-Elevated')
  try {
    Start-Process -FilePath 'powershell.exe' -ArgumentList $psArgs -Verb RunAs
  } catch {
    Bad '[!] 관리자 권한을 받지 못했습니다. 취소했습니다.'
  }
}
