using System;
using System.Globalization;
using UnityEngine.Profiling;

namespace TechLab.Common
{
    /// <summary>
    /// 四读数快照（§1.2）：Total / Managed / Mono-Used / Native。
    ///
    /// Native 是推算值：Unity 的 Total 里已经含托管堆保留区，所以
    ///   Native ≈ Total − MonoHeap
    /// 只能当作「量级参考」，要精确值必须用 Memory Profiler 快照（B 档）。
    /// </summary>
    public readonly struct MemReading
    {
        public readonly long Total;
        public readonly long Managed;
        public readonly long MonoUsed;
        public readonly long MonoHeap;

        public MemReading(long total, long managed, long monoUsed, long monoHeap)
        {
            Total = total;
            Managed = managed;
            MonoUsed = monoUsed;
            MonoHeap = monoHeap;
        }

        public long Native
        {
            get
            {
                long n = Total - MonoHeap;
                return n < 0 ? 0 : n;
            }
        }

        public override string ToString()
        {
            return "Total " + MemProbe.Human(Total)
                 + " | Managed " + MemProbe.Human(Managed)
                 + " | MonoUsed " + MemProbe.Human(MonoUsed)
                 + " | Native~ " + MemProbe.Human(Native);
        }
    }

    public static class MemProbe
    {
        public static MemReading Capture()
        {
            return new MemReading(
                Profiler.GetTotalAllocatedMemoryLong(),
                GC.GetTotalMemory(false),
                Profiler.GetMonoUsedSizeLong(),
                Profiler.GetMonoHeapSizeLong());
        }

        /// <summary>两次快照的差值，正数表示增长。</summary>
        public static string Diff(MemReading before, MemReading after)
        {
            return "dTotal " + Signed(after.Total - before.Total)
                 + " | dManaged " + Signed(after.Managed - before.Managed)
                 + " | dMonoUsed " + Signed(after.MonoUsed - before.MonoUsed)
                 + " | dNative " + Signed(after.Native - before.Native);
        }

        public static string Signed(long bytes)
        {
            return (bytes >= 0 ? "+" : "-") + Human(bytes >= 0 ? bytes : -bytes);
        }

        public static string Human(long bytes)
        {
            double a = bytes;
            if (a < 0) a = -a;

            if (a < 1024.0) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            if (a < 1024.0 * 1024.0) return (bytes / 1024.0).ToString("F1", CultureInfo.InvariantCulture) + " KB";
            if (a < 1024.0 * 1024.0 * 1024.0) return (bytes / (1024.0 * 1024.0)).ToString("F1", CultureInfo.InvariantCulture) + " MB";
            return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("F2", CultureInfo.InvariantCulture) + " GB";
        }
    }
}
