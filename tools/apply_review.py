"""검토표(CSV)에서 채택한 제안을 작업 시트의 KO 열에 반영한다.

검토표 열: 채택, 분류, 키, 영어 원문, 지금, 제안, 이유
  - 채택 칸이 O(또는 o, ○, Y, 1)인 줄만 반영합니다. X나 빈칸은 건너뜁니다.
  - 제안 칸을 직접 고쳐서 O로 두면 고친 문장이 들어갑니다.
  - 검토표는 영어 원문을 담고 있으므로 work/ 폴더에만 둡니다(git에 올리지 않음).

사용법:
    python tools/apply_review.py work/톤검토.csv             # 시트에 반영 → KO.txt 생성(검사 포함)
    python tools/apply_review.py work/톤검토.csv --install   # + 내 게임에도 바로 복사
"""
import argparse
import csv
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
YES = {"o", "○", "y", "yes", "1", "예"}


def main():
    # 한국어 윈도우 콘솔(cp949)에서도 출력 때문에 멈추지 않게
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(errors="replace")
    ap = argparse.ArgumentParser()
    ap.add_argument("review")
    ap.add_argument("--sheet", default=os.path.join(ROOT, "work", "worksheet.csv"))
    ap.add_argument("--out", default=os.path.join(ROOT, "translation", "KO.txt"),
                    help="만들 KO.txt 경로 (미리보기는 다른 경로로)")
    ap.add_argument("--install", action="store_true")
    args = ap.parse_args()

    with open(args.review, encoding="utf-8-sig", newline="") as f:
        review = list(csv.DictReader(f))
    picked = {r["키"]: r["제안"] for r in review if (r.get("채택") or "").strip().lower() in YES}

    with open(args.sheet, encoding="utf-8-sig", newline="") as f:
        reader = csv.DictReader(f)
        fields, rows = reader.fieldnames, list(reader)

    changed, missing = 0, set(picked)
    for row in rows:
        if row["key"] in picked:
            missing.discard(row["key"])
            if row["KO"] != picked[row["key"]]:
                row["KO"] = picked[row["key"]]
                changed += 1
    for key in sorted(missing):
        print("경고: 시트에 없는 키", key)

    with open(args.sheet, "w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)
    print(f"채택 {len(picked)}줄 / 검토표 {len(review)}줄, 시트에서 바뀐 줄 {changed}개", flush=True)

    cmd = [sys.executable, "-X", "utf8", os.path.join(ROOT, "tools", "build_ko.py"),
           "--sheet", args.sheet, "--out", args.out]
    if args.install:
        cmd.append("--install")
    sys.exit(subprocess.call(cmd))


if __name__ == "__main__":
    main()
