using System.Collections.Generic;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 法线编辑的纯运算：只读写传入的数组，不碰网格、界面与撤销。
    ///
    /// 数组都以【点】为下标。<c>weights</c> 是每个点受影响的程度：选中的点为 1，衰减范围内在
    /// 0–1 之间，0 不受影响。<c>from</c> 是操作前的方向，与 <c>directions</c> 分开，分两批处理
    /// 左右两侧时结果才与先后顺序无关。
    /// </summary>
    public static class OutlineNormalOps
    {
        private static void Toward(Vector3[] directions, Vector3[] from, float[] weights, System.Func<int, Vector3> target)
        {
            for (int i = 0; i < directions.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                var to = target(i);
                if (to.sqrMagnitude < 1e-12f) continue;   // 零向量不是方向
                to.Normalize();
                directions[i] = weights[i] >= 1f ? to : Vector3.Slerp(from[i], to, weights[i]).normalized;
            }
        }

        public static void Rotate(Vector3[] directions, Vector3[] from, float[] weights, Quaternion rotation)
        {
            for (int i = 0; i < directions.Length; i++)
                if (weights[i] > 0f)
                    directions[i] = (Quaternion.Slerp(Quaternion.identity, rotation, weights[i]) * from[i]).normalized;
        }

        public static void Set(Vector3[] directions, Vector3[] from, float[] weights, Vector3 direction)
            => Toward(directions, from, weights, _ => direction);

        /// <summary>完全选中的点的平均方向；互相抵消时返回零向量。</summary>
        public static Vector3 Average(Vector3[] directions, float[] weights)
        {
            var sum = Vector3.zero;
            for (int i = 0; i < directions.Length; i++)
                if (weights[i] >= 1f) sum += directions[i];
            return sum.sqrMagnitude > 1e-8f ? sum.normalized : Vector3.zero;
        }

        /// <summary>向相邻点（含未选中的）的平均方向靠拢。<paramref name="amount"/> 为 0–1。</summary>
        public static void Smooth(Vector3[] directions, Vector3[] from, float[] weights, int[][] neighbors, float amount)
        {
            for (int i = 0; i < directions.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                var sum = from[i];
                foreach (int n in neighbors[i]) sum += from[n];
                if (sum.sqrMagnitude < 1e-8f) continue;
                var mixed = Vector3.Lerp(from[i], sum.normalized, amount * weights[i]);
                if (mixed.sqrMagnitude > 1e-8f) directions[i] = mixed.normalized;
            }
        }

        /// <summary>
        /// 指向目标点，或从目标点散开。
        /// </summary>
        /// <param name="toDirectionSpace">positions / target 所在空间 → 方向所在空间的旋转。</param>
        public static void Aim(Vector3[] directions, Vector3[] from, float[] weights, Vector3[] positions, Vector3 target,
                               bool away, Quaternion toDirectionSpace)
            => Toward(directions, from, weights,
                      i => toDirectionSpace * (away ? positions[i] - target : target - positions[i]));

        /// <summary>反向。没有「翻一半」这种中间状态，只处理完全选中的点。</summary>
        public static void Flip(Vector3[] directions, Vector3[] from, float[] weights)
        {
            for (int i = 0; i < directions.Length; i++)
                if (weights[i] >= 1f) directions[i] = -from[i];
        }

        public static void Copy(Vector3[] directions, Vector3[] from, float[] weights, Vector3[] source)
            => Toward(directions, from, weights, i => source[i]);

        /// <summary>
        /// 选中的点权重为 1，周围按沿表面的距离平滑降到 0。沿网格边累加距离而不是取直线距离：
        /// 上下嘴唇、相邻手指离得很近，却不该互相影响。
        /// </summary>
        public static float[] Falloff(bool[] selected, Vector3[] positions, int[][] neighbors, float radius)
        {
            var weights  = new float[selected.Length];
            var distance = new float[selected.Length];
            var queue    = new Queue<int>();
            for (int i = 0; i < selected.Length; i++)
            {
                distance[i] = selected[i] ? 0f : float.PositiveInfinity;
                if (selected[i]) queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                int p = queue.Dequeue();
                foreach (int n in neighbors[p])
                {
                    float d = distance[p] + (positions[n] - positions[p]).magnitude;
                    if (d >= radius || d >= distance[n]) continue;
                    distance[n] = d;
                    queue.Enqueue(n);
                }
            }
            for (int i = 0; i < weights.Length; i++)
                if (distance[i] < radius || selected[i]) weights[i] = 1f - Mathf.SmoothStep(0f, 1f, distance[i] / Mathf.Max(radius, 1e-12f));
            return weights;
        }

        /// <summary>把选区扩展到与它相连的全部点。</summary>
        public static void SelectLinked(bool[] selected, int[][] neighbors)
        {
            var queue = new Queue<int>();
            for (int i = 0; i < selected.Length; i++)
                if (selected[i]) queue.Enqueue(i);
            while (queue.Count > 0)
                foreach (int n in neighbors[queue.Dequeue()])
                    if (!selected[n])
                    {
                        selected[n] = true;
                        queue.Enqueue(n);
                    }
        }

        // ── 画刷（强弱与深度偏移共用）──────────────────────────────────────────────────
        /// <summary>
        /// 笔刷对每个点的权重：<paramref name="hardness"/> 比例以内为 1，往外平滑降到边缘的 0。
        /// </summary>
        public static float[] BrushWeights(Vector3[] positions, Vector3 center, float radius, float hardness)
        {
            var weights = new float[positions.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                float t = (positions[i] - center).magnitude / radius;
                if (t < 1f) weights[i] = t <= hardness ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - hardness) / (1f - hardness));
            }
            return weights;
        }

        /// <summary>向目标值靠拢。差距小于 8-bit 一档时直接取目标值，否则永远刷不到真正的 0。</summary>
        public static void PaintValues(float[] values, float[] weights, float target, float amount)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                float v = Mathf.Lerp(values[i], target, weights[i] * amount);
                values[i] = Mathf.Abs(v - target) < 1f / 255f ? target : v;
            }
        }

        /// <summary>向相邻点的平均值靠拢。</summary>
        public static void SmoothValues(float[] values, float[] weights, int[][] neighbors, float amount)
        {
            var from = (float[])values.Clone();
            for (int i = 0; i < values.Length; i++)
            {
                if (weights[i] <= 0f || neighbors[i].Length == 0) continue;
                float sum = 0f;
                foreach (int n in neighbors[i]) sum += from[n];
                values[i] = Mathf.Lerp(from[i], sum / neighbors[i].Length, weights[i] * amount);
            }
        }

        /// <summary>由三角形求每个点的相邻点。</summary>
        public static int[][] BuildNeighbors(int[] triangles, int[] vertexToPoint, int pointCount)
        {
            var sets = new HashSet<int>[pointCount];
            for (int i = 0; i < pointCount; i++) sets[i] = new HashSet<int>();
            for (int i = 0; i < triangles.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = vertexToPoint[triangles[i + k]], b = vertexToPoint[triangles[i + (k + 1) % 3]];
                    if (a == b) continue;
                    sets[a].Add(b);
                    sets[b].Add(a);
                }

            var result = new int[pointCount][];
            for (int i = 0; i < pointCount; i++)
            {
                result[i] = new int[sets[i].Count];
                sets[i].CopyTo(result[i]);
            }
            return result;
        }
    }
}
