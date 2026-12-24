using System;
using UnityEngine;
using DepthChannel = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.DepthChannel;
using NormalSpace = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.NormalSpace;
using StorageMode = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.StorageMode;
using StrengthChannel = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.StrengthChannel;
using VertexColorChannel = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.VertexColorChannel;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 平滑法线、描边强弱、深度偏移写到哪、怎么写。数据本身看不出这些，所以要跟着数据一起记。
    /// 字段会写进编辑文件（<see cref="OutlineEditFile"/>），改名或重排枚举会让旧文件读错。
    /// </summary>
    [Serializable]
    internal struct OutlineBakeConfig
    {
        public StorageMode Mode;
        public VertexColorChannel VcChannel;
        public int UvChannel;
        public NormalSpace Space;
        public StrengthChannel Strength;
        public DepthChannel Depth;
        public float MergeTolerance;

        /// <summary>方向的存储位置，如 BA / Tangent / UV1。</summary>
        public string DirectionKey => Mode switch
        {
            StorageMode.VertexColor  => VcChannel.ToString(),
            StorageMode.TangentSpace => "Tangent",
            _                        => $"UV{UvChannel}",
        };

        /// <summary>换成 <paramref name="key"/> 所指的方向存储位置，其余设置不变。</summary>
        public OutlineBakeConfig WithDirectionKey(string key)
        {
            var config = this;
            if (Enum.TryParse(key, out VertexColorChannel pair))
            {
                config.Mode      = StorageMode.VertexColor;
                config.VcChannel = pair;
            }
            else if (key == "Tangent") config.Mode = StorageMode.TangentSpace;
            else if (key.StartsWith("UV") && int.TryParse(key.Substring(2), out int channel))
            {
                config.Mode      = StorageMode.UV;
                config.UvChannel = channel;
            }
            return config;
        }

        /// <summary>解出每个顶点的平滑法线（对象空间），没有可解的数据时返回 null。</summary>
        public Vector3[] Decode(Mesh mesh)
            => OutlineSmoothNormalsGeneratorWindow.DecodeSmoothNormals(mesh, mesh, Mode, VcChannel, UvChannel, Space);

        public void WriteDirections(Mesh mesh, Vector3[] directions)
            => StorageWriter.Write(mesh, directions, Mode, VcChannel, UvChannel, Space);

        public float[] ReadStrength(Mesh mesh) => StorageWriter.ReadStrength(mesh, Mode, UvChannel, Strength);

        public void WriteStrength(Mesh mesh, float[] strength)
            => StorageWriter.WriteStrength(mesh, strength, Mode, UvChannel, Strength);

        public float[] ReadDepth(Mesh mesh) => StorageWriter.ReadDepth(mesh, Depth);

        public void WriteDepth(Mesh mesh, float[] depth) => StorageWriter.WriteDepth(mesh, depth, Depth);
    }
}
