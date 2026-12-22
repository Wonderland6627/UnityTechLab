using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace TechLab.Common
{
    /// <summary>
    /// 所有专题的根组件（SYLLABUS §1.2 / §8）。
    /// 场景里固定叫 ExperimentRoot 的物体挂「一个 ExperimentBase 子类 + PerformanceHud」。
    ///
    /// 职责四件事，多一件都不要加：
    /// 1) 固定测量环境（§0.5）；2) 模式切换；3) 帧驱动跑分；4) CSV 落盘。
    /// </summary>
    public abstract class ExperimentBase : MonoBehaviour
    {
        public enum ExperimentMode
        {
            Baseline = 0,
            Variant = 1,
        }

        /// <summary>§1.4 固定表头，同一专题的所有 step 必须逐列一致。</summary>
        public const string CsvHeader = "case,count,min_ms,median_ms,p95_ms,max_ms,gc_alloc_b,extra";

        [Header("实验环境（§0.5 固定环境）")]
        [SerializeField] protected ExperimentMode mode = ExperimentMode.Baseline;
        [SerializeField] protected int targetFrameRate = 120;

        public ExperimentMode Mode { get { return mode; } }
        public bool BenchRunning { get; private set; }
        public string BenchStatus { get; private set; }
        public int TickCount { get; private set; }

        protected virtual void Awake()
        {
            BenchStatus = "idle";
            ApplyFixedEnvironment();
            ResetExperiment();
        }

        protected virtual void Update()
        {
            TickCount++;
            Tick();
        }

        /// <summary>
        /// §0.5：vSync 关、目标帧率固定。Console 刷新与 Profiler Record 需要人手动关，代码管不了。
        /// </summary>
        public void ApplyFixedEnvironment()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFrameRate;
            Time.fixedDeltaTime = 0.02f;
            Debug.Log("[Env] vSync=0 targetFrameRate=" + targetFrameRate
                      + " colorSpace=" + QualitySettings.activeColorSpace
                      + "  (跑分期间请关闭 Console 刷新与 Profiler Record)");
        }

        public abstract void ResetExperiment();
        public abstract void Tick();

        /// <summary>子类要释放 ProfilerRecorder / Texture 时重写这个，别各自声明 private OnDestroy。</summary>
        protected virtual void OnDestroy() { }

        // ---- 帧驱动跑分 ----------------------------------------------------

        /// <summary>推进一帧；返回 true 表示整个跑分已结束。</summary>
        protected virtual bool StepBenchFrame() { return true; }

        /// <summary>跑分结束回调（写 CSV 就放这里）。</summary>
        protected virtual void OnBenchFinished() { }

        protected virtual int DefaultFrameBudget { get { return 100000; } }

        public void StartBench()
        {
            if (!BenchRunning) StartCoroutine(RunBench(DefaultFrameBudget));
        }

        /// <summary>
        /// 每帧只推进一格，绝不一口气跑完 —— 否则所有分配挤在同一帧，
        /// Profiler 里的 GC Alloc 与耗时都不可读（§0.1 交叉验证的前提）。
        /// </summary>
        public IEnumerator RunBench(int frames)
        {
            if (BenchRunning) yield break;
            BenchRunning = true;
            BenchStatus = "starting";

            yield return null;

            int budget = frames > 0 ? frames : DefaultFrameBudget;
            int i = 0;
            for (; i < budget; i++)
            {
                if (StepBenchFrame()) break;
                BenchStatus = "running " + (i + 1);
                yield return null;
            }

            if (i >= budget)
            {
                BenchStatus = "aborted: frame budget";
            }
            else
            {
                OnBenchFinished();
                BenchStatus = "done";
            }

            BenchRunning = false;
        }

        // ---- CSV -----------------------------------------------------------

        public static string ResultsFolder(string topicFolder)
        {
            string dir = Path.Combine(Application.dataPath, "Experiments", topicFolder, "Results");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        public static string WriteCsv(string folder, string fileName, IReadOnlyList<string> rows)
        {
            string path = Path.Combine(folder, fileName);
            StringBuilder sb = new StringBuilder(rows.Count * 96);
            for (int i = 0; i < rows.Count; i++) sb.Append(rows[i]).Append('\n');
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Debug.Log("[CSV] " + rows.Count + " rows -> " + path);
            return path;
        }

        public static string Num(double v)
        {
            return v.ToString("F4", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// §1.4 固定列序。语义（1.1 起全专题沿用）：
        /// count = 一次采样内的操作次数；*_ms = 跑完 count 次操作的耗时；
        /// gc_alloc_b = 每次操作的托管分配字节数（bytes/op）。
        /// </summary>
        public static string CsvRow(string caseName, int count, BenchStats stats, long bytesPerOp, string extra)
        {
            return caseName
                 + "," + count.ToString(CultureInfo.InvariantCulture)
                 + "," + Num(stats.Min)
                 + "," + Num(stats.Median)
                 + "," + Num(stats.P95)
                 + "," + Num(stats.Max)
                 + "," + bytesPerOp.ToString(CultureInfo.InvariantCulture)
                 + "," + (extra ?? string.Empty);
        }
    }
}
