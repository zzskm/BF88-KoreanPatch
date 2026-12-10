"""내 게임 설치본에서 번역 작업 시트(CSV)를 만든다.

결과물에는 게임 원문(EN/JP/ZHS)이 들어가므로 work/ 폴더에만 저장하고 저장소에는 올리지 않는다.
이미 번역한 내용(translation/KO.txt)과 기존 시트의 note 열은 자동으로 합쳐진다.

사용법:
    python tools/extract_worksheet.py [--game "게임 설치 폴더"] [--out work/worksheet.csv]
"""
import argparse
import csv
import os
import sys

import UnityPy

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Black Future '88"
SOURCES = ["EN_us", "JP", "ZHS"]  # 게임 내 TextAsset 이름 (Loc/xxx)


def parse_game_text(text):
    """게임의 LocLookup과 같은 규칙: '='가 정확히 하나인 줄만, 같은 키는 뒤의 값이 이긴다."""
    values, order = {}, []
    for line in text.splitlines():
        parts = line.split("=")
        if len(parts) != 2:
            continue
        key, value = parts
        if key not in values:
            order.append(key)
        values[key] = value
    return values, order


def load_ko(path):
    values = {}
    if os.path.exists(path):
        with open(path, encoding="utf-8-sig") as f:
            for line in f.read().splitlines():
                if not line or line.startswith("#") or "=" not in line:
                    continue
                key, value = line.split("=", 1)
                values[key] = value
    return values


def load_notes(path):
    notes = {}
    if os.path.exists(path):
        with open(path, encoding="utf-8-sig", newline="") as f:
            for row in csv.DictReader(f):
                if row.get("note"):
                    notes[row["key"]] = row["note"]
    return notes


def main():
    # 한국어 윈도우 콘솔(cp949)에서도 출력 때문에 멈추지 않게
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(errors="replace")
    ap = argparse.ArgumentParser()
    ap.add_argument("--game", default=DEFAULT_GAME)
    ap.add_argument("--out", default=os.path.join(ROOT, "work", "worksheet.csv"))
    ap.add_argument("--ko", default=os.path.join(ROOT, "translation", "KO.txt"))
    args = ap.parse_args()

    assets = os.path.join(args.game, "BlackFuture'88_Data", "resources.assets")
    if not os.path.exists(assets):
        sys.exit(f"게임 파일을 찾을 수 없습니다: {assets}\n--game 으로 설치 폴더를 지정하세요.")

    print("게임 데이터 읽는 중... (1분 정도 걸릴 수 있음)")
    texts = {}
    for obj in UnityPy.load(assets).objects:
        if obj.type.name != "TextAsset":
            continue
        data = obj.read()
        if data.m_Name in SOURCES:
            raw = data.m_Script
            if isinstance(raw, bytes):
                raw = raw.decode("utf-8-sig", errors="replace")
            texts[data.m_Name] = raw
    missing = [s for s in SOURCES if s not in texts]
    if missing:
        sys.exit(f"원문을 찾지 못했습니다: {missing}")

    en, order = parse_game_text(texts["EN_us"])
    jp, _ = parse_game_text(texts["JP"])
    zh, _ = parse_game_text(texts["ZHS"])
    ko = load_ko(args.ko)
    notes = load_notes(args.out)

    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    with open(args.out, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(["key", "EN", "JP", "ZHS", "KO", "note"])
        for key in order:
            w.writerow([key, en[key], jp.get(key, ""), zh.get(key, ""), ko.get(key, ""), notes.get(key, "")])

    done = sum(1 for k in order if ko.get(k))
    print(f"{len(order)}줄 (번역됨 {done}) -> {args.out}")
    orphan = sorted(set(ko) - set(order))
    if orphan:
        print(f"주의: 게임에 없는 키 {len(orphan)}개가 KO.txt에 있습니다: {orphan[:5]}")


if __name__ == "__main__":
    main()
