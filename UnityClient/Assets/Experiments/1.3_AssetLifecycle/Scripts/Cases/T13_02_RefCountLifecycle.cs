using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E13
{
    /// <summary>
    /// 切片：用引用计数管理多处共享的原生资源。
    ///
    /// 痛点：多个系统/UI 面板同时使用同一批共享纹理时，如果没有引用计数，
    /// 要么各自独立创建一份造成原生内存成倍浪费，要么一方提前 Destroy 把另一方弄成 Missing。
    ///
    /// 推荐写法：通过引用计数表统一 Acquire / Release。
    /// 首个请求者创建资源并置 RefCount = 1；后续请求者复用同一份并 RefCount++；
    /// 归还时 RefCount--，仅在归零时真正 Destroy 释放原生内存。
    /// 游戏场景与例子：多个怪物共用同一套材质/贴图、背包与商店同时显示同一道具图标、
    /// 多界面共用头像/立绘、AssetBundle 依赖包引用管理。
    /// 边界：引用计数必须严格成对 Acquire/Release，一旦漏掉一次 Release 就会永久常驻（计数永不归零）；
    /// 建议用封装句柄（Handle）或集中管理器约束，而不是散落手写加减。
    /// </summary>
    public sealed class T13_02_RefCountLifecycle : TextbookCaseBase
    {
        private struct SharedEntry
        {
            public Texture2D Texture;
            public int RefCount;
        }

        private const int UniqueAssets = 4;
        private const int UsersPerAsset = 6;
        private const int TexSize = 64;

        private readonly List<Texture2D> _badBatch = new List<Texture2D>(UniqueAssets * UsersPerAsset);
        private readonly Dictionary<int, SharedEntry> _refTable = new Dictionary<int, SharedEntry>(UniqueAssets);
        private readonly int[] _acquiredIds = new int[UniqueAssets * UsersPerAsset];

        private int _totalCreated;
        private int _peakTextures;
        private int _checksum;

        public override string Title { get { return "引用计数管理共享资源"; } }
        public override string ProblemSummary
        {
            get { return "4 种共享纹理同时被 6 个调用方（共 24 次请求）借用并归还。B 各自独立创建并销毁，A 通过引用计数共享并在归零时释放。"; }
        }
        public override string GoodBenefit
        {
            get { return "同一种纹理在内存中只保留 1 份，原生纹理峰值从 24 降到 4，创建/销毁开销大幅下降。"; }
        }
        public override string BadCaption { get { return "各自独立创建/销毁（24 份）"; } }
        public override string GoodCaption { get { return "引用计数共享，归零释放（4 份）"; } }
        public override string GameUseCases
        {
            get { return "多怪物共享贴图/材质、背包与商店共用道具图标、AssetBundle 公共依赖包引用计数。"; }
        }

        public override void Prepare()
        {
            Cleanup();
            int k = 0;
            for (int u = 0; u < UsersPerAsset; u++)
            {
                for (int id = 0; id < UniqueAssets; id++)
                    _acquiredIds[k++] = id;
            }
        }

        public override void Cleanup()
        {
            for (int i = 0; i < _badBatch.Count; i++)
            {
                if (_badBatch[i] != null) Object.Destroy(_badBatch[i]);
            }
            _badBatch.Clear();

            foreach (KeyValuePair<int, SharedEntry> kv in _refTable)
            {
                if (kv.Value.Texture != null) Object.Destroy(kv.Value.Texture);
            }
            _refTable.Clear();

            _totalCreated = 0;
            _peakTextures = 0;
            _checksum = 0;
        }

        public override string ExtraReadout(bool good)
        {
            return "峰值纹理数：" + _peakTextures + "  累计创建：" + _totalCreated + "  校验和：" + _checksum;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badCount = ctx.BadTime > 0f ? ((int)(ctx.BadTime * 6f) % 8) + 1 : 0;
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 无引用计数：每个调用方独立创建一份纹理（重复占用原生内存）", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < 8; i++)
            {
                bool on = i < badCount;
                Color bg = on ? TextbookVisualGui.Bad : TextbookVisualGui.BgSlot;
                string txt = on ? ("副本#" + (i + 1)) : "";
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, 8, 4f), bg, txt, !on);
            }

            int phase = ctx.GoodTime > 0f ? ((int)(ctx.GoodTime * 3f) % 6) : 0;
            int refCount = phase <= 3 ? (phase + 1) : (6 - phase);
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 引用计数：4 份共享纹理被复用（RefCount 增减，归零才 Destroy）", ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < UniqueAssets; i++)
            {
                bool alive = ctx.GoodTime > 0f && refCount > 0;
                Color bg = alive ? TextbookVisualGui.Good : TextbookVisualGui.BgSlot;
                string txt = alive ? ("Tex#" + (i + 1) + "  Ref=" + refCount) : ("Tex#" + (i + 1) + "  已释放");
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, UniqueAssets, 8f), bg, txt, !alive);
            }
        }

        #region Bad (基线写法)

        // 思路：没有引用计数表，24 次请求各自创建 1 张独立 Texture2D，用完再逐个 Destroy。
        // 同一份资源在内存中同时存在 6 份拷贝，原生内存峰值与创建耗时都成倍放大。
        public override void TickBad()
        {
            int sum = 0;
            for (int i = 0; i < _acquiredIds.Length; i++)
            {
                int id = _acquiredIds[i];
                Texture2D tex = CreateSimulatedTexture(id);
                _badBatch.Add(tex);
                _totalCreated++;
                sum += tex.width + id;
            }

            if (_badBatch.Count > _peakTextures)
                _peakTextures = _badBatch.Count;

            for (int i = 0; i < _badBatch.Count; i++)
                Object.Destroy(_badBatch[i]);
            _badBatch.Clear();

            _checksum = sum;
        }

        #endregion

        #region Good (推荐写法)

        // 思路：Acquire 时查字典，已有则 RefCount++ 直接复用，没有才创建；
        // Release 时 RefCount--，仅在归零时真正 Destroy。
        // 24 次借用期间内存里始终只有 4 张纹理，且单帧只需创建/销毁 4 次。
        public override void TickGood()
        {
            int sum = 0;
            for (int i = 0; i < _acquiredIds.Length; i++)
            {
                int id = _acquiredIds[i];
                Texture2D tex = Acquire(id);
                sum += tex.width + id;
            }

            if (_refTable.Count > _peakTextures)
                _peakTextures = _refTable.Count;

            for (int i = 0; i < _acquiredIds.Length; i++)
                Release(_acquiredIds[i]);

            _checksum = sum;
        }

        private Texture2D Acquire(int id)
        {
            if (_refTable.TryGetValue(id, out SharedEntry entry))
            {
                entry.RefCount++;
                _refTable[id] = entry;
                return entry.Texture;
            }

            Texture2D tex = CreateSimulatedTexture(id);
            _totalCreated++;
            _refTable[id] = new SharedEntry { Texture = tex, RefCount = 1 };
            return tex;
        }

        private void Release(int id)
        {
            if (!_refTable.TryGetValue(id, out SharedEntry entry)) return;

            entry.RefCount--;
            if (entry.RefCount > 0)
            {
                _refTable[id] = entry;
                return;
            }

            if (entry.Texture != null) Object.Destroy(entry.Texture);
            _refTable.Remove(id);
        }

        #endregion

        private static Texture2D CreateSimulatedTexture(int id)
        {
            Texture2D tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
            tex.name = "T13_Shared_" + id;
            return tex;
        }
    }
}
