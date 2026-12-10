<#
  배포 zip 만들기: 플러그인 빌드 → BepInEx(캐시) + 플러그인 + KO.txt + 적용/되돌리기 스크립트를 묶는다.
  게임 원본 파일은 들어가지 않는다. manifest 의 해시는 버전 확인용으로 내 게임에서 계산만 한다.

  사용법: powershell -ExecutionPolicy Bypass -File tools\make_release.ps1 [-Version 0.1.0] [-GameDir "..."]
#>
[CmdletBinding()]
param(
  [string]$Version = "",
  [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Black Future '88",
  [string]$BepInExVersion = "5.4.23.6",
  [string]$BepInExSha256 = "6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755"
)
$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false } catch {}
Add-Type -AssemblyName System.IO.Compression.FileSystem

$Repo    = Split-Path -Parent $PSScriptRoot
$DistSrc = Join-Path $Repo 'dist_src'
$Proj    = Join-Path $Repo 'src\BF88KoreanPatch'
$Utf8Bom = New-Object Text.UTF8Encoding $true

# 1) 버전
if (-not $Version) {
  $m = [regex]::Match((Get-Content -LiteralPath (Join-Path $Proj 'Plugin.cs') -Raw), 'PluginVersion\s*=\s*"([^"]+)"')
  $Version = $m.Groups[1].Value
}
Write-Host "패치 버전 : $Version"

# 2) 번역 파일 검사 (KO.txt 는 건드리지 않고 검사만. 작업 시트가 있어야 원문과 비교 가능)
$sheet = Join-Path $Repo 'work\worksheet.csv'
if (Test-Path -LiteralPath $sheet) {
  & python (Join-Path $Repo 'tools\build_ko.py') --check --sheet $sheet
  if ($LASTEXITCODE -ne 0) { throw '번역 검사에서 오류가 났습니다. 고친 뒤 다시 실행하세요.' }
} else {
  Write-Warning '작업 시트(work\worksheet.csv)가 없어 번역 검사를 건너뜁니다.'
}

# 3) 플러그인 빌드
& dotnet build $Proj -c Release -nologo -v q "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) { throw '플러그인 빌드 실패' }
$dll = Join-Path $Proj 'bin\Release\net46\BF88KoreanPatch.dll'

# 4) BepInEx (캐시에 없으면 받고 해시 확인)
$cache = Join-Path $Repo '.cache'
New-Item -ItemType Directory -Force $cache | Out-Null
$bepZip = Join-Path $cache "BepInEx_win_x64_$BepInExVersion.zip"
if (-not (Test-Path -LiteralPath $bepZip)) {
  $url = "https://github.com/BepInEx/BepInEx/releases/download/v$BepInExVersion/BepInEx_win_x64_$BepInExVersion.zip"
  Write-Host "BepInEx 받는 중 : $url"
  Invoke-WebRequest -Uri $url -OutFile $bepZip -UseBasicParsing
}
$h = (Get-FileHash -LiteralPath $bepZip -Algorithm SHA256).Hash.ToLower()
if ($BepInExSha256 -and $h -ne $BepInExSha256.ToLower()) { throw "BepInEx zip 해시가 다릅니다: $h" }

# 5) 배포 폴더 구성
$name = "BlackFuture88_한글패치_v$Version"
$dist = Join-Path $Repo 'dist'
$out  = Join-Path $dist $name
if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $out 'scripts'), (Join-Path $out 'licenses'),
  (Join-Path $out 'payload\loader'), (Join-Path $out 'payload\plugin') | Out-Null

function Copy-Text([string]$src, [string]$dst, [hashtable]$vars, [switch]$Bat) {
  $text = [IO.File]::ReadAllText($src, [Text.Encoding]::UTF8)
  if ($vars) { foreach ($k in $vars.Keys) { $text = $text.Replace('{{' + $k + '}}', $vars[$k]) } }
  $text = ($text -replace "`r`n", "`n") -replace "`n", "`r`n"   # 윈도우 줄바꿈
  if ($Bat) { [IO.File]::WriteAllText($dst, $text, [Text.Encoding]::ASCII) }
  else      { [IO.File]::WriteAllText($dst, $text, $Utf8Bom) }   # PowerShell 5.1/메모장이 한글을 깨지 않게 BOM
}

