using System;
using System.Diagnostics;
using UnityEngine;

namespace TechLab.Common
{
    /// <summary>
    /// 教科书切片的共用运行壳：左侧选切片，同一时刻只跑 B 或只跑 A。
    /// 一键 AB 会先跑完 B、清场，再跑 A，并把两侧成绩留在卡片上。
    ///
    /// 不把 A 和 B 放到两个线程里同时跑：Unity API 只能在主线程调用，
    /// 而且 GC 会停住整个进程，B 触发的回收会把 A 一起卡住。
    /// </summary>
    public abstract class TextbookCompareRunner : MonoBehaviour
    {
        private const int WaveFrames = 60;
        private const float AbSeconds = 3f;
        private const float HoldSeconds = 1.2f;
        private const int WarmupFrames = 8;

        private static readonly Color Panel = new Color32(19, 27, 38, 255);
        private static readonly Color Track = new Color32(43, 54, 70, 255);
        private static readonly Color Blue = new Color32(94, 168, 249, 255);
        private static readonly Color Teal = new Color32(106, 215, 183, 255);
        private static readonly Color Amber = new Color32(247, 205, 133, 255);
        private static readonly Color Text = new Color32(238, 244, 252, 255);
        private static readonly Color Muted = new Color32(174, 192, 213, 255);
        private static readonly Color BadTint = new Color32(232, 132, 132, 255);

        private enum RunMode
        {
            Idle = 0,
            Bad = 1,
            Good = 2,
            AutoAb = 3,
        }

        private enum AbPhase
        {
            None = 0,
            Bad = 1,
            Gap = 2,
            Good = 3,
            Done = 4,
        }

        private sealed class SideScore
        {
            public bool Has;
            public long AllocPerFrame = -1;
            public double MedianMs;
            public int Collections;
            public long MemoryDelta;
            public long TotalDelta;
            public string Extra = string.Empty;
            public readonly float[] MsWave = new float[WaveFrames];
            public readonly long[] AllocWave = new long[WaveFrames];
            public int WaveCount;
            public int WaveCursor;
        }

        [SerializeField] private int targetFrameRate = 120;

        private ITextbookCase[] _cases = Array.Empty<ITextbookCase>();
        private int _selected;
        private RunMode _mode;
        private AbPhase _abPhase;
        private bool _prepared;
        private bool _runningGood;
        private float _phaseElapsed;
        private int _liveFrames;
        private int _gcAtStart;
        private long _memAtStart;
        private long _totalAtStart;
        private int _waveCursor;
        private int _waveFilled;

        private readonly Stopwatch _timer = new Stopwatch();
        private readonly BenchStats _liveStats = new BenchStats();
        private readonly float[] _liveMs = new float[WaveFrames];
        private readonly long[] _liveAlloc = new long[WaveFrames];
        private readonly SideScore _badScore = new SideScore();
        private readonly SideScore _goodScore = new SideScore();

        private AllocMeter _meter;
        private PerformanceHud _hud;
        private long _liveAllocSum;
        private int _liveAllocSamples;
        private bool _showVisual;
        private float _badVisualTime;
        private float _goodVisualTime;

        private Font _font;
        private GUIStyle _title;
        private GUIStyle _heading;
        private GUIStyle _body;
        private GUIStyle _muted;
        private GUIStyle _button;
        private GUIStyle _small;

        protected abstract string TopicTitle { get; }
        protected abstract ITextbookCase[] CreateCases();

        private ITextbookCase Current
        {
            get { return _cases[_selected]; }
        }

        private bool Busy
        {
            get { return _mode != RunMode.Idle; }
        }

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFrameRate;
            _hud = GetComponent<PerformanceHud>();
            _meter = new AllocMeter();
            _cases = CreateCases();
            if (_cases == null || _cases.Length == 0)
                throw new InvalidOperationException(GetType().Name + " 没有注册任何切片。");
        }

        private void OnDestroy()
        {
            StopAndCleanup();
            _meter?.Dispose();
            if (_font != null) Destroy(_font);
        }

