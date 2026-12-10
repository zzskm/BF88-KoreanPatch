# Black Future '88 한국어 패치 (비공식)

Black Future '88(Steam)에 **한국어를 별도 언어로 추가**하는 팬 번역 패치입니다. BepInEx 5 플러그인 방식이라 게임 원본 파일은 수정하지 않습니다.

> 개발사·유통사와 무관한 비공식 팬 번역입니다. 게임 본편은 정식 구매가 필요합니다.

## 플레이어용
**[Releases](../../releases/latest)에서 `BF88_KR_Patch_v….zip`을 받으세요.** 이 저장소를 통째로 내려받으면(Code → Download ZIP) 플러그인과 BepInEx가 없어서 설치되지 않습니다.

배포 zip을 풀고 **`적용.bat`을 더블클릭**하면 됩니다. 자세한 내용은 zip 안의 `읽어주세요.txt`에 있습니다.
- 스팀 라이브러리에서 게임 폴더를 자동으로 찾습니다. 쓰기 권한이 없으면 관리자 권한을 요청합니다.
- 게임 버전이 다르면 경고하고, 실행 중이면 멈춥니다.
- 설치 후 첫 실행 때 자동으로 한국어가 선택됩니다.
- **`되돌리기.bat`**은 패치가 추가한 파일만 지웁니다. 다른 BepInEx 모드가 있으면 BepInEx는 남겨 둡니다. 직접 고친 번역은 패치 폴더에 보관합니다.

### 스팀덱 / 리눅스
`.bat`을 쓸 수 없어서 직접 복사합니다.
1. zip 안의 `payload/loader` 내용을 게임 폴더에 복사합니다.
2. zip 안의 `payload/plugin` 내용을 `게임 폴더/BepInEx/plugins/BF88KoreanPatch`에 복사합니다. 폴더가 없으면 만드세요.
3. 스팀에서 게임 **속성 → 일반 → 실행 옵션**에 `WINEDLLOVERRIDES="winhttp=n,b" %command%`를 넣습니다.

### 자주 묻는 질문
- **"Windows의 PC 보호" 창이 떠요.** [추가 정보] → [실행]을 누르세요.
- **스팀 "게임 파일 무결성 검사"를 하면 지워지나요?** 아니요. 원본 파일을 바꾸지 않고 파일을 추가만 해서 그대로 남습니다.
- **백신이 `winhttp.dll`을 잡아요.** 모드 로더 BepInEx가 게임에 끼어들 때 쓰는 파일이라 가끔 오탐됩니다. 소스는 이 저장소에 모두 공개돼 있습니다.
- **게임이 업데이트되면요?** 한국어가 꺼질 수는 있지만 게임은 영어로 정상 실행됩니다. 새 버전 패치를 받아 `적용.bat`을 다시 실행하세요.
- **한국어가 안 나와요.** 게임 옵션 → LANGUAGE에서 한국어를 고른 뒤 다시 실행하세요.
- **대화창을 처음 열 때 잠깐 멈춰요.** 그때 한글 글자를 만들어서 그렇습니다. 처음 한 번만 그렇습니다.
- **번역을 직접 고치고 싶어요.** 게임 폴더의 `BepInEx/plugins/BF88KoreanPatch/KO.txt`에서 `=` 뒤의 한국어만 고치면, 게임으로 알트탭할 때 바로 반영됩니다. 규칙은 zip 안의 `읽어주세요.txt`에 있습니다.

