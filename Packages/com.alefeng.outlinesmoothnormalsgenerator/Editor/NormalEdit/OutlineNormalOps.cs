using System.Collections.Generic;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 法线编辑的纯运算：只读写传入的数组，不碰网格、界面与撤销。
    /// 数组都以【点】为下标，<c>selected</c> 为 false 的点不受影响。
    /// </summary>
    public static class OutlineNormalOps
    {
        /// <summary>把 <paramref name="from"/> 里的方向旋转后写入 <paramref name="directions"/>。</summary>
        public static void Rotate(Vector3[] directions, Vector3[] from, bool[] selected, Quaternion rotation)
        {
            for (int i = 0; i < directions.Length; i++)
                if (selected[i]) directions[i] = (rotation * from[i]).normalized;
        }

        public static void Set(Vector3[] directions, bool[] selected, Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-12f) return;   // 零向量不是方向
            direction.Normalize();
            for (int i = 0; i < directions.Length; i++)
                if (selected[i]) directions[i] = direction;
        }

        /// <summary>选中点的平均方向；互相抵消时返回零向量。</summary>
        public static Vector3 Average(Vector3[] directions, bool[] selected)
        {
            var sum = Vector3.zero;
            for (int i = 0; i < directions.Length; i++)
                if (selected[i]) sum += directions[i];
            return sum.sqrMagnitude > 1e-8f ? sum.normalized : Vector3.zero;
        }

        /// <summary>向相邻点（含未选中的）的平均方向靠拢。<paramref name="amount"/> 为 0–1。</summary>
        public static void Smooth(Vector3[] directions, bool[] selected, int[][] neighbors, float amount)
        {
            var from = (Vector3[])directions.Clone();   // 全部基于旧值计算，结果与遍历顺序无关
            for (int i = 0; i < directions.Length; i++)
            {
                if (!selected[i]) continue;
                var sum = from[i];
                foreach (int n in neighbors[i]) sum += from[n];
                if (sum.sqrMagnitude < 1e-8f) continue;
                var mixed = Vector3.Lerp(from[i], sum.normalized, amount);
                if (mixed.sqrMagnitude > 1e-8f) directions[i] = mixed.normalized;
            }
        }

        /// <summary>
        /// 指向目标点，或从目标点散开。
        /// </summary>
        /// <param name="toDirectionSpace">positions / target 所在空间 → 方向所在空间的旋转。</param>
        public static void Aim(Vector3[] directions, bool[] selected, Vector3[] positions, Vector3 target,
                               bool away, Quaternion toDirectionSpace)
        {
            for (int i = 0; i < directions.Length; i++)
            {
                if (!selected[i]) continue;
                var d = away ? positions[i] - target : target - positions[i];
                if (d.sqrMagnitude > 1e-12f) directions[i] = (toDirectionSpace * d).normalized;
            }
        }

        public static void Flip(Vector3[] directions, bool[] selected)
        {
            for (int i = 0; i < directions.Length; i++)
                if (selected[i]) directions[i] = -directions[i];
        }

        public static void Copy(Vector3[] directions, Vector3[] from, bool[] selected)
        {
            for (int i = 0; i < directions.Length; i++)
                if (selected[i]) directions[i] = from[i];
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

        // ── 描边强弱 ──────────────────────────────────────────────────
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
        public static void PaintStrength(float[] strength, float[] weights, float target, float amount)
        {
            for (int i = 0; i < strength.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                float s = Mathf.Lerp(strength[i], target, weights[i] * amount);
                strength[i] = Mathf.Abs(s - target) < 1f / 255f ? target : s;
            }
        }

        /// <summary>向相邻点的平均强弱靠拢。</summary>
        public static void SmoothStrength(float[] strength, float[] weights, int[][] neighbors, float amount)
        {
            var from = (float[])strength.Clone();
            for (int i = 0; i < strength.Length; i++)
            {
                if (weights[i] <= 0f || neighbors[i].Length == 0) continue;
                float sum = 0f;
                foreach (int n in neighbors[i]) sum += from[n];
                strength[i] = Mathf.Lerp(from[i], sum / neighbors[i].Length, weights[i] * amount);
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
