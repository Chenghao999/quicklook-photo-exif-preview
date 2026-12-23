using System;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Converts the plugin's Simplified Chinese UI strings to Traditional Chinese (Taiwan / Hong Kong
    /// wording) for <see cref="UiLanguage.ChineseTraditional"/> (Windows display language zh-TW,
    /// zh-HK, zh-MO or zh-Hant*).
    ///
    /// The Simplified strings stay the single maintained Chinese source: <see cref="FromSimplified"/>
    /// first applies a small set of phrase replacements for wording that differs from Mainland usage
    /// (文件 → 檔案, 信息 → 資訊, 软件 → 軟體, 扩展 → 擴充功能, ...), then maps the remaining Simplified
    /// characters one by one. Pure ASCII / digit text passes through unchanged.
    /// </summary>
    public static class ChineseTraditional
    {
        // Phrases that differ from Mainland wording, applied in order before the character map.
        private static readonly string[][] Phrases =
        {
            new[] { "制造商", "製造商" },
            new[] { "运行库", "執行階段程式庫" },
            new[] { "序列号", "序號" },
            new[] { "所有者", "擁有者" },
            new[] { "传感器", "感光元件" },
            new[] { "位图", "點陣圖" },
            new[] { "标签", "標籤" },
            new[] { "自定义", "自訂" },
            new[] { "数字化", "數位化" },
            new[] { "文件", "檔案" },
            new[] { "信息", "資訊" },
            new[] { "软件", "軟體" },
            new[] { "固件", "韌體" },
            new[] { "图像", "影像" },
            new[] { "用户", "使用者" },
            new[] { "注释", "註解" },
            new[] { "视频", "視訊" },
            new[] { "获取", "取得" },
            new[] { "支持", "支援" },
            new[] { "加载", "載入" },
            new[] { "插件", "外掛程式" },
            new[] { "内置", "內建" },
            new[] { "界面", "介面" },
            new[] { "扩展", "擴充功能" },
            new[] { "生成", "產生" },
            new[] { "创建", "建立" },
            new[] { "检测", "偵測" },
            new[] { "返回", "傳回" },
            new[] { "程序", "程式" },
        };

        // Simplified → Traditional, one-to-one (same index in both strings).
        private const string Simplified = "与丝个为义仅价优传偿关内写准创动区压参变号围图场处头对并库应异张强录户扩报换摄数无时显机权来标检没测灯点码签类纬线经统缩节荧获补规视览证评详误读败赖转软载输过运这释钨链锐错镜门闪闭间阴隐预频风饱验顶国";
        private const string Traditional = "與絲個為義僅價優傳償關內寫準創動區壓參變號圍圖場處頭對並庫應異張強錄戶擴報換攝數無時顯機權來標檢沒測燈點碼簽類緯線經統縮節螢獲補規視覽證評詳誤讀敗賴轉軟載輸過運這釋鎢鏈銳錯鏡門閃閉間陰隱預頻風飽驗頂國";

        private static readonly char[] Map = BuildMap();

        public static string FromSimplified(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            string result = text;
            if (HasNonAscii(result))
            {
                for (int i = 0; i < Phrases.Length; i++)
                    result = result.Replace(Phrases[i][0], Phrases[i][1]);
            }

            char[] chars = null;
            for (int i = 0; i < result.Length; i++)
            {
                char original = result[i];
                char mapped = original < 0x4E00 || original > 0x9FFF ? original : Map[original - 0x4E00];
                if (mapped == original)
                    continue;
                if (chars == null)
                    chars = result.ToCharArray();
                chars[i] = mapped;
            }

            return chars == null ? result : new string(chars);
        }

        private static bool HasNonAscii(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] > 0x7F)
                    return true;
            }
            return false;
        }

        private static char[] BuildMap()
        {
            var map = new char[0x9FFF - 0x4E00 + 1];
            for (int i = 0; i < map.Length; i++)
                map[i] = (char)(0x4E00 + i);
            for (int i = 0; i < Simplified.Length && i < Traditional.Length; i++)
                map[Simplified[i] - 0x4E00] = Traditional[i];
            return map;
        }
    }
}
