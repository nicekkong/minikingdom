#if MK_STRESS || UNITY_EDITOR // 부하 버전과 편집기 테스트에서만 쓴다
using System;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>한 설정으로 잰 프레임 시간. 재는 동안 메모리를 새로 잡지 않는다.</summary>
    public class FpsMeter
    {
        readonly float[] _frames = new float[8192];
        readonly FrameTiming[] _timing = new FrameTiming[1];
        float _total;
        double _main, _render, _gpu;
        int _cpuCount, _gpuCount;

        public int Count { get; private set; }
        /// <summary>잰 시간(초).</summary>
        public float Seconds => _total;

        public void Clear()
        {
            Count = _cpuCount = _gpuCount = 0;
            _total = 0f;
            _main = _render = _gpu = 0.0;
        }

        /// <summary>한 프레임이 걸린 실제 시간(초)을 더한다.</summary>
        public void Add(float seconds)
        {
            if (seconds <= 0f || Count == _frames.Length) return;
            _frames[Count++] = seconds;
            _total += seconds;
        }

        /// <summary>CPU와 GPU가 실제로 일한 시간을 더한다. 기기가 알려 주지 않으면 빈 값으로 남는다. 매 프레임 부른다.</summary>
        public void AddTimings()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timing) == 0) return;
            Add(_timing[0]);
        }

        internal void Add(FrameTiming t)
        {
            if (t.cpuMainThreadFrameTime > 0.0)
            {
                _main += t.cpuMainThreadFrameTime; // Unity가 화면과 60fps 제한을 기다린 시간을 이미 뺀 값이다
                _render += t.cpuRenderThreadFrameTime;
                _cpuCount++;
            }
            if (t.gpuFrameTime <= 0.0) return;
            _gpu += t.gpuFrameTime;
            _gpuCount++;
        }

        public float AverageFps => Count == 0 ? 0f : Count / _total;

        /// <summary>가장 느린 1% 프레임들의 평균 시간을 fps로 바꾼 값.</summary>
        public float LowFps
        {
            get
            {
                if (Count == 0) return 0f;
                var sorted = new float[Count];
                Array.Copy(_frames, sorted, Count);
                Array.Sort(sorted);
                int worst = Mathf.Max(1, Mathf.CeilToInt(Count * 0.01f));
                float sum = 0f;
                for (int i = Count - worst; i < Count; i++) sum += sorted[i];
                return worst / sum;
            }
        }

        public float WorstMilliseconds
        {
            get
            {
                float worst = 0f;
                for (int i = 0; i < Count; i++) worst = Mathf.Max(worst, _frames[i]);
                return worst * 1000f;
            }
        }

        // 잰 적이 없으면 null
        public float? MainMilliseconds => Mean(_main, _cpuCount);
        public float? RenderMilliseconds => Mean(_render, _cpuCount);
        public float? GpuMilliseconds => Mean(_gpu, _gpuCount);

        static float? Mean(double sum, int count) => count == 0 ? (float?)null : (float)(sum / count);
    }
}
#endif
