using System.Text.RegularExpressions;

namespace BF88KoreanPatch
{
    /// <summary>
    /// 번역문에 이(가) 을(를) 은(는) 와(과) (으)로 처럼 두 형태를 함께 적으면
    /// 바로 앞 글자의 받침을 보고 하나를 고른다. 앞 글자로 판단할 수 없으면(영문, 공백 등) 그대로 둔다.
    /// </summary>
    public static class Josa
    {
        private static readonly Regex Pattern = new Regex(@"이\(가\)|을\(를\)|은\(는\)|와\(과\)|\(으\)로", RegexOptions.Compiled);

        // 숫자를 한국어로 읽었을 때의 받침 (0=없음, 8=ㄹ): 영 일 이 삼 사 오 육 칠 팔 구
        private static readonly int[] DigitJong = { 21, 8, 0, 16, 0, 0, 1, 8, 8, 0 };
        private const int JongRieul = 8;

        public static string Resolve(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('(') < 0) return text;
            return Pattern.Replace(text, m =>
            {
                int jong = LastJong(text, m.Index);
                if (jong < 0) return m.Value;
                bool has = jong > 0;
                switch (m.Value)
                {
                    case "이(가)": return has ? "이" : "가";
                    case "을(를)": return has ? "을" : "를";
                    case "은(는)": return has ? "은" : "는";
                    case "와(과)": return has ? "과" : "와";
                    default: return has && jong != JongRieul ? "으로" : "로"; // (으)로: ㄹ받침은 '로'
                }
            });
        }

        /// <summary>end 바로 앞 글자의 종성 번호. 없으면 0, 판단 불가면 -1. 리치 텍스트 태그와 닫는 따옴표·괄호는 건너뛴다.</summary>
        private static int LastJong(string s, int end)
        {
            int i = end - 1;
            while (i >= 0)
            {
                char c = s[i];
                if (c == '>')
                {
                    int open = s.LastIndexOf('<', i);
                    if (open < 0) return -1;
                    i = open - 1;
                    continue;
                }
                if (c == '"' || c == '\'' || c == ')' || c == ']' || c == '’' || c == '”' || c == '」' || c == '』')
                {
                    i--;
                    continue;
                }
                if (c >= '가' && c <= '힣') return (c - 0xAC00) % 28;
                if (c >= '0' && c <= '9') return DigitJong[c - '0'];
                return -1;
            }
            return -1;
        }
    }
}
