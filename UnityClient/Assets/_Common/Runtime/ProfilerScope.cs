using System;
using System.Collections.Generic;
using Unity.Profiling;

namespace TechLab.Common
{
    /// <summary>
    /// <see cref="ProfilerMarker"/> 的 using 包装（§1.2）。
    /// marker 按名字缓存，避免每帧构造字符串与句柄。
    ///
    /// 用法：
    ///   using (ProfilerScope.Begin("T11.LiveFrame")) { ... }
    ///
    /// 开了这个 scope 之后，Profiler 里的 GC.Alloc 会挂在同名 marker 下 —— 这就是
    /// 「Profiler 的 GC Alloc 列」和「自己用 GC.GetAllocatedBytesForCurrentThread 量的数」
    /// 能对上账的原因。
    /// </summary>
    public readonly struct ProfilerScope : IDisposable
    {
        private static readonly Dictionary<string, ProfilerMarker> Cache =
            new Dictionary<string, ProfilerMarker>(64, StringComparer.Ordinal);

        private readonly ProfilerMarker _marker;

        private ProfilerScope(ProfilerMarker marker)
        {
            _marker = marker;
            _marker.Begin();
        }

        public static ProfilerScope Begin(string name)
        {
            return new ProfilerScope(Get(name));
        }

        private static ProfilerMarker Get(string name)
        {
            ProfilerMarker marker;
            if (!Cache.TryGetValue(name, out marker))
            {
                marker = new ProfilerMarker(name);
                Cache[name] = marker;
            }
            return marker;
        }

        public void Dispose()
        {
            _marker.End();
        }
    }
}