        private void Update()
        {
            if (!Busy) return;

            if (_mode == RunMode.AutoAb && _abPhase == AbPhase.Gap)
            {
                _phaseElapsed += Time.unscaledDeltaTime;
                if (_phaseElapsed >= 0.25f) BeginSide(true);
                return;
            }

            bool good = _mode == RunMode.Good || (_mode == RunMode.AutoAb && _abPhase == AbPhase.Good);
            ITextbookCase slice = Current;

            long before = _meter.Read();
            _timer.Restart();
            if (good) slice.TickGood();
            else slice.TickBad();
            _timer.Stop();
            long after = _meter.Read();

            _liveFrames++;
            _phaseElapsed += Time.unscaledDeltaTime;
            if (good) _goodVisualTime += Time.unscaledDeltaTime;
            else _badVisualTime += Time.unscaledDeltaTime;

            bool hold = slice.MetricKind == TextbookMetricKind.HoldMemory;
            if (!hold && _liveFrames > WarmupFrames)
            {
                double ms = _timer.Elapsed.TotalMilliseconds;
                long alloc = _meter.Available ? Math.Max(0, after - before) : -1;
                _liveStats.Add(ms);
                PushWave(ms, alloc);
                if (alloc >= 0)
                {
                    _liveAllocSum += alloc;
                    _liveAllocSamples++;
                }
            }

            if (_mode != RunMode.AutoAb) return;

            float limit = hold ? HoldSeconds : AbSeconds;
            if (_phaseElapsed < limit) return;

            CaptureSide(good);
            slice.Cleanup();
            _prepared = false;

            if (!good)
            {
                _abPhase = AbPhase.Gap;
                _phaseElapsed = 0f;
                return;
            }

            _abPhase = AbPhase.Done;
            _mode = RunMode.Idle;
        }

        private void OnGUI()
        {
            if (_title == null) CreateStyles();

            float top = _hud != null && _hud.Visible ? 122f : 12f;
            float leftWidth = 228f;
            float margin = 12f;
            Rect left = new Rect(margin, top, leftWidth, Screen.height - top - margin);
            Rect main = new Rect(left.xMax + 10f, top, Screen.width - left.xMax - 10f - margin, Screen.height - top - margin);

            Fill(left, Panel);
            Fill(main, Panel);
            DrawCaseList(left);
            DrawMain(main);
        }

        private void DrawCaseList(Rect area)
        {
            GUILayout.BeginArea(Inset(area, 10f));
            GUILayout.Label(TopicTitle, _title);
            GUILayout.Label("选择一个切片", _muted);
            GUILayout.Space(8f);

            bool previous = GUI.enabled;
            GUI.enabled = previous && !Busy;
            for (int i = 0; i < _cases.Length; i++)
            {
                bool on = i == _selected;
                Color old = GUI.backgroundColor;
                if (on) GUI.backgroundColor = Blue;
                if (GUILayout.Button((i + 1).ToString() + "  " + _cases[i].Title, _button, GUILayout.MinHeight(32f)))
                    SelectCase(i);
                GUI.backgroundColor = old;
            }
            GUI.enabled = previous;
            GUILayout.EndArea();
        }

