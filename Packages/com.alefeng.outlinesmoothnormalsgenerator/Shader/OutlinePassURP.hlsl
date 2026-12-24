#ifndef OUTLINE_PASS_URP_INCLUDED
#define OUTLINE_PASS_URP_INCLUDED

// ═══════════════════════════════════════════════════════════════════════
//  OutlinePassURP.hlsl —— 描边 OUTLINE Pass 模板（Universal RP）
//
//  把背面外扩描边接进你自己的 URP Shader，整个过程就是下面这一段。
//  实际逻辑在 OutlinePassCommon.hlsl，本文件只负责把管线相关的宏指向 URP。
//
//  ── 用法 ──────────────────────────────────────────────────────────────
//  1) 在 Properties 里加上这 6 个属性（ShaderLab 不支持宏，只能复制）：
//
//        [Header(Outline)]
//        _OutlineColor   ("Outline Color", Color) = (0,0,0,1)
//        [PowerSlider(3.0)]
//        _OutlineWidth   ("Outline Width", Range(0, 0.1)) = 0.015
//        [Enum(Screen Space, 0, World Space, 1)]
//        _OutlineWidthMode ("Outline Width Mode", Float) = 0
//        _SmoothNormalSrc ("Smooth Normal Source", Float) = 0
//        [Enum(RG, 0, GB, 1, BA, 2)]
//        _VCChannel      ("Vertex Color Channel", Float) = 2
//        [Enum(Object Space, 0, Tangent Space, 1)]
//        _SmoothNormalSpace ("Smooth Normal Space", Float) = 1
//
//     _SmoothNormalSrc 有 11 档、超过 [KeywordEnum] 上限，故不写 [Enum]。
//     想要下拉菜单就把材质的 CustomEditor 设为本包的 OutlineShaderGUI：
//        CustomEditor "OutlineSmoothNormalsGenerator.OutlineShaderGUI"
//
//  2) 新增一个 Pass —— 整段复制即可：
//
//        Pass
//        {
//            Name "OUTLINE"
//            Tags { "LightMode" = "SRPDefaultUnlit" }
//
//            Cull Front          // 只画背面，露出的边缘即描边
//            ZWrite On
//            ZTest LEqual
//
//            HLSLPROGRAM
//            #pragma vertex   OSN_OutlineVert
//            #pragma fragment OSN_OutlineFrag
//
//            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
//            #include "Packages/com.alefeng.outlinesmoothnormalsgenerator/Shader/OutlineSmoothNormals.hlsl"
//
//            CBUFFER_START(UnityPerMaterial)
//                // ↓↓ 你自己的材质属性，必须与其他 Pass 的 CBUFFER 完全一致
//                float4 _BaseColor;
//                float4 _BaseMap_ST;
//                // ↑↑
//                OSN_OUTLINE_MATERIAL_FIELDS
//            CBUFFER_END
//
//            #include "Packages/com.alefeng.outlinesmoothnormalsgenerator/Shader/OutlinePassURP.hlsl"
//            ENDHLSL
//        }
//
//  3) 可选：启用逐顶点的描边强弱（可把局部描边刷细、刷到 0）。
//     在 include OutlineSmoothNormals.hlsl【之前】加一行，用到 OSN_OUTLINE_MATERIAL_FIELDS 的【每个 Pass】都要写：
//
//        #define OSN_OUTLINE_STRENGTH
//
//     并在 Properties 里再加两个属性：
//
//        [Enum(With Normal, 0, Vertex Color R, 1, Vertex Color G, 2, Vertex Color B, 3, Vertex Color A, 4, Width Mask, 5)]
//        _OutlineStrengthSrc ("Outline Strength Source", Float) = 0
//        [NoScaleOffset]
//        _OutlineWidthMask ("Outline Width Mask", 2D) = "white" {}
//
//  4) 可选：启用逐顶点的深度偏移（隐藏内部线、保留外轮廓）。
//     位置与上一步相同，用到 OSN_OUTLINE_MATERIAL_FIELDS 的【每个 Pass】都要写：
//
//        #define OSN_OUTLINE_DEPTH_OFFSET
//
//     并在 Properties 里再加两个属性（最大距离是世界单位）：
//
//        [Enum(Off, 0, Vertex Color R, 1, Vertex Color G, 2, Vertex Color B, 3, Vertex Color A, 4)]
//        _OutlineDepthSrc ("Outline Depth Source", Float) = 0
//        _OutlineDepthOffset ("Outline Depth Offset", Range(0, 1)) = 0.1
//
//  ⚠ include 顺序不能变：OutlineSmoothNormals.hlsl 要在 CBUFFER 之前
//    （CBUFFER 用到了它里面的宏），OutlinePassURP.hlsl 要在 CBUFFER 之后
//    （模板里的顶点着色器要用到这些 uniform）。顺序错了就是编译错误。
//
//  ⚠ SRP Batcher：CBUFFER 名必须是 UnityPerMaterial，且【所有 Pass 的字段
//    列表完全一致】—— 包括你的主 Pass。少写或顺序不同都会让 batcher 静默
//    失效：不报错、只掉性能。所以描边属性要用宏拼进那唯一的一份，而不是
//    单独开一个 CBUFFER。
//
//  ⚠ LightMode 用 SRPDefaultUnlit，这样描边 Pass 会被 URP 自动渲染，无需
//    额外的 Renderer Feature。
// ═══════════════════════════════════════════════════════════════════════

// URP 的逆转置法线变换与裁剪空间变换（来自已 include 的 Core.hlsl）。
#define OSN_OBJECT_TO_WORLD_NORMAL(n) TransformObjectToWorldNormal(n)
#define OSN_OBJECT_TO_CLIP(p)         TransformObjectToHClip(p)

// 顶点阶段没有导数，必须显式指定 mip。
#define OSN_DECLARE_WIDTH_MASK        TEXTURE2D(_OutlineWidthMask); SAMPLER(sampler_OutlineWidthMask);
#ifdef SHADER_API_GLES
    // OpenGL ES 2.0（仅 Unity 2022.3 还支持）下 URP 的这个采样宏不能用于顶点阶段，按满宽处理。
    #define OSN_SAMPLE_WIDTH_MASK(uv) 1.0
#else
    #define OSN_SAMPLE_WIDTH_MASK(uv) SAMPLE_TEXTURE2D_LOD(_OutlineWidthMask, sampler_OutlineWidthMask, uv, 0).r
#endif

#include "OutlinePassCommon.hlsl"

#endif // OUTLINE_PASS_URP_INCLUDED