### 제보
오역, 어색한 문구, 영어로 남은 곳, 글자 깨짐은 [Issues](../../issues)에 남겨 주세요. GitHub 계정이 없으면 [루리웹 배포글](https://bbs.ruliweb.com/pc/board/300007/read/2360867) 댓글로 남겨 주셔도 됩니다.
- 영어로 남은 곳: 게임 폴더 `BepInEx\plugins\BF88KoreanPatch\ko_missing.txt`를 첨부해 주세요.
- 그 밖의 오류: 게임 폴더 `BepInEx\LogOutput.log`를 첨부해 주세요.
- 화면 캡처가 있으면 가장 빠릅니다. 영어 원문은 한두 줄 인용으로 충분합니다.

## 저작권 원칙
- 이 저장소에는 **게임에서 추출한 원문, 에셋, 디컴파일 코드, 게임 DLL을 올리지 않습니다.**
- 올리는 것은 직접 만든 것뿐입니다. 플러그인 소스, 도구 스크립트, 한국어 번역문(`translation/KO.txt`, 키와 한국어만)입니다.
- 원문이 들어가는 작업 시트는 각자 **자기 게임에서 생성**해 로컬(`work/`, git 제외)에서만 씁니다.
- 아직 번역 안 된 줄은 플레이어 PC의 게임 파일에서 영어를 읽어 대신 보여줍니다.

## 구성
```
번역시트만들기.bat     내 게임 → work/worksheet.csv (key/EN/JP/ZHS/KO/note)
번역적용.bat           시트 → translation/KO.txt (검사) → 내 게임에 바로 복사
배포만들기.bat         플러그인 빌드 + BepInEx + KO.txt → dist/BF88_KR_Patch_vX.zip
src/BF88KoreanPatch/   BepInEx 플러그인
dist_src/              배포 zip에 들어갈 적용/되돌리기 스크립트, 읽어주세요.txt, 라이선스
tools/                 위 .bat 들이 부르는 스크립트
translation/KO.txt     번역문 (key=한국어)
docs/번역가이드.md     문체, 이름 짓기, 용어집

# 로컬 전용 (git 제외)
work/                  작업 시트, 검토표 (영어·일본어·중국어 원문 포함)
dist/                  배포 zip 결과물 → GitHub Releases에 올림
.cache/                내려받은 BepInEx zip
```

## 번역 작업 방법
준비: Python 3.10+, `pip install -r requirements.txt`, 그리고 내 게임에 패치를 한 번 설치해 둡니다(배포 zip의 `적용.bat`).

1. **`번역시트만들기.bat`**: `work/worksheet.csv`를 만듭니다. 이미 번역한 KO와 메모는 유지됩니다.
2. 엑셀이나 구글 시트에서 **KO 열**을 채웁니다. EN을 기준으로 삼고 JP는 길이와 표현을 참고합니다.
3. **`번역적용.bat`**: 검사를 통과하면 `translation/KO.txt`를 만들고 게임에도 복사합니다.
   - 게임을 켜 둔 채 알트탭으로 돌아가면 바로 다시 읽습니다. 이미 떠 있는 화면은 닫았다 열면 반영됩니다.
4. `translation/KO.txt`만 커밋합니다.

- 제보받은 KO.txt나 직접 고친 KO.txt를 검사하려면: `python tools/build_ko.py --check`
- 여러 줄을 한꺼번에 다듬을 때는 검토표(`채택, 분류, 키, 영어 원문, 지금, 제안, 이유`)를 `work/`에 만들고, 채택 칸이 O인 줄만 반영합니다: `python tools/apply_review.py work/검토표.csv --install`
  - 검토표에는 영어 원문이 들어 있으므로 `work/` 밖에 두거나 커밋하지 않습니다.
- 게임에서 실제로 영어로 나온 문구는 게임 종료 시 `BepInEx/plugins/BF88KoreanPatch/ko_missing.txt`에 쌓입니다.

### 번역 규칙
문체와 용어는 [`docs/번역가이드.md`](docs/번역가이드.md)를 따릅니다. 핵심만 추리면 다음과 같습니다.
- `@DEADLOCK_TIME@` 같은 토큰과 `{0}`은 **그대로 둡니다.** 검사 도구가 잡아냅니다.
- 버튼 아이콘 토큰(`@INPUT_..._ICON@`) 뒤에는 조사 자동 선택이 동작하지 않습니다. `@INPUT_DASH_ICON@ 버튼으로`처럼 씁니다.
- 줄바꿈은 `\r`로 씁니다. 셀 안에서 Alt+Enter로 줄을 바꿔도 자동으로 변환됩니다.
- 조사는 `이(가)` `을(를)` `은(는)` `와(과)` `(으)로`로 쓰면 앞 글자 받침에 맞춰 자동 선택됩니다. 예: `{0}을(를) 획득`
  - 숫자는 한국어 읽기 기준으로 고릅니다. 영문 뒤처럼 판단할 수 없으면 두 형태를 그대로 둡니다.
- 일본어 줄바꿈 위치는 따라가지 말고 한국어 띄어쓰기에 맞춰 다시 끊습니다.

## 배포본 만들기
.NET SDK가 필요합니다. 게임 DLL은 설치된 게임에서 참조합니다.
```
배포만들기.bat                       (또는 tools\make_release.ps1 -Version 0.1.1)
```
- 순서: KO.txt 검사 → 플러그인 빌드 → BepInEx(`.cache/`, 해시 확인) → `dist/` 폴더 구성 → zip
- `manifest.txt`에는 패치 버전, 스팀 빌드 번호, 버전 확인용 `Assembly-CSharp.dll` 해시가 들어갑니다. 해시는 내 게임에서 계산만 하고 파일 자체는 넣지 않습니다.
- 버전은 `Plugin.cs`의 `PluginVersion`을 올리면 됩니다.

## 알려진 한계 (v0.1)
- 폰트는 게임에 들어 있는 Noto Sans CJK를 씁니다. 픽셀 폰트 느낌은 아닙니다.
- **TextMeshPro 화면**(대화창, 어시스트 모드, 표지판, 순위표)은 게임 실행 중에 Noto로 TMP 한글 폰트를 만들어 씁니다. 배포할 폰트 파일은 없습니다. 이 화면이 처음 열릴 때 잠깐 멈칫할 수 있습니다.
- Noto는 원래 폰트보다 줄이 높아서, 한 줄짜리 칸의 한글은 칸 밖으로 조금 넘쳐도 보이게 처리합니다(`UiFontFallback.FixClipping`). 글자가 칸과 겹쳐 보이는 곳이 있으면 제보해 주세요.
- 문제를 찾을 때는 `BepInEx\config\bf88.koreanpatch.cfg`의 `[Debug]`에서 `TraceText`(한글 글자의 폰트·크기·칸을 로그에 기록), `DumpTmpAtlas`(TMP 글자판을 `tmp_atlas.png`로 저장)를 켭니다.
- 테스트는 Steam 빌드 `5740114` 기준입니다.
- 스팀덱/리눅스는 `.bat`을 쓸 수 없어 수동 설치입니다(`읽어주세요.txt` 참고).

## 라이선스
- 이 저장소의 코드와 한국어 번역문은 [MIT 라이선스](LICENSE)입니다.
  - 번역문에 대한 MIT는 기여자가 쓴 한국어 문장에만 적용됩니다. 게임 텍스트·설정·이름의 원저작권은 개발사(Super Scary Snakes)와 유통사에 있습니다.
- 함께 배포하는 BepInEx, HarmonyX도 MIT 라이선스입니다(`dist_src/licenses`).
