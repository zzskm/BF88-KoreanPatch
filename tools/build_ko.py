"""작업 시트(CSV)의 KO 열만 뽑아 translation/KO.txt를 만든다. 원문(EN/JP/ZHS)은 KO.txt에 들어가지 않는다.

검사 항목 (EN 원문과 비교):
  - @TOKEN@ 이 빠지거나 바뀌면 오류 (게임이 TOKEN_REPL_NOT_FOUND 를 띄움)
  - {0} 같은 자리표시자가 다르면 오류 (string.Format 크래시 위험)
  - <color=...> 등 리치 텍스트 태그 개수가 다르면 경고

사용법:
    python tools/build_ko.py              # 시트 → KO.txt (검사 포함)
    python tools/build_ko.py --install    # + 내 게임에도 바로 복사 (게임 켜 둔 채로 알트탭하면 반영)
    python tools/build_ko.py --check      # KO.txt 자체를 검사만 (직접 고친 KO.txt, 제보받은 파일 확인용)
"""
import argparse
import collections
import csv
import os
import re
import shutil
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Black Future '88"
PLUGIN_REL = os.path.join("BepInEx", "plugins", "BF88KoreanPatch")
TOKEN = re.compile(r"@[A-Z0-9_]+@")
PLACEHOLDER = re.compile(r"\{\d+(?::[^}]*)?\}")
TAG = re.compile(r"</?[a-zA-Z]+[^>]*>")

HEADER = """# Black Future '88 한국어 번역 (key=번역문)
# 이 파일에는 키와 한국어 번역만 들어갑니다. 원문은 넣지 않습니다.
# 줄바꿈은 \\r 로 표기하고, @TOKEN@ 과 {0} 은 그대로 둡니다.
# tools/build_ko.py 가 작업 시트에서 자동 생성합니다.
"""


def lint(key, en, ko, errors, warnings):
    if collections.Counter(TOKEN.findall(en)) != collections.Counter(TOKEN.findall(ko)):
        errors.append(f"{key}: 토큰 불일치 EN={sorted(TOKEN.findall(en))} KO={sorted(TOKEN.findall(ko))}")
    if set(PLACEHOLDER.findall(en)) != set(PLACEHOLDER.findall(ko)):
        errors.append(f"{key}: 자리표시자 불일치 EN={PLACEHOLDER.findall(en)} KO={PLACEHOLDER.findall(ko)}")
    if len(TAG.findall(en)) != len(TAG.findall(ko)):
        warnings.append(f"{key}: 태그 개수 다름 EN={TAG.findall(en)} KO={TAG.findall(ko)}")


def read_sheet(path):
    if not os.path.exists(path):
        sys.exit(f"작업 시트가 없습니다: {path}\n먼저 python tools/extract_worksheet.py 를 실행하세요.")
    with open(path, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def read_ko(path):
    values = {}
    with open(path, encoding="utf-8-sig") as f:
        for line in f.read().splitlines():
            if line and not line.startswith("#") and "=" in line:
                key, value = line.split("=", 1)
                values[key] = value
    return values


def report(errors, warnings):
    for w in warnings:
        print("경고:", w)
    for e in errors:
        print("오류:", e)


def main():
    # 한국어 윈도우 콘솔(cp949)에서도 출력 때문에 멈추지 않게
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(errors="replace")
    ap = argparse.ArgumentParser()
    ap.add_argument("--sheet", default=os.path.join(ROOT, "work", "worksheet.csv"))
    ap.add_argument("--out", default=os.path.join(ROOT, "translation", "KO.txt"))
    ap.add_argument("--force", action="store_true", help="오류가 있어도 저장")
    ap.add_argument("--check", action="store_true", help="KO.txt를 검사만 하고 아무것도 쓰지 않음")
    ap.add_argument("--install", action="store_true", help="KO.txt를 게임의 플러그인 폴더에도 복사")
    ap.add_argument("--game", default=DEFAULT_GAME)
    args = ap.parse_args()

    rows = read_sheet(args.sheet)
    errors, warnings = [], []

    if args.check:
        en = {r["key"]: r["EN"] for r in rows if r["key"].strip()}  # 원본의 키 없는 줄("=...")은 제외
        ko = read_ko(args.out)
        for key, value in ko.items():
            if key not in en:
                warnings.append(f"{key}: 게임에 없는 키")
                continue
            lint(key, en[key], value, errors, warnings)
        report(errors, warnings)
        print(f"검사: {args.out} - 번역 {len(ko)}/{len(en)}줄, 오류 {len(errors)}건, 경고 {len(warnings)}건")
        sys.exit(1 if errors else 0)

    lines = []
    for row in rows:
        key, en = row["key"], row["EN"]
        ko = (row.get("KO") or "").strip("\ufeff")
        if not key.strip() or not ko.strip():   # \uc6d0\ubcf8\uc5d0\ub3c4 \uc788\ub294 \ube48 \ud0a4("=...")\ub294 \uc4f8\ubaa8\uac00 \uc5c6\uc5b4 \uac74\ub108\ub700
            continue
        # 셀 안에서 Alt+Enter로 넣은 실제 줄바꿈은 게임 표기(\r)로 바꾼다
        ko = ko.replace("\r\n", "\n").replace("\r", "\n").replace("\n", "\\r")
        lint(key, en, ko, errors, warnings)
        lines.append(f"{key}={ko}")

    report(errors, warnings)
    if errors and not args.force:
        sys.exit(f"오류 {len(errors)}건 - 고친 뒤 다시 실행하세요 (무시하려면 --force)")

    with open(args.out, "w", encoding="utf-8", newline="\n") as f:
        f.write(HEADER)
        f.write("\n".join(lines) + ("\n" if lines else ""))
    total = sum(1 for r in rows if r["key"].strip())
    print(f"번역 {len(lines)}/{total}줄 ({len(lines) * 100 // max(total, 1)}%) -> {args.out}")

    if args.install:
        dst_dir = os.path.join(args.game, PLUGIN_REL)
        if not os.path.isdir(dst_dir):
            sys.exit(f"게임에 한글패치가 설치돼 있지 않습니다: {dst_dir}\n먼저 배포 zip의 적용.bat으로 설치하세요.")
        shutil.copyfile(args.out, os.path.join(dst_dir, "KO.txt"))
        print(f"게임에 복사 -> {os.path.join(dst_dir, 'KO.txt')}  (게임으로 돌아가면 반영, 떠 있는 화면은 닫았다 열기)")


if __name__ == "__main__":
    main()
