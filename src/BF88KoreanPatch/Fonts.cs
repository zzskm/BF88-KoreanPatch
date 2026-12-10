using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Client.Game.Abilities.Timelines;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BF88KoreanPatch
{
    /// <summary>
    /// TextMeshPro(대화창, 어시스트 모드 등)용 한글 폰트.
    /// 게임의 TMP 폰트에는 한글이 없고 이 TMP 버전은 실행 중에 폰트를 만드는 기능이 없어서,
    /// 게임에 든 Noto Sans CJK(동적 폰트)로 글자를 그려 SDF 글자판을 직접 조립한다.
    /// 폰트 파일을 따로 배포하지 않아도 된다.
    /// </summary>
    internal static class KoreanTmpFont
    {
        public const string ResourcePath = "Fonts/BF88KO_SDF";
        public const string AssetName = "BF88KO SDF";

        private const int RasterSize = 48; // 글자를 그리는 크기(px)
        private const int Padding = 5;     // SDF 여백(px)
        private const int AtlasWidth = 2048;

        private static TMP_FontAsset _asset;
        private static Texture2D _atlas;
        private static readonly HashSet<char> Baked = new HashSet<char>();
        private static readonly HashSet<char> Unsupported = new HashSet<char>();
        private static bool _failed;

        private static readonly FieldInfo CacheField = AccessTools.Field(typeof(ResourceCache), "cache");
        private static readonly FieldInfo SettingsFallbackField = AccessTools.Field(typeof(TMP_Settings), "m_fallbackFontAssets");

        public static TMP_FontAsset Asset => _asset;

        public static bool IsHangul(char c) => (c >= '가' && c <= '힣') || (c >= 'ㄱ' && c <= 'ㆎ');

        public static bool ContainsHangul(string s)
        {
            for (int i = 0; i < s.Length; i++) if (IsHangul(s[i])) return true;
            return false;
        }

        /// <summary>처음 한 번: ASCII + 번역문에 쓰인 모든 글자로 만든다.</summary>
        public static void Ensure()
        {
            if (_asset != null || _failed) return;
            var set = new HashSet<char>();
            for (char c = (char)32; c < 127; c++) set.Add(c);
            foreach (var c in "·…“”‘’「」『』—–×→←↑↓★☆※○●◆■□") set.Add(c);
            foreach (var v in Translation.Ko.Values) foreach (var c in v) if (c >= 32) set.Add(c);
            Build(set);
        }

        /// <summary>글자판에 없는 글자가 나오면(닉네임, 새 번역 등) 추가해서 다시 만든다.</summary>
        public static void EnsureChars(string text)
        {
            bool nonAscii = false;
            for (int i = 0; i < text.Length; i++) if (text[i] > 127) { nonAscii = true; break; }
            if (!nonAscii) return;

            Ensure();
            if (_asset == null) return;

            HashSet<char> add = null;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < 32 || Baked.Contains(c) || Unsupported.Contains(c)) continue;
                (add ?? (add = new HashSet<char>())).Add(c);
            }
            if (add == null) return;
            var set = new HashSet<char>(Baked);
            set.UnionWith(add);
            Build(set);
        }

        private static void Build(HashSet<char> wanted)
        {
            try
            {
                var font = ResourceCache.Get<Font>(Korean.FontPath);
                if (font == null) throw new Exception("Noto 폰트를 찾을 수 없습니다: " + Korean.FontPath);

                var chars = new List<char>();
                foreach (var c in wanted)
                {
                    if (c == ' ' || font.HasCharacter(c)) chars.Add(c);
                    else Unsupported.Add(c);
                }
                chars.Sort();

                // 1) Noto 동적 폰트 텍스처에 한꺼번에 그리게 한 뒤 읽어 온다
                font.RequestCharactersInTexture(new string(chars.ToArray()), RasterSize, FontStyle.Normal);
                var srcTex = font.material.mainTexture;
                int sw, sh;
                var src = ReadAlpha(srcTex, out sw, out sh);

                // 2) 글자마다 비트맵을 잘라 SDF로 바꾼다
                var cells = new List<Cell>(chars.Count);
                foreach (var c in chars)
                {
                    CharacterInfo ci;
                    if (!font.GetCharacterInfo(c, out ci, RasterSize, FontStyle.Normal)) { Unsupported.Add(c); continue; }
                    var cell = new Cell { Ch = c, Info = ci, W = ci.glyphWidth, H = ci.glyphHeight };
                    if (cell.W > 0 && cell.H > 0) cell.Sdf = MakeSdf(src, sw, sh, ci, cell.W, cell.H);
                    cells.Add(cell);
                }

                // 3) 선반식으로 배치
                int x = 0, y = 0, rowH = 0;
                foreach (var cell in cells.OrderByDescending(k => k.H))
                {
                    if (cell.Sdf == null) continue;
                    int cw = cell.W + Padding * 2, ch = cell.H + Padding * 2;
                    if (x + cw > AtlasWidth) { x = 0; y += rowH + 1; rowH = 0; }
                    cell.X = x; cell.Y = y; // Y는 위에서부터 (TMP 기준)
                    x += cw + 1;
                    rowH = Math.Max(rowH, ch);
                }
                int atlasH = 64;
                while (atlasH < y + rowH) atlasH *= 2;

                // 4) 글자판 텍스처 (Alpha8, 아래쪽 행부터)
                var pixels = new byte[AtlasWidth * atlasH];
                foreach (var cell in cells)
                {
                    if (cell.Sdf == null) continue;
                    int cw = cell.W + Padding * 2, ch = cell.H + Padding * 2;
                    int baseRow = atlasH - cell.Y - ch;
                    for (int r = 0; r < ch; r++)
                        Buffer.BlockCopy(cell.Sdf, r * cw, pixels, (baseRow + r) * AtlasWidth + cell.X, cw);
                }
                var atlas = new Texture2D(AtlasWidth, atlasH, TextureFormat.Alpha8, false, true)
                {
                    name = AssetName + " Atlas",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontUnloadUnusedAsset,
                };
                atlas.LoadRawTextureData(pixels);
                atlas.Apply(false, true);
                if (Plugin.DumpTmpAtlas.Value) DumpPng(pixels, AtlasWidth, atlasH);

                // 5) TMP 글자 정보
                var glyphs = new List<TMP_Glyph>(cells.Count);
                foreach (var cell in cells)
                {
                    var ci = cell.Info;
                    glyphs.Add(new TMP_Glyph
                    {
                        id = cell.Ch,
                        x = cell.Sdf == null ? 0 : cell.X + Padding,
                        y = cell.Sdf == null ? 0 : cell.Y + Padding,
                        width = cell.W,
                        height = cell.H,
                        xOffset = ci.minX,
                        yOffset = ci.maxY,
                        xAdvance = ci.advance,
                        scale = 1f,
                    });
                }

                float ascender = font.ascent > 0 && font.fontSize > 0 ? font.ascent * (float)RasterSize / font.fontSize : RasterSize * 0.88f;
                var face = new FaceInfo
                {
                    Name = AssetName,
                    PointSize = RasterSize,
                    Scale = 1f,
                    Ascender = ascender,
                    Descender = ascender - RasterSize,
                    LineHeight = RasterSize * 1.2f,
                    Baseline = 0f,
                    SuperscriptOffset = ascender,
                    SubscriptOffset = (ascender - RasterSize) * 0.5f,
                    SubSize = 0.5f,
                    Underline = -RasterSize * 0.1f,
                    UnderlineThickness = RasterSize * 0.05f,
                    strikethroughThickness = RasterSize * 0.05f,
                    Padding = Padding,
                    AtlasWidth = AtlasWidth,
                    AtlasHeight = atlasH,
                };

                bool first = _asset == null;
                var asset = _asset ?? ScriptableObject.CreateInstance<TMP_FontAsset>();
                asset.name = AssetName;
                asset.hideFlags = HideFlags.DontUnloadUnusedAsset;
                asset.fontAssetType = TMP_FontAsset.FontAssetTypes.SDF;
                asset.AddFaceInfo(face);
                asset.atlas = atlas;
                asset.AddGlyphInfo(glyphs.ToArray());
                asset.AddKerningInfo(new KerningTable());
                if (asset.fallbackFontAssets == null) asset.fallbackFontAssets = new List<TMP_FontAsset>();

                var mat = asset.material;
                if (mat == null)
                {
                    var template = FindSdfTemplate();
                    if (template == null) throw new Exception("본보기로 쓸 TMP SDF 머티리얼을 찾지 못했습니다");
                    mat = new Material(template) { name = AssetName + " Material", hideFlags = HideFlags.DontUnloadUnusedAsset };
                    asset.material = mat;
                }
                mat.SetTexture("_MainTex", atlas);
                mat.SetFloat("_TextureWidth", AtlasWidth);
                mat.SetFloat("_TextureHeight", atlasH);
                mat.SetFloat("_GradientScale", Padding + 1);

                asset.ReadFontDefinition();

                if (_atlas != null) UnityEngine.Object.Destroy(_atlas);
                _atlas = atlas;
                _asset = asset;
                Baked.Clear();
                foreach (var cell in cells) Baked.Add(cell.Ch);

                Register(asset);
                if (!first) TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, asset);
                Plugin.Log.LogInfo($"TextMeshPro 한글 폰트 {(first ? "생성" : "갱신")}: {cells.Count}자, 글자판 {AtlasWidth}x{atlasH}");
            }
            catch (Exception e)
            {
                _failed = true;
                // 없는 폰트로 바꾸면 TMP가 null 폰트로 깨지므로 교체 자체를 뺀다 (원래 폰트 + 네모 글자로 남음)
                if (_asset == null) Korean.Data.FontReplacements.Remove("visitor1 SDF");
                Plugin.Log.LogError("TextMeshPro 한글 폰트를 만들지 못했습니다. 대화창 등은 한글이 네모로 보일 수 있습니다.\n" + e);
            }
        }

        private static void Register(TMP_FontAsset asset)
        {
            // FontReplacements["visitor1 SDF"]가 이 경로를 ResourceCache에서 찾는다
            var cache = CacheField?.GetValue(null) as Dictionary<string, UnityEngine.Object>;
            if (cache != null) cache[ResourcePath] = asset;

            // 폰트 교체를 거치지 않는 TMP 글자도 한글이 나오도록 전역 대체 폰트에 등록
            var settings = TMP_Settings.instance;
            if (settings != null)
            {
                var list = TMP_Settings.fallbackFontAssets;
                if (list == null && SettingsFallbackField != null)
                {
                    list = new List<TMP_FontAsset>();
                    SettingsFallbackField.SetValue(settings, list);
                }
                if (list != null && !list.Contains(asset)) list.Add(asset);
            }
        }

        /// <summary>문제 확인용: 글자판을 플러그인 폴더에 PNG로 저장 (설정 Debug.DumpTmpAtlas)</summary>
        private static void DumpPng(byte[] alpha, int w, int h)
        {
            try
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                var px = new Color32[alpha.Length];
                for (int i = 0; i < alpha.Length; i++) { byte a = alpha[i]; px[i] = new Color32(a, a, a, 255); }
                tex.SetPixels32(px);
                tex.Apply(false);
                var path = System.IO.Path.Combine(Plugin.PluginDir, "tmp_atlas.png");
                System.IO.File.WriteAllBytes(path, ImageConversion.EncodeToPNG(tex));
                UnityEngine.Object.Destroy(tex);
                Plugin.Log.LogInfo("글자판 저장: " + path);
            }
            catch (Exception e) { Plugin.Log.LogWarning("글자판 저장 실패: " + e.Message); }
        }

        private static Material FindSdfTemplate()
        {
            foreach (var path in new[] { "Fonts/visitor1 SDF", "Fonts/Zpix_SDF", "Fonts/PIXELMPLUS12-REGULAR_SDF" })
            {
                try
                {
                    var fa = ResourceCache.Get<TMP_FontAsset>(path);
                    if (fa != null && fa.material != null && fa.material.HasProperty("_GradientScale")) return fa.material;
                }
                catch { }
            }
            foreach (var fa in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                if (fa != null && fa != _asset && fa.material != null && fa.material.HasProperty("_GradientScale")) return fa.material;
            return null;
        }

        private sealed class Cell
        {
            public char Ch;
            public CharacterInfo Info;
            public int W, H, X, Y;
            public byte[] Sdf; // (W+2P)x(H+2P), 아래쪽 행부터
        }

        /// <summary>읽기 불가 텍스처(동적 폰트 텍스처)의 알파값을 GPU를 거쳐 읽는다. 아래쪽 행부터.</summary>
        private static byte[] ReadAlpha(Texture tex, out int w, out int h)
        {
            w = tex.width; h = tex.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = tmp.GetPixels32();
            UnityEngine.Object.Destroy(tmp);
            var a = new byte[px.Length];
            for (int i = 0; i < px.Length; i++) a[i] = px[i].a;
            return a;
        }

        private static byte[] MakeSdf(byte[] src, int sw, int sh, CharacterInfo ci, int w, int h)
        {
            int cw = w + Padding * 2, ch = h + Padding * 2;
            var alpha = new float[cw * ch];
            Vector2 bl = ci.uvBottomLeft, br = ci.uvBottomRight, tl = ci.uvTopLeft;
            for (int gy = 0; gy < h; gy++)
            {
                for (int gx = 0; gx < w; gx++)
                {
                    // 글자가 회전/뒤집혀 저장돼 있어도 UV 네 귀퉁이로 위치를 구한다
                    float u = (gx + 0.5f) / w, v = (gy + 0.5f) / h;
                    Vector2 uv = bl + (br - bl) * u + (tl - bl) * v;
                    int px = Mathf.Clamp((int)(uv.x * sw), 0, sw - 1);
                    int py = Mathf.Clamp((int)(uv.y * sh), 0, sh - 1);
                    alpha[(gy + Padding) * cw + gx + Padding] = src[py * sw + px] / 255f;
                }
            }

            int n = cw * ch;
            var toInside = new double[n];  // 바깥 픽셀 → 가장 가까운 안쪽 픽셀까지 거리²
            var toOutside = new double[n]; // 안쪽 픽셀 → 가장 가까운 바깥 픽셀까지 거리²
            for (int i = 0; i < n; i++)
            {
                bool inside = alpha[i] >= 0.5f;
                toInside[i] = inside ? 0 : Inf;
                toOutside[i] = inside ? Inf : 0;
            }
            Edt(toInside, cw, ch);
            Edt(toOutside, cw, ch);

            float spread = Padding + 1; // _GradientScale
            var result = new byte[n];
            for (int i = 0; i < n; i++)
            {
                float a = alpha[i];
                float d; // 양수 = 글자 바깥
                if (a > 0f && a < 1f) d = 0.5f - a; // 경계 픽셀은 안티에일리어싱 값으로 미세 위치
                else if (a >= 0.5f) d = -((float)Math.Sqrt(toOutside[i]) - 0.5f);
                else d = (float)Math.Sqrt(toInside[i]) - 0.5f;
                float val = Mathf.Clamp01(0.5f - d / (2f * spread));
                result[i] = (byte)Mathf.RoundToInt(val * 255f);
            }
            return result;
        }

        private const double Inf = 1e20;

        // Felzenszwalb & Huttenlocher 거리 변환 (제곱 거리)
        private static void Edt(double[] g, int w, int h)
        {
            int m = Math.Max(w, h);
            var f = new double[m];
            var d = new double[m];
            var v = new int[m];
            var z = new double[m + 1];
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++) f[y] = g[y * w + x];
                Edt1D(f, h, d, v, z);
                for (int y = 0; y < h; y++) g[y * w + x] = d[y];
            }
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++) f[x] = g[y * w + x];
                Edt1D(f, w, d, v, z);
                for (int x = 0; x < w; x++) g[y * w + x] = d[x];
            }
        }

        private static void Edt1D(double[] f, int n, double[] d, int[] v, double[] z)
        {
            int k = 0;
            v[0] = 0;
            z[0] = -Inf;
            z[1] = Inf;
            for (int q = 1; q < n; q++)
            {
                double s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2.0 * q - 2.0 * v[k]);
                while (s <= z[k])
                {
                    k--;
                    s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2.0 * q - 2.0 * v[k]);
                }
                k++;
                v[k] = q;
                z[k] = s;
                z[k + 1] = Inf;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                double dq = q - v[k];
                d[q] = dq * dq + f[v[k]];
            }
        }
    }

    /// <summary>
    /// 한글이 없는 폰트(Long_Shot, DIN, Orbitron 등)로 된 UI 글자에 한글이 들어오면 Noto로 바꾼다.
    /// 게임의 폰트 교체 표(FontReplacements)에 없는 폰트 때문에 글자가 빈칸으로 나오는 것을 막는다.
    /// </summary>
    internal static class UiFontFallback
    {
        private static readonly ConditionalWeakTable<Text, Font> Originals = new ConditionalWeakTable<Text, Font>();
        private static readonly HashSet<string> Logged = new HashSet<string>();
        private static Font _noto;
        private static int _traceCount;

        // 게임에 든 폰트 중 한글이 있는 것은 Noto Sans CJK뿐이다.
        // Font.HasCharacter는 동적 폰트에서 믿을 수 없어(없는데 true) 이름으로 판단한다.
        private static bool HasHangulFont(Font f) => f.name.StartsWith("NotoSansCJK", StringComparison.Ordinal);

        public static void Apply(Text t, string value)
        {
            var f = t.font;
            if (f == null || !KoreanTmpFont.ContainsHangul(value) || HasHangulFont(f)) return;
            if (_noto == null) _noto = ResourceCache.Get<Font>(Korean.FontPath);
            if (_noto == null || f == _noto) return;

            Font dummy;
            if (!Originals.TryGetValue(t, out dummy)) Originals.Add(t, f);
            t.font = _noto;
            if (Logged.Add(f.name)) Plugin.Log.LogInfo($"한글이 없는 폰트 '{f.name}' → Noto로 대체");
        }

        /// <summary>
        /// Noto는 원래 폰트보다 줄 높이가 커서(글자 크기의 약 1.45배), 칸 높이가 한 줄보다 작으면
        /// Unity가 줄을 통째로 숨긴다(VerticalWrapMode.Truncate). 그런 칸만 넘침 허용으로 바꾼다.
        /// </summary>
        public static void FixClipping(Text t, string value)
        {
            if (t.verticalOverflow != VerticalWrapMode.Truncate || t.resizeTextForBestFit) return;
            if (!KoreanTmpFont.ContainsHangul(value)) return;
            var f = t.font;
            if (f == null) return;
            float ratio = f.lineHeight > 0 && f.fontSize > 0 ? (float)f.lineHeight / f.fontSize : 1.45f;
            float lineH = t.fontSize * ratio * t.lineSpacing;
            float h = t.rectTransform.rect.height;
            // Unity는 실제 그릴 때 화면 배율·반올림으로 줄을 조금 더 높게 잡는다 (칸 44 / 계산 43인데 숨겨진 사례).
            // 한 줄짜리 칸(1.5줄 미만)은 모두 넘침 허용: 들어가는 글자는 모양이 그대로이고, 안 들어가던 글자만 보이게 된다
            if (h <= 0f || h >= lineH * 1.5f) return;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (Logged.Add("clip:" + PathOf(t)))
                Plugin.Log.LogInfo($"줄이 칸보다 높아 숨겨지던 글자 표시: '{PathOf(t)}' (칸 {h:0}, 줄 {lineH:0}, 크기 {t.fontSize})");
        }

        /// <summary>문제 확인용(설정 Debug.TraceText): 한글이 들어간 UI 글자의 상태를 로그에 남긴다.</summary>
        public static void Trace(Text t, string value)
        {
            if (!Plugin.TraceText.Value || _traceCount >= 300 || !KoreanTmpFont.ContainsHangul(value)) return;
            if (!Logged.Add("trace:" + PathOf(t) + "|" + value)) return; // 같은 글자 반복(자막, 일시정지 메뉴)은 한 번만
            _traceCount++;
            var r = t.rectTransform.rect;
            var shortText = value.Replace("\n", "\\n");
            if (shortText.Length > 24) shortText = shortText.Substring(0, 24) + "…";
            Plugin.Log.LogInfo($"[글자추적] {PathOf(t)} | 폰트={(t.font != null ? t.font.name : "null")} 크기={t.fontSize} 칸={r.width:0}x{r.height:0} " +
                               $"가로={t.horizontalOverflow} 세로={t.verticalOverflow} 맞춤={t.resizeTextForBestFit} 색={t.color} " +
                               $"재질={(t.material != null ? t.material.name : "null")} 켜짐={t.isActiveAndEnabled} \"{shortText}\"");
        }

        private static string PathOf(Component c)
        {
            var tr = c.transform;
            var s = tr.name;
            for (int i = 0; i < 3 && tr.parent != null; i++) { tr = tr.parent; s = tr.name + "/" + s; }
            return s;
        }

        /// <summary>다른 언어로 바꾼 뒤에는 원래 폰트로 되돌린다.</summary>
        public static void Restore(Text t)
        {
            Font orig;
            if (!Originals.TryGetValue(t, out orig)) return;
            Originals.Remove(t);
            if (orig != null) t.font = orig;
        }
    }
}
