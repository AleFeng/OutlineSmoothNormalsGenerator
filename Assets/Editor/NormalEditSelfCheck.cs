using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Depth = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.DepthChannel;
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
            DepthRoundTrip();
            DirectionOps();
            BrushOps();
            FalloffWeights();
            Mirroring();
            MaskTexture();
            PaintOnTexture();
            DoubleSidedEdits();
            SameNameMeshes();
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

        /// <summary>深度偏移：没有数据时恒为 0；写入再读出一致；与强弱、方向各占通道互不影响。</summary>
        private static void DepthRoundTrip() => WithCube(mesh =>
        {
            var none = new float[mesh.vertexCount];
            Same(none, StorageWriter.ReadDepth(mesh, Depth.G), "没有顶点色");
            StorageWriter.WriteToVertexColor(mesh, OutlineSmoothNormalsCalculator.Calculate(mesh));
            Check(StorageWriter.IsDepthUnpainted(mesh, Depth.G) && !StorageWriter.HasDepthData(mesh, Depth.G), "填充值 128 应视为没画过");
            Same(none, StorageWriter.ReadDepth(mesh, Depth.G), "填充值 128");

            var before  = Direction(mesh, Mode.VertexColor, Pair.BA);
            var painted = new float[mesh.vertexCount];
            for (int i = 0; i < painted.Length; i++) painted[i] = i / (painted.Length - 1f);
            StorageWriter.WriteStrength(mesh, painted, Mode.VertexColor, 1, Strength.R);
            StorageWriter.WriteDepth(mesh, painted, Depth.G);
            Same(painted, StorageWriter.ReadDepth(mesh, Depth.G), "往返");
            Same(painted, StorageWriter.ReadStrength(mesh, Mode.VertexColor, 1, Strength.R), "写深度改动了强弱");
            Same(before, Direction(mesh, Mode.VertexColor, Pair.BA), "写深度改动了方向");

            StorageWriter.WriteDepth(mesh, none, Depth.G);
            Check(mesh.colors32[0].g == 255 && !StorageWriter.HasDepthData(mesh, Depth.G), "不偏移应写成白色");
            StorageWriter.WriteDepth(mesh, painted, Depth.Off);
            Same(none, StorageWriter.ReadDepth(mesh, Depth.Off), "没选通道");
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
            var weights  = new[] { 1f, 1f, 0.5f, 0.5f, 0f, 0f, 0f, 0f };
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
                    if (weights[i] == 0f) Check(d[i] == original[i], what + " 动了未选中的点");
                }
            }

            var turn = Quaternion.Euler(30f, 50f, 70f);
            var at   = positions.ToArray();
            Test("旋转", d => OutlineNormalOps.Rotate(d, original, weights, turn));
            Test("设置", d => OutlineNormalOps.Set(d, original, weights, new Vector3(0f, 5f, 0f)));
            Test("设置零向量", d => OutlineNormalOps.Set(d, original, weights, Vector3.zero));
            Test("平滑", d => OutlineNormalOps.Smooth(d, original, weights, chain, 0.5f));
            Test("指向自身位置", d => OutlineNormalOps.Aim(d, original, weights, at, at[0], false, turn));
            Test("翻转", d => OutlineNormalOps.Flip(d, original, weights));

            var full = new[] { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
            var work = (Vector3[])original.Clone();
            OutlineNormalOps.Rotate(work, original, full, turn);
            OutlineNormalOps.Rotate(work, (Vector3[])work.Clone(), full, Quaternion.Inverse(turn));
            for (int i = 0; i < 8; i++) Check((work[i] - original[i]).magnitude < 1e-4f, "旋转再反转应还原");

            OutlineNormalOps.Rotate(work, original, weights, turn);
            float whole = Vector3.Angle(work[0], original[0]);
            Check(Mathf.Abs(Vector3.Angle(work[0], turn * original[0])) < 0.1f && whole > 1f, "权重 1 应转满");
            Check(Vector3.Angle(work[2], turn * original[2]) > 1f && Vector3.Angle(work[2], original[2]) > 1f, "权重 0.5 应只转一部分");

            OutlineNormalOps.Aim(work, original, full, at, Vector3.zero, true, Quaternion.identity);
            for (int i = 0; i < 8; i++) Check((work[i] - original[i]).magnitude < 1e-4f, "从中心散开应等于对角线方向");

            Check(OutlineNormalOps.Average(original, full) == Vector3.zero, "互相抵消的平均应返回零向量");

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
            for (int i = 0; i < 20; i++) OutlineNormalOps.PaintValues(strength, weights, 0f, 0.5f);
            Check(strength[0] == 0f && strength[2] == 0f, "反复涂抹应到达真正的 0");
            Check(strength[6] == 1f, "半径外不应改变");

            OutlineNormalOps.SmoothValues(strength, OutlineNormalOps.BrushWeights(line, Vector3.zero, 9f, 0.9f), neighbors, 1f);
            foreach (float s in strength) Check(s >= 0f && s <= 1f, "平滑后越界");
            Check(strength[0] == 0f && strength[10] == 1f, "平坦处平滑后不应改变");
        }

        /// <summary>衰减：沿表面逐渐减弱，断开的部分再近也不受影响。</summary>
        private static void FalloffWeights()
        {
            // 0–4 连成一条直线，5 紧挨着 0 但不相连。
            var positions = new[] { Vector3.zero, Vector3.right, Vector3.right * 2, Vector3.right * 3, Vector3.right * 4, Vector3.up * 0.01f };
            var neighbors = new[] { new[] { 1 }, new[] { 0, 2 }, new[] { 1, 3 }, new[] { 2, 4 }, new[] { 3 }, new int[0] };
            var w = OutlineNormalOps.Falloff(new[] { true, false, false, false, false, false }, positions, neighbors, 2.5f);
            Check(w[0] == 1f && w[1] < 1f && w[1] > w[2] && w[2] > 0f, "衰减应由近到远减弱");
            Check(w[3] == 0f && w[4] == 0f, "范围外应为 0");
            Check(w[5] == 0f, "不相连的点不应受影响");
        }

        /// <summary>对称：配对正确、中线点留在面内、两侧结果严格镜像、偏离原点的模型也能识别。</summary>
        private static void Mirroring()
        {
            foreach (float shift in new[] { 0f, 7f })
            {
                // 三对左右对称的点、一个中线上的点、一个没有对应点的孤点。
                var positions = new[]
                {
                    new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0),
                    new Vector3(2, 0, 1), new Vector3(-2, 0, 1), new Vector3(0, 1, 0), new Vector3(0.7f, 0.5f, 0.3f),
                };
                for (int i = 0; i < positions.Length; i++) positions[i].x += shift;
                var bounds = GeometryUtility.CalculateBounds(positions, Matrix4x4.identity);
                var mirror = OutlineMirror.Build(positions, bounds, 0);
                Check(mirror.Map[0] == 1 && mirror.Map[1] == 0 && mirror.Map[4] == 5, "对称配对不对");
                Check(mirror.Map[6] == 6 && mirror.Map[7] == -1, "中线点应对应自己，孤点没有对应");
                Check(Mathf.Approximately(mirror.MatchRate, 7f / 8f), "匹配率不对");

                // 两侧都选中一部分，重心在 + 侧：以 + 侧为准。
                mirror.Split(new[] { 1f, 0f, 1f, 1f, 1f, 0f, 1f, 1f }, out var main, out var mirrored);
                Check(main[0] == 1f && main[1] == 0f && main[3] == 0f && mirrored[1] == 1f && mirrored[3] == 1f, "权重拆分不对");
                Check(main[7] == 1f && mirrored[7] == 0f && main[6] == 1f, "孤点与中线点应照原样操作");

                var toWorld = Quaternion.Euler(20f, 40f, 60f);   // 方向存在另一个空间里
                var toLocal = Quaternion.Inverse(toWorld);
                var from    = new Vector3[8];
                for (int i = 0; i < 8; i++) from[i] = toLocal * new Vector3(positions[i].x - shift, 0.4f, 1f).normalized;
                var d    = (Vector3[])from.Clone();
                var turn = Quaternion.Euler(15f, 35f, -25f);
                OutlineNormalOps.Rotate(d, from, main, toLocal * turn * toWorld);
                OutlineNormalOps.Rotate(d, from, mirrored, toLocal * mirror.Reflect(turn) * toWorld);
                mirror.KeepOnPlane(d, main, toWorld);
                for (int p = 0; p < 7; p++)
                    Check((mirror.Reflect(toWorld * d[p]) - toWorld * d[mirror.Map[p]]).magnitude < 1e-4f, $"点 {p} 两侧不是镜像");
                Check((d[0] - from[0]).magnitude > 0.1f, "应确实转动了");

                var strength = new[] { 0.2f, 1f, 0.3f, 1f, 0.4f, 1f, 0.5f, 0.6f };
                mirror.CopySide(strength, true, v => v);
                Check(strength[1] == 0.2f && strength[3] == 0.3f && strength[5] == 0.4f && strength[6] == 0.5f, "整侧镜像不对");
            }
        }

        /// <summary>
        /// 双面重合的面片：正反法线抵消，同一个点上各顶点的计算结果相反。手动编辑套回时，
        /// 这些顶点仍须是同一个方向，否则描边会在那里裂开。
        /// </summary>
        private static void DoubleSidedEdits()
        {
            var mesh = new Mesh { name = "DoubleSided" };
            try
            {
                var quad = new[] { Vector3.zero, Vector3.up, new Vector3(1, 1, 0), Vector3.right };
                var vertices = new List<Vector3>(quad);
                vertices.AddRange(quad);
                mesh.SetVertices(vertices);
                mesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                                                    Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 }, 0);

                var calculated = OutlineSmoothNormalsCalculator.Calculate(mesh);
                Check(calculated[0] == -calculated[4], "前提：正反两面的计算结果应相反");

                // 编辑集不对外公开，经工具的「取出 → 套回」走一遍。
                var type   = typeof(StorageWriter).Assembly.GetType("OutlineSmoothNormalsGenerator.OutlineEditSet");
                var config = Activator.CreateInstance(type.Assembly.GetType("OutlineSmoothNormalsGenerator.OutlineBakeConfig"));
                config.GetType().GetField("Mode").SetValue(config, Mode.TangentSpace);
                config.GetType().GetField("MergeTolerance").SetValue(config, OutlineSmoothNormalsCalculator.DefaultMergeTolerance);

                StorageWriter.WriteToTangent(mesh, calculated);
                var untouched = type.GetMethod("Extract").Invoke(null, new[] { mesh, config, true });
                Check((int)type.GetProperty("EditedCount").GetValue(untouched) == 0, "没改过的双面重合点不应算作手动编辑");

                StorageWriter.WriteToTangent(mesh, Array.ConvertAll(calculated, _ => new Vector3(1, 2, 3).normalized));
                var set    = type.GetMethod("Extract").Invoke(null, new[] { mesh, config, true });
                var result = type.GetMethod("ApplyTo").Invoke(set, new object[] { mesh, calculated, OutlineSmoothNormalsCalculator.DefaultMergeTolerance });
                foreach (var d in (Vector3[])result.GetType().GetField("Directions").GetValue(result))
                    Check(Vector3.Angle(d, new Vector3(1, 2, 3)) < 0.1f, "双面重合处套回后方向不一致：" + d);
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        /// <summary>遮罩贴图：画出来再按 Shader 的方式采样回去，与原值一致；边界处不混进底色。</summary>
        private static void MaskTexture()
        {
            const int size = 64;
            const string path = "Assets/_NormalEditSelfCheck.png";
            // 两个分开的方块：一块从 0 渐变到 1，一块恒为 0。
            var uv = new[]
            {
                new Vector2(0.1f, 0.1f), new Vector2(0.4f, 0.1f), new Vector2(0.4f, 0.4f), new Vector2(0.1f, 0.4f),
                new Vector2(0.6f, 0.6f), new Vector2(0.9f, 0.6f), new Vector2(0.9f, 0.9f), new Vector2(0.6f, 0.9f),
            };
            var triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            var strength  = new[] { 0f, 1f, 1f, 0f, 0f, 0f, 0f, 0f };
            try
            {
                var pixels = OutlineStrengthTexture.Rasterize(uv, triangles, strength, size);
                Check(pixels[0] == 1f, "没画到的地方应为满宽");
                var texture = OutlineStrengthTexture.Save(pixels, size, path);
                var back    = OutlineStrengthTexture.Sample(texture, uv);
                for (int i = 0; i < uv.Length; i++)
                    Check(Mathf.Abs(back[i] - strength[i]) < 0.06f, $"贴图往返：[{i}] 期望 {strength[i]}，实际 {back[i]}");
                float middle = OutlineStrengthTexture.Sample(texture, new[] { new Vector2(0.25f, 0.25f) })[0];
                Check(Mathf.Abs(middle - 0.5f) < 0.02f, $"中间值应为 0.5（没有做 sRGB 换算），实际 {middle}");
            }
            finally { AssetDatabase.DeleteAsset(path); }
        }

        /// <summary>直接画到贴图：画过的顶点读回来就是画的值，没画的像素与其他通道不变，sRGB 贴图也一样。</summary>
        private static void PaintOnTexture()
        {
            const string path = "Assets/_NormalEditSelfCheck.png";
            var uv        = new[] { new Vector2(0.1f, 0.1f), new Vector2(0.45f, 0.1f), new Vector2(0.1f, 0.45f),
                                    new Vector2(0.6f, 0.6f), new Vector2(0.9f, 0.6f), new Vector2(0.6f, 0.9f) };
            var triangles = new[] { 0, 1, 2, 3, 4, 5 };
            foreach (bool srgb in new[] { false, true })
                try
                {
                    var source = new Texture2D(128, 64, TextureFormat.RGBA32, false, true);
                    var pixels = new Color32[128 * 64];
                    for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32((byte)(120 + i % 60), (byte)i, (byte)(i / 7), (byte)(i / 3));
                    source.SetPixels32(pixels);
                    System.IO.File.WriteAllBytes(path, source.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(source);
                    AssetDatabase.ImportAsset(path);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.sRGBTexture        = srgb;
                    importer.mipmapEnabled      = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();

                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    Check(OutlineStrengthTexture.CanPaint(texture), "8-bit PNG 应该可以画");
                    var before = OutlineStrengthTexture.Sample(texture, uv);
                    var after  = (float[])before.Clone();
                    after[0] = after[1] = after[2] = 0f;   // 第一个三角形涂到 0，第二个不动
                    OutlineStrengthTexture.Paint(texture, uv, triangles, before, after);

                    var back = OutlineStrengthTexture.Sample(texture, uv);
                    for (int i = 0; i < uv.Length; i++)
                        Check(Mathf.Abs(back[i] - after[i]) < 0.005f, $"画到贴图（sRGB={srgb}）：[{i}] 期望 {after[i]}，实际 {back[i]}");

                    var result = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                    result.LoadImage(System.IO.File.ReadAllBytes(path));
                    var written = result.GetPixels32();
                    UnityEngine.Object.DestroyImmediate(result);
                    int changed = 0;
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        Check(written[i].g == pixels[i].g && written[i].b == pixels[i].b && written[i].a == pixels[i].a, "其他通道被改动");
                        if (written[i].r == pixels[i].r) continue;
                        changed++;
                        // 三角形到 (57, 28) 为止，只允许多出采样用的一两个像素：旁边可能是其他网格的内容。
                        Check(i % 128 <= 60 && i / 128 <= 31, "没画到的像素被改动");
                    }
                    Check(changed > 0, "贴图没有写入");
                }
                finally { AssetDatabase.DeleteAsset(path); }
        }

        /// <summary>编辑文件：同名网格按层级路径对应，对不上时不猜；名字唯一时换了层级、或旧文件没有路径也能对上。</summary>
        private static void SameNameMeshes()
        {
            var type = typeof(StorageWriter).Assembly.GetType("OutlineSmoothNormalsGenerator.OutlineEditFile");
            var eyeL = new Mesh { name = "Eye" };
            var eyeR = new Mesh { name = "Eye" };
            var body = new Mesh { name = "Body" };
            try
            {
                System.Collections.IDictionary Match(string records, params (Mesh, string)[] model)
                    => (System.Collections.IDictionary)type.GetMethod("Match").Invoke(
                        JsonUtility.FromJson("{\"meshes\":[" + records + "]}", type), new object[] { new List<(Mesh, string)>(model) });
                string Path(object record) => (string)record.GetType().GetField("path").GetValue(record);

                const string both = "{\"mesh\":\"Eye\",\"path\":\"L/Eye\",\"shared\":true},{\"mesh\":\"Eye\",\"path\":\"R/Eye\",\"shared\":true}," +
                                    "{\"mesh\":\"Body\",\"path\":\"Body\"}";
                var match = Match(both, (eyeR, "R/Eye"), (body, "Root/Body"), (eyeL, "L/Eye"));
                Check(match.Count == 3 && Path(match[eyeL]) == "L/Eye" && Path(match[eyeR]) == "R/Eye", "同名网格对应错误");
                Check(!Match(both, (eyeL, "Other/Eye")).Contains(eyeL), "同名网格换了层级时不应去猜");
                Check(Match(both, (eyeL, "L/Eye"), (eyeR, "L/Eye")).Count == 0, "名字与路径都相同时不应去猜");
                Check(Match("{\"mesh\":\"Eye\"}", (eyeL, "L/Eye")).Contains(eyeL), "旧文件没有路径，名字唯一时应对上");
                Check(Match("{\"mesh\":\"Eye\"}", (eyeL, "L/Eye"), (eyeR, "R/Eye")).Count == 0, "旧文件遇到同名网格时不应去猜");
            }
            finally
            {
                foreach (var mesh in new[] { eyeL, eyeR, body }) UnityEngine.Object.DestroyImmediate(mesh);
            }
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
