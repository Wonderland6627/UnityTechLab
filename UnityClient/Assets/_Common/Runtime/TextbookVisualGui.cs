using UnityEngine;

namespace TechLab.Common
{
    /// <summary>
    /// 传给切片可视化图解的运行态上下文：图解动画进度严格绑定 B / A 的运行时间，
    /// 未运行或暂停时不会自动播放。
    /// </summary>
    public struct TextbookVisualContext
    {
        public float BadTime;
        public float GoodTime;
        public bool BadRunning;
        public bool GoodRunning;
    }

    /// <summary>
    /// 教科书切片通用的 OnGUI 动态可视化绘制工具。
    /// 统一管理字体样式、配色、B/A 双行布局与常用方块/进度条原语，避免各切片重复造轮子。
    /// </summary>
    public static class TextbookVisualGui
    {
        public static readonly Color32 BgSlot = new Color32(42, 52, 66, 255);
        public static readonly Color32 BgDark = new Color32(28, 36, 48, 255);
        public static readonly Color32 Bad = new Color32(232, 132, 132, 255);
        public static readonly Color32 BadDim = new Color32(138, 74, 74, 230);
        public static readonly Color32 BadSubtle = new Color32(90, 56, 60, 255);
        public static readonly Color32 Good = new Color32(106, 215, 183, 255);
        public static readonly Color32 GoodDim = new Color32(58, 128, 112, 255);
        public static readonly Color32 GoodSubtle = new Color32(44, 78, 74, 255);
        public static readonly Color32 Warn = new Color32(235, 178, 98, 255);
        public static readonly Color32 Blue = new Color32(94, 168, 249, 255);
        public static readonly Color32 BlueDim = new Color32(58, 86, 118, 255);

        private static GUIStyle _title;
        private static GUIStyle _titleActive;
        private static GUIStyle _cell;
        private static GUIStyle _cellLight;

        private static void EnsureStyles()
        {
            if (_title != null) return;

            _title = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            _title.normal.textColor = new Color32(198, 214, 232, 255);

            _titleActive = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            _titleActive.normal.textColor = new Color32(245, 250, 255, 255);

            _cell = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            _cell.normal.textColor = new Color32(16, 22, 30, 255);

            _cellLight = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            _cellLight.normal.textColor = new Color32(224, 236, 248, 255);
        }

        /// <summary>把可视化区域均分为上下两行（上行 B，下行 A）。</summary>
        public static void SplitTwoRows(Rect area, out Rect badRow, out Rect goodRow, float gap = 10f)
        {
            float halfH = (area.height - gap) * 0.5f;
            badRow = new Rect(area.x, area.y, area.width, halfH);
            goodRow = new Rect(area.x, area.y + halfH + gap, area.width, halfH);
        }

        /// <summary>绘制单行标题（含运行状态前缀），并返回标题下方的内容绘制区域。</summary>
        public static Rect DrawRowHeader(Rect row, string text, bool running, float elapsed)
        {
            EnsureStyles();
            string prefix = running ? "[运行中] " : (elapsed > 0.001f ? "[已暂停] " : "[待运行] ");
            GUI.Label(new Rect(row.x, row.y, row.width, 20f), prefix + text, running ? _titleActive : _title);
            return new Rect(row.x, row.y + 22f, row.width, Mathf.Max(4f, row.height - 24f));
        }

        public static void FillRect(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        public static void DrawCell(Rect rect, Color bg, string text, bool lightText = false)
        {
            EnsureStyles();
            FillRect(rect, bg);
            if (!string.IsNullOrEmpty(text))
                GUI.Label(rect, text, lightText ? _cellLight : _cell);
        }

        public static void DrawBar(Rect rect, float ratio, Color trackBg, Color fillColor, string text, bool lightText = false)
        {
            EnsureStyles();
            FillRect(rect, trackBg);
            float w = rect.width * Mathf.Clamp01(ratio);
            if (w > 0.5f) FillRect(new Rect(rect.x, rect.y, w, rect.height), fillColor);
            if (!string.IsNullOrEmpty(text))
                GUI.Label(rect, text, lightText ? _cellLight : _cell);
        }

        /// <summary>计算第 index 个等宽槽位的矩形。</summary>
        public static Rect SlotRect(Rect area, int index, int count, float gap = 4f)
        {
            float w = (area.width - (count - 1) * gap) / count;
            return new Rect(area.x + index * (w + gap), area.y, w, area.height);
        }
    }
}