        private void DrawMain(Rect area)
        {
            ITextbookCase slice = Current;
            GUILayout.BeginArea(Inset(area, 14f));
            GUILayout.Label(slice.Title, _heading);
            GUILayout.Label(slice.ProblemSummary, _body);
            GUILayout.Space(4f);
            GUILayout.Label("教科书写法好在哪里", _muted);
            GUILayout.Label(slice.GoodBenefit, _body);
            if (!string.IsNullOrEmpty(slice.GameUseCases))
            {
                GUILayout.Space(4f);
                GUILayout.Label("游戏开发常见场景与例子", _muted);
                GUILayout.Label(slice.GameUseCases, _body);
            }
            GUILayout.Space(8f);

            bool previous = GUI.enabled;
            GUI.enabled = previous && _mode != RunMode.AutoAb;
            GUILayout.BeginHorizontal();
            if (Segmented("运行 B  常见错误", _mode == RunMode.Bad)) ToggleManual(false);
            if (Segmented("运行 A  教科书", _mode == RunMode.Good)) ToggleManual(true);
            GUI.enabled = previous && !Busy;
            if (Segmented("一键 AB 对比", false)) StartAutoAb();
            GUI.enabled = previous && Busy && _mode != RunMode.AutoAb;
            if (Segmented("停止", false)) StopAndCleanup();
            if (slice.HasVisual)
            {
                GUI.enabled = previous;
                if (Segmented(_showVisual ? "隐藏图解" : "显示图解", _showVisual))
                    _showVisual = !_showVisual;
            }
            GUI.enabled = previous;
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label(StatusText(), _muted);
            if (!_meter.Available)
                GUILayout.Label("分配计数器不可用。卡片上的分配会显示「不可用」，仍可比较耗时。", _small);

            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            DrawCard("B  " + slice.BadCaption, _badScore, BadTint, false);
            GUILayout.Space(10f);
            DrawCard("A  " + slice.GoodCaption, _goodScore, Teal, true);
            GUILayout.EndHorizontal();

            if (slice.HasVisual && _showVisual)
            {
                GUILayout.Space(10f);
                GUILayout.Label("原理可视化解析（与 B / A 运行同步播放，不影响上方采样数据）", _muted);
                Rect visualRect = GUILayoutUtility.GetRect(0f, 168f, GUILayout.ExpandWidth(true));
                Fill(visualRect, Track);
                bool inGap = _mode == RunMode.AutoAb && _abPhase == AbPhase.Gap;
                var ctx = new TextbookVisualContext
                {
                    BadTime = _badVisualTime,
                    GoodTime = _goodVisualTime,
                    BadRunning = Busy && !_runningGood && !inGap,
                    GoodRunning = Busy && _runningGood && !inGap,
                };
                slice.DrawVisual(Inset(visualRect, 8f), ctx);
            }
            GUILayout.EndArea();
        }

        private void DrawCard(string title, SideScore frozen, Color accent, bool good)
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            GUILayout.Label(title, _heading);

            bool live = Busy && _runningGood == good && !(_mode == RunMode.AutoAb && _abPhase == AbPhase.Gap);
            ITextbookCase slice = Current;
            bool hold = slice.MetricKind == TextbookMetricKind.HoldMemory;

            if (live && !hold)
            {
                long alloc = _liveAllocSamples > 0 ? _liveAllocSum / _liveAllocSamples : -1;
                GUILayout.Label("每帧分配  " + FormatAlloc(alloc), _body);
                GUILayout.Label("中位耗时  " + _liveStats.Median.ToString("F3") + " ms", _body);
                GUILayout.Label("本轮 GC  " + (GC.CollectionCount(0) - _gcAtStart) + " 次", _muted);
                DrawWave(_liveMs, _waveFilled, _waveCursor, accent);
                DrawWaveAlloc(_liveAlloc, _waveFilled, _waveCursor, accent);
            }
            else if (live && hold)
            {
                MemReading now = MemProbe.Capture();
                GUILayout.Label("Total 增量  " + MemProbe.Signed(now.Total - _totalAtStart), _body);
                GUILayout.Label("托管堆增量  " + MemProbe.Signed(now.Managed - _memAtStart), _muted);
                string extra = slice.ExtraReadout(good);
                if (extra.Length > 0) GUILayout.Label(extra, _muted);
            }
            else if (frozen.Has)
            {
                if (hold)
                {
                    GUILayout.Label("Total 增量  " + MemProbe.Signed(frozen.TotalDelta), _body);
                    GUILayout.Label("托管堆增量  " + MemProbe.Signed(frozen.MemoryDelta), _muted);
                }
                else
                {
                    GUILayout.Label("每帧分配  " + FormatAlloc(frozen.AllocPerFrame), _body);
                    GUILayout.Label("中位耗时  " + frozen.MedianMs.ToString("F3") + " ms", _body);
                    GUILayout.Label("本轮 GC  " + frozen.Collections + " 次", _muted);
                    DrawWave(frozen.MsWave, frozen.WaveCount, frozen.WaveCursor, accent);
                    DrawWaveAlloc(frozen.AllocWave, frozen.WaveCount, frozen.WaveCursor, accent);
                }
                if (frozen.Extra.Length > 0) GUILayout.Label(frozen.Extra, _muted);
            }
            else
            {
                GUILayout.Label("尚未运行", _muted);
            }

