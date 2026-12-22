using System;
using System.Collections.Generic;
using System.Globalization;

namespace TechLab.Common
{
    /// <summary>
    /// 一串 ms 采样 → min / median / p95 / max / mean / sd（§0.3 固定口径）。
    ///
    /// 注意：样本数 < 20 时 p95 几乎等于 max。汇报时必须同时写样本数，
    /// 否则「p95」会被当成有统计意义的尾巴。
    /// </summary>
    public sealed class BenchStats
    {
        private readonly List<double> _samples = new List<double>(32);

        public int Count { get { return _samples.Count; } }
        public IReadOnlyList<double> Samples { get { return _samples; } }

        public void Reset() { _samples.Clear(); }

        public void Add(double ms) { _samples.Add(ms); }

        public double Min
        {
            get
            {
                double[] a = Sorted();
                return a.Length == 0 ? 0.0 : a[0];
            }
        }

        public double Max
        {
            get
            {
                double[] a = Sorted();
                return a.Length == 0 ? 0.0 : a[a.Length - 1];
            }
        }

        public double Median { get { return Percentile(50.0); } }
        public double P95 { get { return Percentile(95.0); } }

        public double Mean
        {
            get
            {
                int n = _samples.Count;
                if (n == 0) return 0.0;
                double sum = 0.0;
                for (int i = 0; i < n; i++) sum += _samples[i];
                return sum / n;
            }
        }

        public double StdDev
        {
            get
            {
                int n = _samples.Count;
                if (n < 2) return 0.0;
                double mean = Mean;
                double acc = 0.0;
                for (int i = 0; i < n; i++)
                {
                    double d = _samples[i] - mean;
                    acc += d * d;
                }
                return Math.Sqrt(acc / (n - 1));
            }
        }

        /// <summary>nearest-rank 百分位：名次 = ceil(p/100 · n)，1 起。</summary>
        public double Percentile(double p)
        {
            double[] a = Sorted();
            if (a.Length == 0) return 0.0;
            if (p <= 0.0) return a[0];
            if (p >= 100.0) return a[a.Length - 1];

            int rank = (int)Math.Ceiling(p / 100.0 * a.Length);
            if (rank < 1) rank = 1;
            if (rank > a.Length) rank = a.Length;
            return a[rank - 1];
        }

        private double[] Sorted()
        {
            double[] a = _samples.ToArray();
            Array.Sort(a);
            return a;
        }

        public string Format()
        {
            return "n=" + Count.ToString(CultureInfo.InvariantCulture)
                 + " min=" + Min.ToString("F3", CultureInfo.InvariantCulture)
                 + " med=" + Median.ToString("F3", CultureInfo.InvariantCulture)
                 + " p95=" + P95.ToString("F3", CultureInfo.InvariantCulture)
                 + " max=" + Max.ToString("F3", CultureInfo.InvariantCulture)
                 + " sd=" + StdDev.ToString("F3", CultureInfo.InvariantCulture);
        }
    }
}
