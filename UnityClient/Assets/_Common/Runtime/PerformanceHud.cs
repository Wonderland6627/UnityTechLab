using System;
using System.Text;
using UnityEngine;

namespace TechLab.Common
{
    /// <summary>
    /// 全专题共用的单文件 HUD（SYLLABUS §1.2）。
    ///
    /// 两个刻意的设计：
    /// 1) 文本每 <see cref="RebuildEveryFrames"/> 帧才拼一次 —— 否则 HUD 自己就是被测的分配源；
    /// 2) 只用一个多行 GUI.Label + GUI.DrawTexture，不用 GUILayout（后者每帧都产生布局对象）。
    ///
    /// 即便如此 IMGUI 自身仍有少量托管分配，所以读「绝对 GC Alloc」之前先按 F1 把 HUD 关掉。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PerformanceHud : MonoBehaviour
    {
        [SerializeField] private bool visible = true;
        [SerializeField] private KeyCode toggleKey = KeyCode.F1;

        private const int FpsWindow = 120;
        private const int RebuildEveryFrames = 6;
        private const int LineCount = 5;
        private const float LineHeight = 18f;
        private const float PanelWidth = 620f;

        private readonly float[] _frameMs = new float[FpsWindow];
        private readonly int[] _gcNow = new int[3];
        private readonly int[] _gcPrev = new int[3];
        private readonly int[] _gcAccum = new int[3];
        private readonly float[] _gcPerSec = new float[3];
        private readonly StringBuilder _sb = new StringBuilder(360);

        private MonoBehaviour _owner;
        private string _text = string.Empty;
        private int _cursor;
        private int _filled;
        private int _countdown;
        private float _secTimer;
        private bool _show;
        private GUIStyle _style;

        private static Texture2D _panel;

        public bool Visible
        {
            get { return _show; }
            set { _show = value; }
        }

        private void Awake()
        {
            _owner = GetComponent<TextbookCompareRunner>();
            if (_owner == null) _owner = GetComponent<ExperimentBase>();
            _show = visible;
            for (int i = 0; i < 3; i++) _gcPrev[i] = GC.CollectionCount(i);
            Rebuild();
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey)) _show = !_show;

            float ms = Time.unscaledDeltaTime * 1000f;
            _frameMs[_cursor] = ms;
            _cursor = (_cursor + 1) % FpsWindow;
            if (_filled < FpsWindow) _filled++;

            for (int i = 0; i < 3; i++)
            {
                _gcNow[i] = GC.CollectionCount(i);
                _gcAccum[i] += _gcNow[i] - _gcPrev[i];
                _gcPrev[i] = _gcNow[i];
            }

            _secTimer += Time.unscaledDeltaTime;
            if (_secTimer >= 1f)
            {
                for (int i = 0; i < 3; i++)
                {
                    _gcPerSec[i] = _gcAccum[i] / _secTimer;
                    _gcAccum[i] = 0;
                }
                _secTimer = 0f;
            }

            _countdown--;
            if (_countdown <= 0)
            {
                Rebuild();
                _countdown = RebuildEveryFrames;
            }
        }

        private void Rebuild()
        {
            float sum = 0f;
            for (int i = 0; i < _filled; i++) sum += _frameMs[i];
            float avgMs = _filled > 0 ? sum / _filled : 0f;
            float fps = avgMs > 0.0001f ? 1000f / avgMs : 0f;
            MemReading mem = MemProbe.Capture();

            _sb.Length = 0;
            _sb.Append("FPS ").Append(fps.ToString("F1"))
               .Append("   ").Append(avgMs.ToString("F2")).Append(" ms")
               .Append("   target ").Append(Application.targetFrameRate)
               .Append("  vSync ").Append(QualitySettings.vSyncCount)
               .Append('\n');

            _sb.Append("GC 0/1/2  ")
               .Append(_gcNow[0]).Append(" / ").Append(_gcNow[1]).Append(" / ").Append(_gcNow[2])
               .Append("   per-sec ").Append(_gcPerSec[0].ToString("F1"))
               .Append(" / ").Append(_gcPerSec[1].ToString("F1"))
               .Append(" / ").Append(_gcPerSec[2].ToString("F1"))
               .Append('\n');

            _sb.Append("Managed ").Append(MemProbe.Human(mem.Managed))
               .Append("   MonoUsed ").Append(MemProbe.Human(mem.MonoUsed))
               .Append("   MonoHeap ").Append(MemProbe.Human(mem.MonoHeap))
               .Append('\n');

            _sb.Append("Total ").Append(MemProbe.Human(mem.Total))
               .Append("   Native~ ").Append(MemProbe.Human(mem.Native))
               .Append('\n');

            _sb.Append(_owner != null ? _owner.GetType().Name : "TechLab").Append("   [F1] hide");
            _text = _sb.ToString();
        }

        private void OnGUI()
        {
            if (!_show) return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label);
                _style.fontSize = 13;
                _style.richText = false;
                _style.wordWrap = false;
                _style.normal.textColor = new Color(0.93f, 0.98f, 1f);
            }

            Rect panel = new Rect(8f, 8f, PanelWidth, LineHeight * LineCount + 16f);
            DrawPanelBackground(panel);
            GUI.Label(new Rect(panel.x + 8f, panel.y + 8f, panel.width - 16f, panel.height - 16f), _text, _style);
        }

        /// <summary>半透明底板。各专题的 HUD 共用一张 1×1 贴图，避免每个专题各建一张。</summary>
        public static void DrawPanelBackground(Rect rect)
        {
            if (_panel == null)
            {
                _panel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _panel.hideFlags = HideFlags.HideAndDontSave;
                _panel.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.58f));
                _panel.Apply();
            }
            GUI.DrawTexture(rect, _panel);
        }

        private void OnDestroy()
        {
            if (_panel != null)
            {
                Destroy(_panel);
                _panel = null;
            }
        }
    }
}