            GUILayout.EndVertical();
        }

        private string StatusText()
        {
            if (_mode == RunMode.Idle && _abPhase == AbPhase.Done)
                return "AB 对比完成。左右卡片保留刚才的成绩，可换切片或再跑一次。";
            if (_mode == RunMode.Idle) return "先读上面的说明，再运行 B 或 A。同一时刻只跑一侧。";
            if (_mode == RunMode.Bad) return "正在运行 B（常见错误）。再点一次「运行 B」或「停止」结束。";
            if (_mode == RunMode.Good) return "正在运行 A（教科书）。再点一次「运行 A」或「停止」结束。";
            if (_abPhase == AbPhase.Gap) return "B 已结束，正在清场，随后运行 A。";
            if (_abPhase == AbPhase.Good) return "AB 对比：正在运行 A。";
            return "AB 对比：正在运行 B。";
        }

        private void SelectCase(int index)
        {
            if (Busy || index == _selected) return;
            StopAndCleanup();
            _selected = index;
            _badScore.Has = false;
            _goodScore.Has = false;
            _abPhase = AbPhase.None;
            _showVisual = false;
            _badVisualTime = 0f;
            _goodVisualTime = 0f;
        }

        private void ToggleManual(bool good)
        {
            if (_mode == RunMode.AutoAb) return;
            if ((_mode == RunMode.Bad && !good) || (_mode == RunMode.Good && good))
            {
                StopAndCleanup();
                return;
            }

            StopAndCleanup();
            _badScore.Has = good ? _badScore.Has : false;
            _goodScore.Has = good ? false : _goodScore.Has;
            BeginSide(good);
            _mode = good ? RunMode.Good : RunMode.Bad;
        }

        private void StartAutoAb()
        {
            if (Busy) return;
            StopAndCleanup();
            _badScore.Has = false;
            _goodScore.Has = false;
            _badVisualTime = 0f;
            _goodVisualTime = 0f;
            _mode = RunMode.AutoAb;
            BeginSide(false);
        }

        private void BeginSide(bool good)
        {
            Current.Prepare();
            _prepared = true;
            _runningGood = good;
            _phaseElapsed = 0f;
            _liveFrames = 0;
            _gcAtStart = GC.CollectionCount(0);
            MemReading start = MemProbe.Capture();
            _memAtStart = start.Managed;
            _totalAtStart = start.Total;
            _liveStats.Reset();
            _liveAllocSum = 0;
            _liveAllocSamples = 0;
            _waveCursor = 0;
            _waveFilled = 0;
            if (good) _goodVisualTime = 0f;
            else _badVisualTime = 0f;
            if (_mode == RunMode.AutoAb) _abPhase = good ? AbPhase.Good : AbPhase.Bad;
        }

        private void CaptureSide(bool good)
        {
            SideScore score = good ? _goodScore : _badScore;
            ITextbookCase slice = Current;
            score.Has = true;
            score.Collections = GC.CollectionCount(0) - _gcAtStart;
            score.Extra = slice.ExtraReadout(good) ?? string.Empty;
            score.MedianMs = _liveStats.Median;
            score.AllocPerFrame = _liveAllocSamples > 0 ? _liveAllocSum / _liveAllocSamples : -1;
            MemReading now = MemProbe.Capture();
            score.MemoryDelta = now.Managed - _memAtStart;
            score.TotalDelta = now.Total - _totalAtStart;
            score.WaveCount = _waveFilled;
            score.WaveCursor = _waveCursor;
            Array.Copy(_liveMs, score.MsWave, WaveFrames);
            Array.Copy(_liveAlloc, score.AllocWave, WaveFrames);
        }

        private void StopAndCleanup()
        {
            if (_mode == RunMode.Bad || _mode == RunMode.Good)
                CaptureSide(_mode == RunMode.Good);

            if (_prepared)
            {
                Current.Cleanup();
                _prepared = false;
            }

            _mode = RunMode.Idle;
            if (_abPhase != AbPhase.Done) _abPhase = AbPhase.None;
            _phaseElapsed = 0f;
        }

        private void PushWave(double ms, long alloc)
        {
            _liveMs[_waveCursor] = (float)ms;
            _liveAlloc[_waveCursor] = alloc < 0 ? 0 : alloc;
            _waveCursor = (_waveCursor + 1) % WaveFrames;
            if (_waveFilled < WaveFrames) _waveFilled++;
        }

        private void DrawWave(float[] values, int filled, int cursor, Color color)
        {
            GUILayout.Label("耗时波形", _muted);
            DrawBars(values, null, filled, cursor, color);
        }

        private void DrawWaveAlloc(long[] values, int filled, int cursor, Color color)
        {
            GUILayout.Label("分配波形", _muted);
            DrawBars(null, values, filled, cursor, color);
        }

        private void DrawBars(float[] ms, long[] alloc, int filled, int cursor, Color color)
        {
            Rect rect = GUILayoutUtility.GetRect(0f, 36f, GUILayout.ExpandWidth(true));
            Fill(rect, Track);
            if (filled <= 0 || Event.current.type != EventType.Repaint) return;

            float max = 0.0001f;
            for (int i = 0; i < filled; i++)
            {
                int index = filled < WaveFrames ? i : (cursor + i) % WaveFrames;
                float v = ms != null ? ms[index] : alloc[index];
                if (v > max) max = v;
            }

            float bar = rect.width / WaveFrames;
            Color previous = GUI.color;
            GUI.color = color;
            for (int i = 0; i < filled; i++)
            {
                int index = filled < WaveFrames ? i : (cursor + i) % WaveFrames;
                float v = ms != null ? ms[index] : alloc[index];
                float h = rect.height * Mathf.Clamp01(v / max);
                GUI.DrawTexture(new Rect(rect.x + i * bar, rect.yMax - h, Mathf.Max(1f, bar - 1f), h), Texture2D.whiteTexture);
            }
            GUI.color = previous;
        }

        private bool Segmented(string text, bool selected)
        {
            Color before = GUI.backgroundColor;
            if (selected) GUI.backgroundColor = Blue;
            bool clicked = GUILayout.Button(text, _button, GUILayout.MinHeight(32f), GUILayout.MinWidth(120f));
            GUI.backgroundColor = before;
            return clicked;
        }

        private static Rect Inset(Rect rect, float pad)
        {
            return new Rect(rect.x + pad, rect.y + pad, rect.width - pad * 2f, rect.height - pad * 2f);
        }

        private static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static string FormatAlloc(long bytes)
        {
            return bytes < 0 ? "不可用" : MemProbe.Human(bytes) + "/帧";
        }

        private void CreateStyles()
        {
            _font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 15);
            _title = LabelStyle(20, Text, FontStyle.Bold);
            _heading = LabelStyle(18, Text, FontStyle.Bold);
            _body = LabelStyle(15, Text, FontStyle.Normal);
            _muted = LabelStyle(14, Muted, FontStyle.Normal);
            _small = LabelStyle(13, Amber, FontStyle.Normal);
            _button = new GUIStyle(GUI.skin.button) { font = _font, fontSize = 14, wordWrap = true };
            _button.normal.textColor = Text;
        }

        private GUIStyle LabelStyle(int size, Color color, FontStyle fontStyle)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                font = _font,
                fontSize = size,
                fontStyle = fontStyle,
                wordWrap = true
            };
            style.normal.textColor = color;
            return style;
        }
    }
}
