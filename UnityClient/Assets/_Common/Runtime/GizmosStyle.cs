using UnityEngine;

namespace TechLab.Common
{
    /// <summary>
    /// 全专题统一配色与 Gizmos 图元（§1.2）。只能在 OnDrawGizmos* 里调用。
    /// 灰 = 基线，青 = 对照，红 = 命中，黄 = 路径。
    /// </summary>
    public static class GizmosStyle
    {
        public static readonly Color Baseline = new Color(0.62f, 0.62f, 0.62f, 1f);
        public static readonly Color Variant = new Color(0.16f, 0.85f, 0.96f, 1f);
        public static readonly Color Hit = new Color(1f, 0.26f, 0.26f, 1f);
        public static readonly Color Path = new Color(1f, 0.84f, 0.12f, 1f);

        private static GUIStyle _labelStyle;

        /// <summary>场景视图文字。Gizmos 没有文字 API，Editor 下用 Handles.Label；Player 里是空操作。</summary>
        public static void DrawLabel(Vector3 position, string text, Color color)
        {
#if UNITY_EDITOR
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(UnityEditor.EditorStyles.boldLabel);
                _labelStyle.fontSize = 11;
            }
            _labelStyle.normal.textColor = color;
            UnityEditor.Handles.Label(position, text, _labelStyle);
#endif
        }

        public static void DrawAABB(Bounds bounds, Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }

        public static void DrawArrow(Vector3 from, Vector3 to, Color color, float headSize = 0.25f)
        {
            Gizmos.color = color;
            Gizmos.DrawLine(from, to);

            Vector3 dir = to - from;
            if (dir.sqrMagnitude < 1e-8f) return;

            Vector3 forward = dir.normalized;
            Vector3 up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.99f ? Vector3.right : Vector3.up;
            Vector3 side = Vector3.Cross(forward, up).normalized * headSize;
            Vector3 back = to - forward * headSize * 1.6f;

            Gizmos.DrawLine(to, back + side);
            Gizmos.DrawLine(to, back - side);
        }
    }
}
