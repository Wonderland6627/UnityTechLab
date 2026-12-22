using System;
using System.Collections.Generic;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;

namespace TechLab.Common
{
    /// <summary>
    /// 当前线程的托管分配读数。优先用 Profiler 的「GC Allocated In Frame」，
    /// 校验失败再退到 <see cref="GC.GetAllocatedBytesForCurrentThread"/>。
    /// 两者都不可用时 <see cref="Available"/> 为 false，调用方应显示「不可用」。
    /// </summary>
    public sealed class AllocMeter : IDisposable
    {
        private ProfilerRecorder _recorder;
        private readonly bool _useManagedCounter;
        private static object _probeSink;

        public bool Available
        {
            get { return _recorder.Valid || _useManagedCounter; }
        }

        public string Source
        {
            get { return _recorder.Valid ? "Unity Profiler" : "托管线程计数器"; }
        }

        public AllocMeter()
        {
            const int probeCount = 64;
            const int minimumBytes = probeCount * 128;

            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            for (int i = 0; i < handles.Count; i++)
            {
                ProfilerRecorderDescription description = ProfilerRecorderHandle.GetDescription(handles[i]);
                if (description.Name != "GC Allocated In Frame") continue;
                if (description.UnitType != ProfilerMarkerDataUnit.Bytes) continue;

                _recorder = new ProfilerRecorder(handles[i], 1,
                    ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.CollectOnlyOnCurrentThread |
                    ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
                if (!_recorder.Valid) break;

                long before = _recorder.CurrentValue;
                ProbeAllocate(probeCount);
                long after = _recorder.CurrentValue;
                if (after - before >= minimumBytes && _recorder.CurrentValue == after) return;

                _recorder.Dispose();
                _recorder = default;
                break;
            }

            try
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                ProbeAllocate(probeCount);
                long after = GC.GetAllocatedBytesForCurrentThread();
                _useManagedCounter = after - before >= minimumBytes && GC.GetAllocatedBytesForCurrentThread() == after;
            }
            catch (NotSupportedException) { }
            catch (NotImplementedException) { }
        }

        public long Read()
        {
            if (_recorder.Valid) return _recorder.CurrentValue;
            return _useManagedCounter ? GC.GetAllocatedBytesForCurrentThread() : 0;
        }

        public void Dispose()
        {
            if (_recorder.Valid) _recorder.Dispose();
        }

        private static void ProbeAllocate(int count)
        {
            for (int i = 0; i < count; i++) _probeSink = new byte[128];
        }
    }
}
