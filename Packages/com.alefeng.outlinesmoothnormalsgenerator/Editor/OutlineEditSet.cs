using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 一个网格上的全部手动编辑，不依赖具体的网格对象：可以存成文件，也可以套到改过的模型上。
    ///
    /// 【对应关系】拓扑没变时按点的序号对应，美术挪动顶点、改变比例都不影响；拓扑变了就按
    /// 最近的点对应，超出 <see cref="MaxDistanceRatio"/> 的不套用。最近点是在【所有】旧点里找，
    /// 不只是编辑过的：否则编辑区边上新增的点会被误当成编辑过。
    ///
    /// 【方向】记下编辑时自动计算的方向作参照。套用时，新旧参照转了多少，编辑过的方向就跟着
    /// 转多少，表面变形后仍然贴合；模型没变时等于原样还原。
    /// </summary>
    [Serializable]
    internal sealed class OutlineEditSet
    {
        /// <summary>按最近点对应时允许的最大距离，占模型尺寸的比例。</summary>
        private const float MaxDistanceRatio = 0.01f;

        // 数组以 Base64 存放：几千个点逐个写成文本，文件会大好几倍。
        [SerializeField] private string topology;     // 三角形（以点为下标）的校验值
        [SerializeField] private string positions;    // Vector3 × 点数
        [SerializeField] private string edited;       // int × n，手动改过方向的点
        [SerializeField] private string references;   // Vector3 × n，这些点当时自动计算的方向
        [SerializeField] private string directions;   // Vector3 × n，手动改成的方向
        [SerializeField] private string strength;     // float × 点数，全为满宽时为空
        [SerializeField] private string depth;        // float × 点数，全不偏移时为空

        // 取出编辑的那个网格上，每个顶点原来的方向，没改过的为 null。只在内存里用，不写进文件。
        [NonSerialized] private Vector3?[] _keptVertices;

        /// <summary>手动改过方向的点数。</summary>
        public int EditedCount => Unpack<int>(edited).Length;
        public bool HasStrength => !string.IsNullOrEmpty(strength);
        public bool HasDepth    => !string.IsNullOrEmpty(depth);
        public bool IsEmpty     => EditedCount == 0 && !HasStrength && !HasDepth;

        /// <summary>
        /// 从网格上现有的数据里取出手动编辑：与自动计算结果不同的方向，加上画过的强弱与深度偏移。
        /// 解不出平滑法线时返回 null。
        /// </summary>
        /// <param name="withDirections">
        /// 方向是否手动改过。没改过时不取方向：退化切线、换过容差等也会造成差异，那些不是编辑。
        /// </param>
        public static OutlineEditSet Extract(Mesh mesh, OutlineBakeConfig config, bool withDirections = true)
        {
            var decoded = config.Decode(mesh);
            if (decoded == null) return null;

            var points     = new Points(mesh, config.MergeTolerance);
            var calculated = Calculate(mesh, config.MergeTolerance);
            // 生成时用的容差可能与现在的设置不同；与默认容差的结果吻合，同样算没改过。
            var fallback   = Mathf.Approximately(config.MergeTolerance, OutlineSmoothNormalsCalculator.DefaultMergeTolerance)
                ? calculated : Calculate(mesh, OutlineSmoothNormalsCalculator.DefaultMergeTolerance);
            if (calculated == null || fallback == null) return null;

            // 顶点色只有 8-bit，解出来与原值本就差零点几度，不能算作改过。
            float threshold = config.Mode == OutlineSmoothNormalsGeneratorWindow.StorageMode.VertexColor ? 1.5f : 0.1f;

            // 逐顶点与各自的计算结果比，不能先归并再比：双面重合处（嘴唇、眼睑），同一个点上各顶点的
            // 计算结果本就不同，平均之后会被误当成改过。
            var isEdited = new bool[points.Count];
            for (int v = 0; withDirections && v < decoded.Length; v++)
                if (Vector3.Angle(decoded[v], calculated[v]) > threshold && Vector3.Angle(decoded[v], fallback[v]) > threshold)
                    isEdited[points.Map[v]] = true;

            var direction     = points.Average(decoded);
            var editedIndices = new List<int>();
            var before        = new List<Vector3>();
            var after         = new List<Vector3>();
            for (int p = 0; p < points.Count; p++)
            {
                if (!isEdited[p]) continue;
                editedIndices.Add(p);
                before.Add(calculated[points.FirstVertex[p]]);
                after.Add(direction[p]);
            }

            var kept = new Vector3?[decoded.Length];
            for (int v = 0; v < kept.Length; v++)
                if (isEdited[points.Map[v]]) kept[v] = decoded[v];

            return new OutlineEditSet
            {
                _keptVertices = kept,
                topology   = points.TopologyHash(),
                positions  = Pack(points.Positions),
                edited     = Pack(editedIndices.ToArray()),
                references = Pack(before.ToArray()),
                directions = Pack(after.ToArray()),
                strength   = PackUnless(points.Average(config.ReadStrength(mesh)), 1f),
                depth      = PackUnless(points.Average(config.ReadDepth(mesh)), 0f),
            };
        }

        /// <summary>
        /// 在取出编辑的【同一个】网格上重新生成：改过的顶点原样保留，其余用新的计算结果。
        /// 不经过归并与对应，因此反复生成也不会累积误差。
        /// </summary>
        public Vector3[] KeepOnSameMesh(Vector3[] calculated)
        {
            var result = (Vector3[])calculated.Clone();
            for (int v = 0; v < result.Length; v++) result[v] = _keptVertices[v] ?? calculated[v];
            return result;
        }

        /// <summary>套用到另一个网格的结果，数组都以顶点为下标；没有对应数据的为 null。</summary>
        internal struct Result
        {
            public Vector3[] Directions;
            public float[] Strength, Depth;

            /// <summary>两边对得上的点数，不论有没有编辑过。0 说明根本不是同一个模型。</summary>
            public int Matched;

            /// <summary>手动改过方向的点里，套用了的与找不到对应位置的。</summary>
            public int Applied, Missed;
        }

        /// <param name="calculated">目标网格自动计算的平滑法线，编辑叠加在它之上。</param>
        public Result ApplyTo(Mesh mesh, Vector3[] calculated, float mergeTolerance)
        {
            var points       = new Points(mesh, mergeTolerance);
            var oldPositions = Unpack<Vector3>(positions);
            var indices      = Unpack<int>(edited);
            var before       = Unpack<Vector3>(references);
            var after        = Unpack<Vector3>(directions);
            var oldStrength  = Unpack<float>(strength);
            var oldDepth     = Unpack<float>(depth);

            int[] source = Match(points, oldPositions);

            var editOf = new int[oldPositions.Length];   // 旧点 → 第几条编辑，-1 = 没改过
            for (int i = 0; i < editOf.Length; i++) editOf[i] = -1;
            for (int i = 0; i < indices.Length; i++) editOf[indices[i]] = i;

            // 每个点取一个参照。双面重合处（嘴唇、眼睑）正反两面的法线互相抵消，自动计算退回各顶点
            // 自己的法线，同一个点上因此有两个相反的方向，取与当时的参照最接近的那个。
            var reference = new Vector3[points.Count];
            for (int v = 0; v < calculated.Length; v++)
            {
                int p    = points.Map[v];
                int edit = source[p] >= 0 ? editOf[source[p]] : -1;
                if (edit >= 0 && (reference[p] == Vector3.zero ||
                    Vector3.Dot(calculated[v], before[edit]) > Vector3.Dot(reference[p], before[edit])))
                    reference[p] = calculated[v];
            }

            var result = (Vector3[])calculated.Clone();   // 没改过的顶点原样保留计算结果
            var used   = new bool[indices.Length];
            for (int v = 0; v < result.Length; v++)
            {
                int p    = points.Map[v];
                int edit = source[p] >= 0 ? editOf[source[p]] : -1;
                if (edit < 0) continue;
                // 仍然反向，说明参照本身不可靠，不跟着转。
                result[v]  = Vector3.Dot(before[edit], reference[p]) > 0f
                    ? (Quaternion.FromToRotation(before[edit], reference[p]) * after[edit]).normalized : after[edit];
                used[edit] = true;
            }

            int applied = 0;
            foreach (bool u in used) if (u) applied++;

            return new Result
            {
                Directions = result,
                Strength   = oldStrength.Length == 0 ? null : points.Spread(p => source[p] >= 0 ? oldStrength[source[p]] : 1f),
                Depth      = oldDepth.Length    == 0 ? null : points.Spread(p => source[p] >= 0 ? oldDepth[source[p]] : 0f),
                Matched    = Array.FindAll(source, s => s >= 0).Length,
                Applied    = applied,
                Missed     = indices.Length - applied,
            };
        }

        /// <summary>每个新点对应哪个旧点，没有则为 -1。</summary>
        private int[] Match(Points points, Vector3[] oldPositions)
        {
            var source = new int[points.Count];
            if (points.Count == oldPositions.Length && points.TopologyHash() == topology)
            {
                for (int p = 0; p < source.Length; p++) source[p] = p;
                return source;
            }

            float radius = Mathf.Max(SizeOf(oldPositions) * MaxDistanceRatio, 1e-6f);
            var   grid   = new OutlinePointGrid(oldPositions, radius);
            for (int p = 0; p < source.Length; p++) source[p] = grid.Nearest(points.Positions[p], radius);
            return source;
        }

        private static float SizeOf(Vector3[] positions)
            => GeometryUtility.CalculateBounds(positions, Matrix4x4.identity).size.magnitude;

        /// <summary>编辑文件可能被手工改坏或合并出错，用之前先确认各数组对得上。</summary>
        public bool IsValid()
        {
            try
            {
                int count   = Unpack<Vector3>(positions).Length;
                var indices = Unpack<int>(edited);
                return count > 0 &&
                       Array.TrueForAll(indices, i => i >= 0 && i < count) &&
                       Unpack<Vector3>(references).Length == indices.Length &&
                       Unpack<Vector3>(directions).Length == indices.Length &&
                       (!HasStrength || Unpack<float>(strength).Length == count) &&
                       (!HasDepth    || Unpack<float>(depth).Length == count);
            }
            catch (FormatException) { return false; }
            catch (ArgumentException) { return false; }
        }

        /// <summary>在副本上算：网格没有法线时 Calculate 会就地补一份，不能动到原网格。</summary>
        private static Vector3[] Calculate(Mesh mesh, float tolerance)
        {
            if (mesh.normals.Length == mesh.vertexCount) return OutlineSmoothNormalsCalculator.Calculate(mesh, tolerance);
            var copy = UnityEngine.Object.Instantiate(mesh);
            try     { return OutlineSmoothNormalsCalculator.Calculate(copy, tolerance); }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        // ─────────────────────────────────────────────────────────────
        private static string Pack<T>(T[] values) where T : struct
            => values.Length == 0 ? "" : Convert.ToBase64String(MemoryMarshal.AsBytes(values.AsSpan()));

        private static string PackUnless(float[] values, float neutral)
            => Array.TrueForAll(values, v => v == neutral) ? "" : Pack(values);

        private static T[] Unpack<T>(string text) where T : struct
        {
            if (string.IsNullOrEmpty(text)) return Array.Empty<T>();
            var bytes = Convert.FromBase64String(text);
            if (bytes.Length % Marshal.SizeOf<T>() != 0) throw new FormatException();   // 缺了一截，后面的数全会错位
            return MemoryMarshal.Cast<byte, T>(bytes).ToArray();
        }

        /// <summary>把网格的顶点按位置归并成点（与自动计算同一套分组），并在两者之间换算。</summary>
        private sealed class Points
        {
            public readonly int Count;
            public readonly Vector3[] Positions;
            public readonly int[] FirstVertex;

            /// <summary>顶点 → 点。</summary>
            public readonly int[] Map;

            private readonly int[] _triangles;

            public Points(Mesh mesh, float tolerance)
            {
                var vertices = mesh.vertices;
                _triangles   = mesh.triangles;
                Map         = OutlineSmoothNormalsCalculator.BuildPointMap(vertices, tolerance, out Count);
                Positions    = new Vector3[Count];
                FirstVertex  = new int[Count];
                for (int v = vertices.Length - 1; v >= 0; v--)
                {
                    FirstVertex[Map[v]] = v;
                    Positions[Map[v]]   = vertices[v];
                }
            }

            public string TopologyHash()
            {
                var points = Array.ConvertAll(_triangles, v => Map[v]);
                return Hash128.Compute(points).ToString();
            }

            public Vector3[] Average(Vector3[] values)
            {
                var result = new Vector3[Count];
                for (int v = 0; v < values.Length; v++) result[Map[v]] += values[v];
                for (int p = 0; p < Count; p++)
                    result[p] = result[p].sqrMagnitude > 1e-8f ? result[p].normalized : values[FirstVertex[p]];
                return result;
            }

            public float[] Average(float[] values)
            {
                var result  = new float[Count];
                var members = new int[Count];
                for (int v = 0; v < values.Length; v++) { result[Map[v]] += values[v]; members[Map[v]]++; }
                for (int p = 0; p < Count; p++) result[p] /= members[p];
                return result;
            }

            public T[] Spread<T>(Func<int, T> valueOf) => Array.ConvertAll(Map, p => valueOf(p));
        }
    }
}
