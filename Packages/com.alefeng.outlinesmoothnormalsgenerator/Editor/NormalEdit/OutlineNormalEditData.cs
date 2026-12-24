using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 法线编辑的可撤销状态：每个【点】的方向、强弱、深度偏移与选中标记。
    ///
    /// 「点」是按合并容差归并后的位置，不是顶点 —— 硬边角上的多个顶点永远作为一个点
    /// 一起选、一起改，描边才不会在那里断开。
    ///
    /// 单独做成 ScriptableObject，是因为 Undo 不可靠地跟踪网格顶点数据，却能完整记录
    /// ScriptableObject 的序列化字段：只记录这里，再由舞台重新编码进临时网格。
    /// </summary>
    internal sealed class OutlineNormalEditData : ScriptableObject
    {
        /// <summary>单位方向，网格的对象空间。</summary>
        public Vector3[] Directions;

        /// <summary>描边强弱 [0,1]。</summary>
        public float[] Strength;

        /// <summary>
        /// 强弱画到遮罩贴图而不是网格。放在这里，撤销才能连同 <see cref="Strength"/> 一起退回切换之前。
        /// </summary>
        public bool ToMask;

        /// <summary>画到哪张贴图。选了画到贴图、但还没指定时为 null。</summary>
        public Texture2D Mask;

        /// <summary>描边深度偏移 [0,1]，0 = 不偏移。</summary>
        public float[] Depth;

        public bool[] Selected;
    }
}
