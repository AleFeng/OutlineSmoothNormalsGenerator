using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Mode = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.StorageMode;
using Pair = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.VertexColorChannel;
using Space = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.NormalSpace;
using Strength = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.StrengthChannel;

namespace OutlineSmoothNormalsGenerator.Demo
{
    /// <summary>
    /// 描边强弱与法线编辑的自检（开发工具，不随插件发布）。任何一条不成立就抛异常。
    /// </summary>
    public static class NormalEditSelfCheck
    {
        private const float ByteError = 0.5f / 255f + 1e-5f;

        [MenuItem("Tools/Outline Demo/Normal Edit Self Check")]
        public static void Run()
        {
            RoundTripAndPreserve();
            UnpaintedMeansFull();
            UvFormats();
            DirectionOps();
            BrushOps();
            Debug.Log("[NormalEditSelfCheck] 全部通过");
        }

        /// <summary>每种存法：强弱写入再读出一致，方向不受影响；重新生成方向后强弱仍在。</summary>
        private static void RoundTripAndPreserve()
        {
            foreach (Mode mode in Enum.GetValues(typeof(Mode)))
            foreach (Pair pair in Enum.GetValues(typeof(Pair)))
            foreach (Strength source in Enum.GetValues(typeof(Strength)))
            {
                int first = (int)pair, ch = source - Strength.R;
                bool vc = mode == Mode.VertexColor;
                if (!vc && pair != Pair.BA) continue;                                   // 通道对只对顶点色有意义
                if (vc && (source == Strength.WithNormal || ch == first || ch == first + 1)) continue;

                WithCube(mesh =>
                {
                    string label = $"{mode}/{pair}/{source}";
                    var normals = OutlineSmoothNormalsCalculator.Calculate(mesh);
                    StorageWriter.Write(mesh, normals, mode, pair, 1, Space.Tangent);
                    var before = Direction(mesh, mode, pair);

                    var painted = new float[mesh.vertexCount];
                    for (int i = 0; i < painted.Length; i++) painted[i] = i / (painted.Length - 1f);

                    StorageWriter.WriteStrength(mesh, painted, mode, 1, source);
                    Same(painted, StorageWriter.ReadStrength(mesh, mode, 1, source), label + " 往返");
                    Same(before, Direction(mesh, mode, pair), label + " 写强弱改动了方向");

                    StorageWriter.Write(mesh, normals, mode, pair, 1, Space.Tangent);
                    Same(painted, StorageWriter.ReadStrength(mesh, mode, 1, source), label + " 重新生成后丢失");
                    Same(before, Direction(mesh, mode, pair), label + " 重新生成后方向不同");
                });
            }
        }

        /// <summary>没画过的数据一律读作满宽；整体刷成半宽不能被误当成没画过。</summary>
        private static void UnpaintedMeansFull() => WithCube(mesh =>
        {
            var full    = StorageWriter.FullStrength(mesh.vertexCount);
            var normals = OutlineSmoothNormalsCalculator.Calculate(mesh);

            Same(full, StorageWriter.ReadStrength(mesh, Mode.UV, 1, Strength.R), "没有顶点色");
            foreach (Mode mode in Enum.GetValues(typeof(Mode)))
            {
                StorageWriter.Write(mesh, normals, mode, Pair.BA, 1, Space.Tangent);
                Same(full, StorageWriter.ReadStrength(mesh, mode, 1, Strength.WithNormal), $"{mode} 旧数据");
            }

            Check(StorageWriter.IsStrengthUnpainted(mesh, Strength.R), "填充值 128 应视为没画过");
            Same(full, StorageWriter.ReadStrength(mesh, Mode.VertexColor, 1, Strength.R), "填充值 128");
            Check(!StorageWriter.HasStrengthData(mesh, Mode.VertexColor, 1, Strength.R), "没画过不应询问");
            Check(StorageWriter.HasStrengthData(mesh, Mode.VertexColor, 1, Strength.B), "来历不明的数据应询问");

            // 别的工具写的、w 为 0 的切线：必须能被发现，否则描边会静默消失。
            StorageWriter.WriteToTangent(mesh, normals);
            Check(!StorageWriter.HasStrengthData(mesh, Mode.TangentSpace, 1, Strength.WithNormal), "正常切线不应询问");
            mesh.tangents = Array.ConvertAll(mesh.tangents, t => new Vector4(t.x, t.y, t.z, 0f));
            Check(StorageWriter.HasStrengthData(mesh, Mode.TangentSpace, 1, Strength.WithNormal), "w 为 0 的切线应询问");

            var half = new float[mesh.vertexCount];
            for (int i = 0; i < half.Length; i++) half[i] = 0.5f;
            StorageWriter.WriteStrength(mesh, half, Mode.VertexColor, 1, Strength.R);
            Same(half, StorageWriter.ReadStrength(mesh, Mode.VertexColor, 1, Strength.R), "整体半宽");
        });

