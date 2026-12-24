using System.Collections.Generic;
using UnityEngine;
using NormalSpace = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.NormalSpace;
using StorageMode = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.StorageMode;
using DepthChannel = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.DepthChannel;
using StrengthChannel = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.StrengthChannel;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 将平滑法线数据写入不同存储通道。
    ///
    /// 三种方式存的都是完整三维方向，格式定义见 OutlineSmoothNormalsCodec 与
    /// Shader/OutlineSmoothNormals.hlsl。方向本身写在对象空间还是切线空间，
    /// 由 <see cref="NormalSpace"/> 决定 —— 与「写进哪个通道」正交。
    ///
    /// 所有写入都是幂等的：不读取自身此前写入的结果作为输入，因此重复点击
    /// 「生成」不会累积误差、也不会损坏数据。切线空间转换读的是 mesh.normals /
    /// mesh.tangents，都不是本类写入的目标（切线存储模式恒为对象空间、不做转换），
    /// 幂等性因此不受影响。
    ///
    /// 描边强弱（[0,1] 标量）是独立于方向的另一份数据：重写方向时一律保留已有的强弱，
    /// 改强弱时不动方向。
    /// </summary>
    public static class StorageWriter
    {
        /// <summary>按存储方式分派写入。工具窗口与导入自动烘焙共用这一处。</summary>
        public static void Write(Mesh mesh, Vector3[] smoothNormals, StorageMode mode,
            OutlineSmoothNormalsGeneratorWindow.VertexColorChannel vcChannel, int uvChannel, NormalSpace space)
        {
            switch (mode)
            {
                case StorageMode.VertexColor:
                    WriteToVertexColor(mesh, smoothNormals, vcChannel, space);
                    break;
                case StorageMode.TangentSpace:
                    WriteToTangent(mesh, smoothNormals);
                    break;
                case StorageMode.UV:
                    WriteToUV(mesh, smoothNormals, uvChannel, space);
                    break;
            }
        }

        // ═══════════════════════════════════════════════════════════════
        //  存储空间转换
        // ═══════════════════════════════════════════════════════════════
        /// <summary>
        /// 按目标空间换算一遍平滑法线。对象空间时原样返回，切线空间时逐顶点
        /// 投影到该顶点自身的 TBN。
        ///
        /// 永远返回新数组而不就地改写入参：调用方（生成器窗口）会把同一份
        /// 计算结果复用于预览叠加层，就地改会让预览显示的是切线空间坐标。
        ///
        /// 缺法线或缺切线时无法构造基，退回对象空间并告警 —— 此时写出的数据
        /// 与材质上选的「切线空间」不匹配，描边会整体偏斜。正常流程走不到这里：
        /// OutlineMeshValidator 会在烘焙前就把这种网格报为 Error。
        /// </summary>
        private static Vector3[] ResolveSpace(Mesh mesh, Vector3[] smoothNormals, NormalSpace space)
        {
            if (space == NormalSpace.Object) return smoothNormals;

            int vCount = mesh.vertexCount;
            var normals  = mesh.normals;
            var tangents = mesh.tangents;

            bool normalsOk  = normals  != null && normals.Length  == vCount;
            bool tangentsOk = tangents != null && tangents.Length == vCount;
            if (!normalsOk || !tangentsOk)
            {
                // 三种缺失组合各取一句完整文案，不再按条件拼词 —— 拼词在英日语序下不通。
                string what =
                    !normalsOk && !tangentsOk ? LocLog.TangentSpaceFallbackNeither(mesh.name) :
                    !normalsOk                ? LocLog.TangentSpaceFallbackNoNormals(mesh.name) :
                                                LocLog.TangentSpaceFallbackNoTangents(mesh.name);
                Debug.LogWarning(
                    $"{LocLog.Prefix} {what}{LocLog.SentenceGap}{LocLog.TangentSpaceFallbackAdvice}",
                    mesh);
                return smoothNormals;
            }

            var result = new Vector3[vCount];
            for (int i = 0; i < vCount; i++)
                result[i] = OutlineSmoothNormalsCodec.ObjectToTangent(smoothNormals[i], normals[i], tangents[i]);
            return result;
        }

        // ═══════════════════════════════════════════════════════════════
        //  顶点色通道对（八面体编码 → 两个 8-bit 通道）
        // ═══════════════════════════════════════════════════════════════
        public static void WriteToVertexColor(Mesh mesh, Vector3[] smoothNormals,
            OutlineSmoothNormalsGeneratorWindow.VertexColorChannel channel =
            OutlineSmoothNormalsGeneratorWindow.VertexColorChannel.BA,
            NormalSpace space = NormalSpace.Tangent)
        {
            int vCount = mesh.vertexCount;
            smoothNormals = ResolveSpace(mesh, smoothNormals, space);

            var existingColors = mesh.colors32;
            var colors = new Color32[vCount];
            bool hasExisting = existingColors != null && existingColors.Length == vCount;

            for (int i = 0; i < vCount; i++)
            {
                var oct = OutlineSmoothNormalsCodec.OctEncode(smoothNormals[i]);
                byte x = OutlineSmoothNormalsCodec.PackUNorm(oct.x);
                byte y = OutlineSmoothNormalsCodec.PackUNorm(oct.y);

                // 未被选中的通道保留原值，不干扰其他效果使用的顶点色。
                byte r = hasExisting ? existingColors[i].r : (byte)128;
                byte g = hasExisting ? existingColors[i].g : (byte)128;
                byte b = hasExisting ? existingColors[i].b : (byte)128;
                byte a = hasExisting ? existingColors[i].a : (byte)128;

                switch (channel)
                {
                    case OutlineSmoothNormalsGeneratorWindow.VertexColorChannel.RG:
                        r = x; g = y;
                        break;
                    case OutlineSmoothNormalsGeneratorWindow.VertexColorChannel.GB:
                        g = x; b = y;
                        break;
                    default: // Ba
                        b = x; a = y;
                        break;
                }

                colors[i] = new Color32(r, g, b, a);
            }

            mesh.colors32 = colors;
        }

        // ═══════════════════════════════════════════════════════════════
        //  切线（tangent.xyz 直接存对象空间平滑法线，w 存描边强弱、默认 1）
        // ═══════════════════════════════════════════════════════════════
        // 注意：本模式会覆盖网格原始切线，法线贴图将失效 —— 这是该模式固有
        // 的代价，UI 已就此告警。但它换来的是「三个完整 float 分量」：无需
        // 压缩、无需重建、无符号歧义。
        //
        // 早期版本会把法线转换到切线空间再存，那既要求写入时读取 mesh.tangents
        // 作为基（导致第二次生成时读到的是自己上次写入的结果，静默损坏网格），
        // 又与解码侧重建的基不一致。由于编解码用的是同一组由顶点法线导出的
        // 正交基，该变换在数学上恒等于原向量本身 —— 纯属多余。直接存即可。
        //
        // 本模式【恒为对象空间】，故不接受 NormalSpace 参数：
        //   · 做不到 —— 把切线空间坐标存进切线，等于覆盖掉重建基所必需的切线本身。
        //     上面那段「静默损坏网格」说的正是这件事，与顶点色 / TEXCOORD 的切线
        //     空间存储不是一回事：后者的基来自另外两个通道，不被自己写坏。
        //   · 不需要 —— Unity 会把 tangent.xyz 当方向一起蒙皮，存进去的对象空间
        //     方向天然跟随骨骼动画，本就没有切线空间要解决的那个问题。
        public static void WriteToTangent(Mesh mesh, Vector3[] smoothNormals)
        {
            int vCount = mesh.vertexCount;
            var strength = ReadTangentStrength(mesh);   // 真实切线的 w 是 ±1，读出来就是满宽；来历不明的 w 由调用方先问用户
            var tangents = new Vector4[vCount];

            for (int i = 0; i < vCount; i++)
            {
                var n = smoothNormals[i].normalized;
                tangents[i] = new Vector4(n.x, n.y, n.z, strength[i]);
            }

            mesh.tangents = tangents;
        }

        // ═══════════════════════════════════════════════════════════════
        //  TEXCOORD 通道（八面体编码 → uv.xy 两个 float）
        // ═══════════════════════════════════════════════════════════════
        // 自 1.7.0 起写两分量而非三分量：每顶点省 4 字节，并与顶点色路径统一
        // 用同一套八面体编码。精度上没有实质代价 —— 两个 float32 的八面体往返
        // 角度误差约 5e-6°，直接存 xyz 是 5e-7°，同属浮点舍入噪声那一档；作为
        // 参照，顶点色的 8-bit 八面体是 0.34°，高 7 万倍却一直够用。
        //
        // ⚠ 1.6.x 及更早写入的三分量数据在 1.7.0 下【无法解码】，只能重新烘焙。原因见
        //   OutlineSmoothNormals.hlsl 头注释：两种格式在 GPU 侧逐位相同，
        //   着色器无从分辨，因此不存在任何自动兼容的余地。
        //
        // 不必先 normalized：OctEncode 内部按 L1 范数投影到八面体，对任意非零
        // 向量都成立，方向不受长度影响；解码侧 OctDecode 返回的已是单位向量。
        public static void WriteToUV(Mesh mesh, Vector3[] smoothNormals, int channel,
            NormalSpace space = NormalSpace.Tangent)
        {
            // Unity 网格支持 TEXCOORD0..7，共 8 个 UV 通道。
            channel = Mathf.Clamp(channel, 0, 7);
            int vCount = mesh.vertexCount;
            smoothNormals = ResolveSpace(mesh, smoothNormals, space);

            var strength = ReadUvStrength(mesh, channel);   // 必须在覆盖该通道之前读
            var uvData = new List<Vector2>(vCount);
            for (int i = 0; i < vCount; i++)
                uvData.Add(OutlineSmoothNormalsCodec.OctEncode(smoothNormals[i]));

            SetOctUv(mesh, channel, uvData, strength);
        }

        // ═══════════════════════════════════════════════════════════════
        //  描边强弱：[0,1]，1 = 材质设定的宽度，0 = 无描边
        // ═══════════════════════════════════════════════════════════════
        // 存放位置与 Shader 的 OSN_GetOutlineStrength 一一对应：
        //   切线存储    tangent.w
        //   UV 存储     同一通道的 z，存的是【1 - 强弱】。没画过的数据只有两分量，
        //               GPU 补 0 后恰好解出满宽
        //   顶点色      R / G / B / A 任一单通道
        // 方向存顶点色、又选「随法线」时没有地方可放，读出恒为 1，写入被忽略。

        /// <summary>
        /// 顶点色存储在原本没有顶点色的网格上会把未选通道填成 128。整个通道恒为 128
        /// 因此视为「从没画过」，按满宽处理 —— 否则刚选上强弱通道，描边就无故细一半。
        /// </summary>
        private const byte UnpaintedByte = 128;

        /// <summary>读出每个顶点的描边强弱。没有画过的一律为 1。</summary>
        public static float[] ReadStrength(Mesh mesh, StorageMode mode, int uvChannel, StrengthChannel source)
        {
            if (source != StrengthChannel.WithNormal)
            {
                var colors = mesh.colors32;
                if (colors.Length == 0 || IsStrengthUnpainted(mesh, source)) return FullStrength(mesh.vertexCount);

                var result = new float[colors.Length];
                for (int i = 0; i < colors.Length; i++)
                    result[i] = OutlineSmoothNormalsCodec.UnpackUNorm(colors[i][VcIndex(source)]);
                return result;
            }

            switch (mode)
            {
                case StorageMode.TangentSpace: return ReadTangentStrength(mesh);
                case StorageMode.UV:           return ReadUvStrength(mesh, uvChannel) ?? FullStrength(mesh.vertexCount);
                default:                       return FullStrength(mesh.vertexCount);
            }
        }

        /// <summary>
        /// 写入每个顶点的描边强弱，不改动方向。随法线存储时，该网格必须已经写过方向。
        /// </summary>
        public static void WriteStrength(Mesh mesh, float[] strength, StorageMode mode, int uvChannel,
                                         StrengthChannel source)
        {
            int vCount = mesh.vertexCount;

            if (source != StrengthChannel.WithNormal)
            {
                var colors = mesh.colors32;
                if (colors == null || colors.Length != vCount)
                {
                    // 白色与「没有顶点色」在 Shader 里读到的值一致，不影响其他效果。
                    colors = new Color32[vCount];
                    for (int i = 0; i < vCount; i++) colors[i] = new Color32(255, 255, 255, 255);
                }

                int  ch         = VcIndex(source);
                bool allUnpaint = vCount > 0;
                for (int i = 0; i < vCount; i++)
                {
                    byte b = OutlineSmoothNormalsCodec.PackUNorm(strength[i]);
                    colors[i][ch] = b;
                    allUnpaint &= b == UnpaintedByte;
                }
                // 整个网格恰好都是半宽时，错开一档，免得读回来被当成「从没画过」。
                if (allUnpaint)
                    for (int i = 0; i < vCount; i++) colors[i][ch] = UnpaintedByte - 1;

                mesh.colors32 = colors;
                return;
            }

            if (mode == StorageMode.TangentSpace)
            {
                var tangents = mesh.tangents;
                if (tangents == null || tangents.Length != vCount) return;
                for (int i = 0; i < vCount; i++) tangents[i].w = Mathf.Clamp01(strength[i]);
                mesh.tangents = tangents;
            }
            else if (mode == StorageMode.UV)
            {
                if (!HasOctUv(mesh, uvChannel)) return;
                var oct = new List<Vector2>();
                mesh.GetUVs(uvChannel, oct);
                SetOctUv(mesh, uvChannel, oct, strength);
            }
        }

        public static float[] FullStrength(int count)
        {
            var result = new float[count];
            for (int i = 0; i < count; i++) result[i] = 1f;
            return result;
        }

        /// <summary>
        /// 某个顶点色通道若全网格取值相同，返回该值；有变化返回 -1。没有顶点色时返回
        /// 255：GPU 对缺失的顶点色读到白色，也就是满宽。
        /// </summary>
        private static int StrengthChannelConstant(Mesh mesh, StrengthChannel source)
        {
            var colors = mesh.colors32;
            if (colors == null || colors.Length == 0) return 255;
            int ch = VcIndex(source);
            for (int i = 1; i < colors.Length; i++)
                if (colors[i][ch] != colors[0][ch]) return -1;
            return colors[0][ch];
        }

        public static bool IsStrengthUnpainted(Mesh mesh, StrengthChannel source)
            => StrengthChannelConstant(mesh, source) == UnpaintedByte;

        /// <summary>
        /// 强弱的存放位置里是否已有会让描边变细的数据。可能是画好的强弱，也可能是别的工具
        /// 写的 AO / 遮罩 / w 为 0 的切线等，数据上分辨不出，只能问用户。
        /// </summary>
        public static bool HasStrengthData(Mesh mesh, StorageMode mode, int uvChannel, StrengthChannel source)
        {
            foreach (float s in ReadStrength(mesh, mode, uvChannel, source))
                if (s < 1f) return true;
            return false;
        }

        // ═══════════════════════════════════════════════════════════════
        //  描边深度偏移：[0,1]，0 = 不偏移，1 = 推到材质设定的最大距离
        // ═══════════════════════════════════════════════════════════════
        // 只存顶点色单通道，存的是【1 - 偏移】，与 Shader 的 OSN_GetOutlineDepthOffset 对应。
        // 这样「白色 = 默认」与强弱一致，两者可以共用同一套读写与「没画过」的判断。

        public static float[] ReadDepth(Mesh mesh, DepthChannel source)
            => source == DepthChannel.Off
                ? new float[mesh.vertexCount]
                : Invert(ReadStrength(mesh, StorageMode.VertexColor, 0, SameChannel(source)));

        public static void WriteDepth(Mesh mesh, float[] depth, DepthChannel source)
        {
            if (source != DepthChannel.Off)
                WriteStrength(mesh, Invert(depth), StorageMode.VertexColor, 0, SameChannel(source));
        }

        /// <summary>该通道是否从没画过深度偏移（见 <see cref="UnpaintedByte"/>）。</summary>
        public static bool IsDepthUnpainted(Mesh mesh, DepthChannel source)
            => source != DepthChannel.Off && IsStrengthUnpainted(mesh, SameChannel(source));

        /// <summary>该通道里是否已有会推动描边的数据，来历只能问用户。</summary>
        public static bool HasDepthData(Mesh mesh, DepthChannel source)
            => source != DepthChannel.Off && HasStrengthData(mesh, StorageMode.VertexColor, 0, SameChannel(source));

        /// <summary>两个枚举的 R–A 取值相同。</summary>
        private static StrengthChannel SameChannel(DepthChannel source) => (StrengthChannel)(int)source;

        private static float[] Invert(float[] values) => System.Array.ConvertAll(values, v => 1f - v);

        /// <summary>该 TEXCOORD 通道能否按八面体方向解码（两分量，或带强弱的三分量）。</summary>
        public static bool HasOctUv(Mesh mesh, int channel)
        {
            int dim = UvDimension(mesh, channel);
            if (dim != 3) return dim == 2;
            InspectThreeComponentUv(mesh, channel, out _, out bool withStrength);
            return withStrength;
        }

        /// <summary>
        /// 区分两种三分量数据：1.6.x 及更早的单位方向（无法解码），与带强弱的八面体。
        ///
        /// 八面体的 xy 与 1 - 强弱 都落在 [0,1]，而单位方向必有负分量 —— 除非整个网格朝向
        /// 同一卦限（如单张平面），那种情况与八面体数值上可能完全相同，按八面体处理：误报
        /// 只是少一句「可能是旧版」的提示，反过来则会把画好的强弱当旧数据丢掉。
        /// 与旧判据一样，这只是强信号而非判定。
        /// </summary>
        public static void InspectThreeComponentUv(Mesh mesh, int channel, out bool legacy, out bool withStrength)
        {
            var data = new List<Vector3>();
            mesh.GetUVs(channel, data);

            const float eps = 1e-3f;   // 顶点压缩成 fp16 后会略微越界
            int inRange = 0, unitLike = 0;
            foreach (var v in data)
            {
                if (v.x >= -eps && v.y >= -eps && v.z >= -eps &&
                    v.x <= 1f + eps && v.y <= 1f + eps && v.z <= 1f + eps) inRange++;
                if (Mathf.Abs(v.sqrMagnitude - 1f) < 0.05f) unitLike++;
            }

            withStrength = data.Count > 0 && inRange == data.Count;
            legacy       = !withStrength && unitLike > data.Count * 0.9f;
        }

        private static float[] ReadTangentStrength(Mesh mesh)
        {
            var result   = FullStrength(mesh.vertexCount);
            var tangents = mesh.tangents;
            if (tangents == null || tangents.Length != result.Length) return result;

            for (int i = 0; i < result.Length; i++)
            {
                // 零切线（退化三角或未初始化）的 w 没有意义，不能当成「宽度为 0」。
                var t = tangents[i];
                if (t.x * t.x + t.y * t.y + t.z * t.z > 1e-8f)
                    result[i] = Mathf.Clamp01(Mathf.Abs(t.w));   // 取绝对值，与 Shader 一致
            }
            return result;
        }

        /// <summary>读 UV 通道里的强弱；该通道没带强弱时返回 null。</summary>
        private static float[] ReadUvStrength(Mesh mesh, int channel)
        {
            if (UvDimension(mesh, channel) != 3 || !HasOctUv(mesh, channel)) return null;
            var data = new List<Vector3>();
            mesh.GetUVs(channel, data);
            var result = new float[data.Count];
            for (int i = 0; i < result.Length; i++) result[i] = Mathf.Clamp01(1f - data[i].z);
            return result;
        }

        /// <summary>写八面体坐标；全为满宽时只写两分量，不为没用到的强弱多占顶点内存。</summary>
        private static void SetOctUv(Mesh mesh, int channel, List<Vector2> oct, float[] strength)
        {
            bool needed = false;
            if (strength != null)
                foreach (float s in strength)
                    if (s < 1f) { needed = true; break; }

            if (!needed)
            {
                mesh.SetUVs(channel, oct);
                return;
            }

            var data = new List<Vector3>(oct.Count);
            for (int i = 0; i < oct.Count; i++)
                data.Add(new Vector3(oct[i].x, oct[i].y, 1f - Mathf.Clamp01(strength[i])));
            mesh.SetUVs(channel, data);
        }

        private static int UvDimension(Mesh mesh, int channel)
            => mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord0 + channel);

        /// <summary>强弱通道 → Color32 的分量下标（R = 0 … A = 3）。</summary>
        private static int VcIndex(StrengthChannel source) => (int)source - (int)StrengthChannel.R;
    }
}
