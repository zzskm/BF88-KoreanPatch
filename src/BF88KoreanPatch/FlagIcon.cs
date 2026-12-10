using UnityEngine;

namespace BF88KoreanPatch
{
    /// <summary>언어 선택 화면용 태극기 아이콘을 코드로 그린다 (이미지 파일 없이).</summary>
    internal static class FlagIcon
    {
        public static Sprite Create()
        {
            const int w = 96, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            var white = new Color32(255, 255, 255, 255);
            var red = new Color32(205, 46, 58, 255);
            var blue = new Color32(0, 71, 160, 255);
            var black = new Color32(0, 0, 0, 255);

            float cx = w / 2f, cy = h / 2f, r = h / 4f;
            // 텍스처 좌표는 y가 위로 증가. 태극의 경계축은 왼쪽 위 → 오른쪽 아래 대각선
            var axis = new Vector2(w, -h).normalized;
            var redSide = new Vector2(h, w).normalized; // 축에 수직, 오른쪽 위(빨강) 방향

            var trigramDirs = new[]
            {
                new Vector2(-w, h).normalized,  // 왼쪽 위: 건
                new Vector2(w, -h).normalized,  // 오른쪽 아래: 곤
                new Vector2(w, h).normalized,   // 오른쪽 위: 감
                new Vector2(-w, -h).normalized, // 왼쪽 아래: 리
            };
            var trigramBroken = new[]
            {
                new[] { false, false, false },
                new[] { true, true, true },
                new[] { true, false, true },
                new[] { false, true, false },
            };

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2(x + 0.5f - cx, y + 0.5f - cy);
                var c = white;
                if (p.magnitude <= r)
                {
                    bool isRed = Vector2.Dot(p, redSide) > 0;
                    if ((p + axis * (r / 2f)).magnitude <= r / 2f) isRed = true;  // 왼쪽 위 머리: 빨강
                    if ((p - axis * (r / 2f)).magnitude <= r / 2f) isRed = false; // 오른쪽 아래 머리: 파랑
                    c = isRed ? red : blue;
                }
                else
                {
                    for (int k = 0; k < 4; k++)
                    {
                        var dir = trigramDirs[k];
                        var q = p - dir * (r * 1.75f);
                        float along = Vector2.Dot(q, dir);
                        float across = Vector2.Dot(q, new Vector2(-dir.y, dir.x));
                        float barH = r / 6f, gap = r / 12f, barW = r / 2f;
                        for (int i = 0; i < 3; i++)
                        {
                            float start = -1.5f * barH - gap + i * (barH + gap);
                            if (along < start || along > start + barH || Mathf.Abs(across) > barW) continue;
                            if (trigramBroken[k][i] && Mathf.Abs(across) < gap / 1.5f) continue;
                            c = black;
                        }
                    }
                }
                px[y * w + x] = c;
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