        /// <summary>UV：满宽时保持两分量；三分量的旧版方向不能被当成新格式。</summary>
        private static void UvFormats() => WithCube(mesh =>
        {
            var normals = OutlineSmoothNormalsCalculator.Calculate(mesh);
            StorageWriter.WriteToUV(mesh, normals, 1);
            Check(Dim(mesh) == 2, "没画过强弱应为两分量");

            var zero = new float[mesh.vertexCount];
            StorageWriter.WriteStrength(mesh, zero, Mode.UV, 1, Strength.WithNormal);
            Check(Dim(mesh) == 3 && StorageWriter.HasOctUv(mesh, 1), "画过强弱应为可解码的三分量");

            StorageWriter.WriteStrength(mesh, StorageWriter.FullStrength(zero.Length), Mode.UV, 1, Strength.WithNormal);
            Check(Dim(mesh) == 2, "全部恢复满宽应回到两分量");

            mesh.SetUVs(1, new List<Vector3>(normals));
            StorageWriter.InspectThreeComponentUv(mesh, 1, out bool legacy, out bool withStrength);
            Check(legacy && !withStrength && !StorageWriter.HasOctUv(mesh, 1), "旧版数据应识别为旧版");
            StorageWriter.WriteToUV(mesh, normals, 1);
            Check(Dim(mesh) == 2, "旧版数据不应被当成强弱保留下来");

            // 朝 -Z 的平面在对象空间下编码到 [0,1] 的角上，数值上最像旧版的单位方向。
            var back = Array.ConvertAll(normals, _ => new Vector3(-1e-7f, -1e-7f, -1f));
            StorageWriter.WriteToUV(mesh, back, 1, Space.Object);
            StorageWriter.WriteStrength(mesh, zero, Mode.UV, 1, Strength.WithNormal);
            StorageWriter.WriteToUV(mesh, back, 1, Space.Object);
            Same(zero, StorageWriter.ReadStrength(mesh, Mode.UV, 1, Strength.WithNormal), "朝 -Z 平面刷到 0 后重新生成");
        });

        /// <summary>方向运算：只动选中的点、结果恒为单位向量，且可逆的操作能还原。</summary>
        private static void DirectionOps()
        {
            // 8 个点在立方体的角上、方向沿对角线；0–4 连成一串，其余孤立。
            var points    = new[] { -1, 1 };
            var positions = new List<Vector3>();
            foreach (int x in points) foreach (int y in points) foreach (int z in points)
                positions.Add(new Vector3(x, y, z));
            var original = positions.ConvertAll(p => p.normalized).ToArray();
            var selected = new[] { true, true, true, true, false, false, false, false };
            var chain    = new int[8][];
            for (int i = 0; i < 8; i++)
                chain[i] = i < 5 ? new[] { Mathf.Max(i - 1, 0), Mathf.Min(i + 1, 4) } : new[] { 5 };

            void Test(string what, Action<Vector3[]> op)
            {
                var d = (Vector3[])original.Clone();
                op(d);
                for (int i = 0; i < 8; i++)
                {
                    Check(Mathf.Abs(d[i].magnitude - 1f) < 1e-4f, what + " 后不是单位向量");
                    if (!selected[i]) Check(d[i] == original[i], what + " 动了未选中的点");
                }
            }

            var turn = Quaternion.Euler(30f, 50f, 70f);
            Test("旋转", d => OutlineNormalOps.Rotate(d, original, selected, turn));
            Test("设置", d => OutlineNormalOps.Set(d, selected, new Vector3(0f, 5f, 0f)));
            Test("设置零向量", d => OutlineNormalOps.Set(d, selected, Vector3.zero));
            Test("平滑", d => OutlineNormalOps.Smooth(d, selected, chain, 0.5f));
            Test("指向自身位置", d => OutlineNormalOps.Aim(d, selected, positions.ToArray(), positions[0], false, turn));
            Test("翻转", d => OutlineNormalOps.Flip(d, selected));

            var work = (Vector3[])original.Clone();
            OutlineNormalOps.Rotate(work, original, selected, turn);
            OutlineNormalOps.Rotate(work, (Vector3[])work.Clone(), selected, Quaternion.Inverse(turn));
            for (int i = 0; i < 8; i++) Check((work[i] - original[i]).magnitude < 1e-4f, "旋转再反转应还原");

            OutlineNormalOps.Aim(work, selected, positions.ToArray(), Vector3.zero, true, Quaternion.identity);
            for (int i = 0; i < 8; i++) Check((work[i] - original[i]).magnitude < 1e-4f, "从中心散开应等于对角线方向");

            Check(OutlineNormalOps.Average(original, new[] { true, true, true, true, true, true, true, true }) == Vector3.zero,
                  "互相抵消的平均应返回零向量");

            var linked = new bool[8];
            linked[0] = true;
            OutlineNormalOps.SelectLinked(linked, chain);
            for (int i = 0; i < 8; i++) Check(linked[i] == (i < 5), "选相连的范围不对");
        }

