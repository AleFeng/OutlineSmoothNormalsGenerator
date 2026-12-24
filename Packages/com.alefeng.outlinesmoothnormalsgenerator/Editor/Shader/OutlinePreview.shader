Shader "OutlineSmoothNormalsGenerator/OutlinePreview"
{
    // ═══════════════════════════════════════════════════════════════════
    //  编辑器内嵌预览专用，请勿用于生产。
    //
    //  解码与外扩数学一律来自 ../../Shader/OutlineSmoothNormals.hlsl，
    //  与生产 Outline.shader 共用同一份代码 —— 这正是「预览和实际效果
    //  不一致」不再可能发生的原因。本文件不得另写一套数学。
    //
    //  与生产版的唯一区别：这里用 float uniform 做运行时分支，而不是
    //  shader 关键字，因为预览面板需要实时切换存储模式。
    // ═══════════════════════════════════════════════════════════════════
    Properties
    {
        _OutlineColor   ("Outline Color",   Color)   = (0, 0, 0, 1)
        _OutlineWidth   ("Outline Width",   Float)   = 0.02
        // 0 = 屏幕空间（等宽）, 1 = 世界空间（世界单位偏移）
        _OutlineWidthMode ("Outline Width Mode", Float) = 0
        // 0 = VertexColor, 1 = TangentSpace, 2 = UV
        _StorageMode    ("Storage Mode",    Float)   = 0
        // UV channel index (0-7) —— 与 mesh.SetUVs 的索引一致
        _UVChannel      ("UV Channel",      Float)   = 1
        // Vertex color channel pair: 0=RG, 1=GB, 2=BA
        _VCChannel      ("VC Channel",      Float)   = 2
        // 0 = 对象空间, 1 = 切线空间（与「存进哪个通道」正交）
        // 默认值与工具窗口一致；实际取值每帧由 UpdatePreviewOutlineMat 驱动。
        _NormalSpace    ("Normal Space",    Float)   = 1
        // 描边强弱来源，取值与生产 Shader 的同名属性一致
        _OutlineStrengthSrc ("Outline Strength Source", Float) = 0
        // 深度偏移来源与最大距离，同上
        _OutlineDepthSrc    ("Outline Depth Source", Float) = 0
        _OutlineDepthOffset ("Outline Depth Offset", Float) = 0.1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" }

        // ── Outline Pass ─────────────────────────────────────────────
        // Cull Front：只渲染背面。翻转面外扩要求剔除正面，让背面围绕
        // 模型边缘露出，形成描边。
        //
        // 刻意不写 LightMode 标签：Built-in 下按默认 Pass 绘制；URP 下
        // 被视作 SRPDefaultUnlit 同样会绘制。预览因此不依赖具体管线。
        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #define OSN_OUTLINE_DEPTH_OFFSET
            #include "../../Shader/OutlineSmoothNormals.hlsl"

            float4 _OutlineColor;
            float  _OutlineWidth;
            float  _OutlineWidthMode;
            float  _StorageMode;
            float  _UVChannel;
            float  _VCChannel;
            float  _NormalSpace;
            float  _OutlineStrengthSrc;
            float  _OutlineDepthSrc;
            float  _OutlineDepthOffset;

            struct appdata
            {
                float4 vertex   : POSITION;
                float3 normal   : NORMAL;
                float4 tangent  : TANGENT;
                float4 color    : COLOR;
                float4 uv0      : TEXCOORD0;
                float4 uv1      : TEXCOORD1;
                float4 uv2      : TEXCOORD2;
                float4 uv3      : TEXCOORD3;
                float4 uv4      : TEXCOORD4;
                float4 uv5      : TEXCOORD5;
                float4 uv6      : TEXCOORD6;
                float4 uv7      : TEXCOORD7;
            };

            struct v2f
            {
                float4 pos  : SV_POSITION;
                UNITY_FOG_COORDS(0)
                float strength : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;

                // 本文件的 _StorageMode（0=顶点色 / 1=切线 / 2=UV）与生产 Shader 的
                // _SmoothNormalSrc 不是一套编号，先换算过去，之后全部走共享函数。
                // 生产编号里 6 是顶点法线对照，故 TEXCOORD4 起要多跳一位。
                int mode = (int)round(_StorageMode);
                int ch   = (int)round(_UVChannel);
                if (mode == 2) mode = ch < 4 ? ch + 2 : ch + 3;

                float3 smoothNormalOS = OSN_GetSmoothNormalOS(
                    mode, _NormalSpace, v.color, v.tangent,
                    v.uv0.xyz, v.uv1.xyz, v.uv2.xyz, v.uv3.xyz,
                    v.uv4.xyz, v.uv5.xyz, v.uv6.xyz, v.uv7.xyz,
                    v.normal, _VCChannel);

                // 预览不支持遮罩贴图（工具不知道材质上用的是哪张），按满宽处理。
                float strength = OSN_GetOutlineStrength(
                    _OutlineStrengthSrc, mode, v.color, v.tangent,
                    v.uv0.xyz, v.uv1.xyz, v.uv2.xyz, v.uv3.xyz,
                    v.uv4.xyz, v.uv5.xyz, v.uv6.xyz, v.uv7.xyz,
                    1.0);

                // 逆转置变换，正确处理非均匀缩放。
                float3 normalWS = UnityObjectToWorldNormal(smoothNormalOS);
                float4 clipPos  = UnityObjectToClipPos(v.vertex);

                o.pos = OSN_ApplyOutlineOffset(clipPos, normalWS, _OutlineWidth * strength, _OutlineWidthMode);
                o.pos = OSN_ApplyOutlineDepthOffset(
                    o.pos, OSN_GetOutlineDepthOffset(_OutlineDepthSrc, v.color) * _OutlineDepthOffset);
                o.strength = strength;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                OSN_ClipZeroStrength(i.strength);
                fixed4 col = _OutlineColor;
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }

    FallBack "Diffuse"
}