# 게임 빌드 번호와 버전 확인용 해시 (내 게임에서 계산만 함)
$acf = Join-Path (Split-Path -Parent (Split-Path -Parent $GameDir)) 'appmanifest_751820.acf'
$build = ''
if (Test-Path -LiteralPath $acf) { $build = [regex]::Match((Get-Content -LiteralPath $acf -Raw), '"buildid"\s*"(\d+)"').Groups[1].Value }
$asmHash = (Get-FileHash -LiteralPath (Join-Path $GameDir "BlackFuture'88_Data\Managed\Assembly-CSharp.dll") -Algorithm SHA256).Hash.ToLower()

$vars = @{ VERSION = $Version; BUILD = $build }
Copy-Text (Join-Path $DistSrc '적용.bat')       (Join-Path $out '적용.bat') $null -Bat
Copy-Text (Join-Path $DistSrc '되돌리기.bat')   (Join-Path $out '되돌리기.bat') $null -Bat
Copy-Text (Join-Path $DistSrc '읽어주세요.txt') (Join-Path $out '읽어주세요.txt') $vars
foreach ($f in Get-ChildItem -LiteralPath (Join-Path $DistSrc 'scripts') -File)  { Copy-Text $f.FullName (Join-Path $out "scripts\$($f.Name)") $null }
foreach ($f in Get-ChildItem -LiteralPath (Join-Path $DistSrc 'licenses') -File) { Copy-Text $f.FullName (Join-Path $out "licenses\$($f.Name)") $null }

# BepInEx: 문서(xml)와 changelog 는 빼고 로더에 필요한 것만
$zip = [IO.Compression.ZipFile]::OpenRead($bepZip)
try {
  foreach ($e in $zip.Entries) {
    if (-not $e.Name) { continue }
    if ($e.Name -like '*.xml' -or $e.Name -eq 'changelog.txt') { continue }
    $dst = Join-Path (Join-Path $out 'payload\loader') ($e.FullName -replace '/', '\')
    New-Item -ItemType Directory -Force (Split-Path -Parent $dst) | Out-Null
    [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $dst, $true)
  }
} finally { $zip.Dispose() }

Copy-Item -LiteralPath $dll -Destination (Join-Path $out 'payload\plugin\BF88KoreanPatch.dll')
Copy-Item -LiteralPath (Join-Path $Repo 'translation\KO.txt') -Destination (Join-Path $out 'payload\plugin\KO.txt')

$manifest = @(
  "patch_version=$Version",
  "game_build=$build",
  "assembly_sha256=$asmHash",
  "bepinex_version=$BepInExVersion"
)
[IO.File]::WriteAllLines((Join-Path $out 'manifest.txt'), $manifest, (New-Object Text.UTF8Encoding $false))

# 6) zip
$zipPath = Join-Path $dist "BF88_KR_Patch_v$Version.zip"
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
# CreateFromDirectory 는 .NET Framework 에서 경로를 '\' 로 저장해 리눅스/스팀덱 압축 프로그램이 못 푼다 → 직접 '/' 로 기록
$zs = [IO.File]::Open($zipPath, [IO.FileMode]::CreateNew)
$za = New-Object IO.Compression.ZipArchive -ArgumentList $zs, ([IO.Compression.ZipArchiveMode]::Create)
try {
  $base = (Resolve-Path -LiteralPath $dist).Path
  foreach ($f in (Get-ChildItem -LiteralPath $out -Recurse -File -Force)) {
    $rel = $f.FullName.Substring($base.Length).TrimStart('\') -replace '\\', '/'
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($za, $f.FullName, $rel, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
  }
} finally { $za.Dispose(); $zs.Dispose() }

$size = [Math]::Round((Get-Item -LiteralPath $zipPath).Length / 1KB)
$sha = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLower()
Write-Host ''
Write-Host "완료 : $zipPath ($size KB)"
Write-Host "sha256 : $sha"