        /// <summary>画刷：半径外不动、反复涂抹能到达真正的 0、平滑不越界。</summary>
        private static void BrushOps()
        {
            var line = new Vector3[11];   // 0, 0.1 … 1
            for (int i = 0; i < line.Length; i++) line[i] = new Vector3(i * 0.1f, 0f, 0f);
            var neighbors = new int[11][];
            for (int i = 0; i < 11; i++) neighbors[i] = new[] { Mathf.Max(i - 1, 0), Mathf.Min(i + 1, 10) };

            var weights = OutlineNormalOps.BrushWeights(line, Vector3.zero, 0.55f, 0.5f);
            Check(weights[0] == 1f && weights[2] == 1f, "硬度范围内权重应为 1");
            Check(weights[3] > weights[4] && weights[4] > weights[5] && weights[5] > 0f, "边缘应逐渐降低");
            Check(weights[6] == 0f, "半径外应为 0");

            var strength = StorageWriter.FullStrength(11);
            for (int i = 0; i < 20; i++) OutlineNormalOps.PaintStrength(strength, weights, 0f, 0.5f);
            Check(strength[0] == 0f && strength[2] == 0f, "反复涂抹应到达真正的 0");
            Check(strength[6] == 1f, "半径外不应改变");

            OutlineNormalOps.SmoothStrength(strength, OutlineNormalOps.BrushWeights(line, Vector3.zero, 9f, 0.9f), neighbors, 1f);
            foreach (float s in strength) Check(s >= 0f && s <= 1f, "平滑后越界");
            Check(strength[0] == 0f && strength[10] == 1f, "平坦处平滑后不应改变");
        }

        // ─────────────────────────────────────────────────────────────
        private static void WithCube(Action<Mesh> test)
        {
            var mesh = UnityEngine.Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            try { test(mesh); }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        /// <summary>方向数据的原始分量，拼成一维数组便于比较。</summary>
        private static float[] Direction(Mesh mesh, Mode mode, Pair pair)
        {
            var result = new List<float>();
            var uv = new List<Vector2>();
            mesh.GetUVs(1, uv);
            var colors = mesh.colors32;
            var tangents = mesh.tangents;
            for (int i = 0; i < mesh.vertexCount; i++)
                switch (mode)
                {
                    case Mode.VertexColor:
                        result.Add(colors[i][(int)pair]);
                        result.Add(colors[i][(int)pair + 1]);
                        break;
                    case Mode.TangentSpace:
                        result.Add(tangents[i].x); result.Add(tangents[i].y); result.Add(tangents[i].z);
                        break;
                    default:
                        result.Add(uv[i].x); result.Add(uv[i].y);
                        break;
                }
            return result.ToArray();
        }

        private static int Dim(Mesh mesh)
            => mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord1);

        private static void Same(float[] expected, float[] actual, string what)
        {
            Check(expected.Length == actual.Length, what + "：长度不同");
            for (int i = 0; i < expected.Length; i++)
                Check(Mathf.Abs(expected[i] - actual[i]) <= ByteError, $"{what}：[{i}] 期望 {expected[i]}，实际 {actual[i]}");
        }

        private static void Check(bool ok, string what)
        {
            if (!ok) throw new Exception("[NormalEditSelfCheck] 不通过：" + what);
        }
    }
}
