using System.Collections.Generic;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 左右对称编辑：找出每个点在对称面另一侧的对应点，并提供跨对称面的换算。
    ///
    /// 对称面垂直于某条坐标轴，位置在「原点」与「模型中心」里取匹配点更多的一个：角色通常以
    /// 原点为中线，单独摆放的道具则往往以自身中心为中线。
    /// </summary>
    public sealed class OutlineMirror
    {
        /// <summary>另一侧的对应点；落在对称面上的点是它自己，没有对应点时为 -1。</summary>
        public int[] Map { get; private set; }

        /// <summary>有对应点的比例，0–1。</summary>
        public float MatchRate { get; private set; }

        private readonly int _axis;
        private float  _plane;
        private int[]  _side;   // +1 / -1，落在对称面上为 0

        private OutlineMirror(int axis) => _axis = axis;

        public static OutlineMirror Build(Vector3[] positions, Bounds bounds, int axis)
        {
            var atOrigin = Build(positions, bounds, axis, 0f);
            var atCenter = Build(positions, bounds, axis, bounds.center[axis]);
            return atCenter.MatchRate > atOrigin.MatchRate ? atCenter : atOrigin;
        }

        private static OutlineMirror Build(Vector3[] positions, Bounds bounds, int axis, float plane)
        {
            // 对称建模的误差远小于此；再放宽，密集处就会认错邻居。
            float tolerance = Mathf.Max(bounds.size.magnitude * 0.0025f, 1e-6f);
            var   result    = new OutlineMirror(axis) { _plane = plane };
            int   count     = positions.Length;
            var   grid      = new OutlinePointGrid(positions, tolerance);

            var map  = result.Map   = new int[count];
            var side = result._side = new int[count];
            for (int p = 0; p < count; p++)
            {
                float offset = positions[p][axis] - plane;
                bool  onPlane = Mathf.Abs(offset) < tolerance * 0.5f;
                side[p] = onPlane ? 0 : offset > 0f ? 1 : -1;
                map[p]  = onPlane ? p : grid.Nearest(result.ReflectPoint(positions[p]), tolerance);
            }

            // 只认互为最近的一对，否则两个点会抢同一个对应点。
            var mutual = new int[count];
            int matched = 0;
            for (int p = 0; p < count; p++)
            {
                mutual[p] = map[p] >= 0 && map[map[p]] == p && side[map[p]] == -side[p] ? map[p] : -1;
                if (mutual[p] >= 0) matched++;
            }
            result.Map       = mutual;
            result.MatchRate = count > 0 ? matched / (float)count : 0f;
            return result;
        }

        public Vector3 ReflectPoint(Vector3 p)
        {
            p[_axis] = 2f * _plane - p[_axis];
            return p;
        }

        public Vector3 Reflect(Vector3 direction)
        {
            direction[_axis] = -direction[_axis];
            return direction;
        }

        /// <summary>镜像后的旋转：转轴是赝矢量，除了反射还要再取反。</summary>
        public Quaternion Reflect(Quaternion rotation)
        {
            var axis = -Reflect(new Vector3(rotation.x, rotation.y, rotation.z));
            return new Quaternion(axis.x, axis.y, axis.z, rotation.w);
        }

        /// <summary>
        /// 把一组权重拆成「照原样操作」与「镜像操作」两份，合起来左右对称。
        /// 两侧都有权重时，以选区重心所在的一侧为准，另一侧跟随。
        /// </summary>
        public void Split(float[] weights, out float[] main, out float[] mirrored)
        {
            float balance = 0f;
            for (int p = 0; p < weights.Length; p++) balance += weights[p] * _side[p];
            int primary = balance < 0f ? -1 : 1;

            main     = new float[weights.Length];
            mirrored = new float[weights.Length];
            for (int p = 0; p < weights.Length; p++)
            {
                int q = Map[p];
                if (q < 0 || q == p) main[p] = weights[p];
                else if (_side[p] == primary) mirrored[q] = main[p] = Mathf.Max(weights[p], weights[q]);
            }
        }

        /// <summary>两侧取较大的权重。</summary>
        public float[] Union(float[] weights)
        {
            var result = (float[])weights.Clone();
            for (int p = 0; p < weights.Length; p++)
                if (Map[p] >= 0) result[p] = Mathf.Max(weights[p], weights[Map[p]]);
            return result;
        }

        /// <summary>落在对称面上的点，方向也要留在面内，否则描边会在中线处歪向一边。</summary>
        public void KeepOnPlane(Vector3[] directions, float[] weights, Quaternion toWorld)
        {
            var toLocal = Quaternion.Inverse(toWorld);
            for (int p = 0; p < directions.Length; p++)
            {
                if (_side[p] != 0 || weights[p] <= 0f) continue;
                var world = toWorld * directions[p];
                world[_axis] = 0f;
                if (world.sqrMagnitude > 1e-8f) directions[p] = (toLocal * world).normalized;
            }
        }

        /// <summary>把一侧的数据复制到另一侧。</summary>
        public void CopySide<T>(T[] data, bool fromPositive, System.Func<T, T> reflect)
        {
            int from = fromPositive ? 1 : -1;
            for (int p = 0; p < data.Length; p++)
                if (_side[p] == from && Map[p] >= 0) data[Map[p]] = reflect(data[p]);
        }
    }

    /// <summary>按格子索引的点集，用来找某个范围内最近的点。</summary>
    public sealed class OutlinePointGrid
    {
        private readonly Vector3[] _points;
        private readonly Dictionary<Vector3Int, int> _heads;
        private readonly int[] _next;
        private readonly float _cell;

        public OutlinePointGrid(Vector3[] points, float cell)
        {
            _points = points;
            _cell   = cell;
            _next   = new int[points.Length];
            _heads  = new Dictionary<Vector3Int, int>(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                var key  = Key(points[i]);
                _next[i] = _heads.TryGetValue(key, out int head) ? head : -1;
                _heads[key] = i;
            }
        }

        private Vector3Int Key(Vector3 p) => Vector3Int.FloorToInt(p / _cell);

        /// <summary>距离不超过 <paramref name="radius"/>（须 ≤ 格子边长）的最近点，没有则为 -1。</summary>
        public int Nearest(Vector3 position, float radius)
        {
            var   center = Key(position);
            int   best   = -1;
            float bestSq = radius * radius;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                if (!_heads.TryGetValue(center + new Vector3Int(x, y, z), out int i)) continue;
                for (; i >= 0; i = _next[i])
                {
                    float sq = (_points[i] - position).sqrMagnitude;
                    if (sq > bestSq || sq == bestSq && i > best && best >= 0) continue;
                    bestSq = sq;
                    best   = i;
                }
            }
            return best;
        }
    }
}
