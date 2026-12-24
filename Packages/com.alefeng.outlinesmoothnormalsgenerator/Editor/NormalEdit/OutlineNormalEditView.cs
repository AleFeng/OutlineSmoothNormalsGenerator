using UnityEngine;
using UnityEngine.Rendering;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>法线编辑舞台里的线段与点。</summary>
    internal sealed class OutlineNormalEditView
    {
        private static readonly Color LineColor     = new Color(0.2f, 1f, 0.4f);
        private static readonly Color PointColor    = new Color(0.1f, 0.45f, 0.2f);
        private static readonly Color SelectedColor = new Color(1f, 0.6f, 0.1f);
        private static readonly Color MirroredColor = new Color(0.35f, 0.75f, 1f);

        /// <summary>超过这个数量就只画选中的点：逐点绘制很慢，而且此时密得连成一片。</summary>
        private const int MaxPoints = 20000;

        private readonly OutlineNormalEditStage _stage;
        private readonly Material _material;
        private Mesh _lines;
        private bool _dirty = true;

        private bool  _showNormals = true;
        private float _normalLength;
        private bool  _xRay;

        public bool ShowNormals { get => _showNormals; set => _showNormals = value; }

        public float NormalLength
        {
            get => _normalLength;
            set { if (_normalLength != value) { _normalLength = value; _dirty = true; } }
        }

        /// <summary>透视：被模型挡住的点也显示、也能选。</summary>
        public bool XRay { get => _xRay; set => _xRay = value; }

        /// <summary>法线长度滑杆的上限，随模型大小而定。</summary>
        public float MaxNormalLength { get; }

        public OutlineNormalEditView(OutlineNormalEditStage stage)
        {
            _stage          = stage;
            float size      = Mathf.Max(stage.Bounds.size.magnitude, 1e-4f);
            MaxNormalLength = size * 0.2f;
            _normalLength   = size * 0.03f;

            _material = CreateColoredMaterial();
        }

        /// <summary>按顶点色绘制的半透明材质，Unity 内置，与渲染管线无关。</summary>
        internal static Material CreateColoredMaterial()
        {
            var material = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_Cull", (int)CullMode.Off);
            material.SetInt("_ZWrite", 0);
            return material;
        }

        public void Dispose()
        {
            if (_lines)    Object.DestroyImmediate(_lines);
            if (_material) Object.DestroyImmediate(_material);
        }

        /// <summary>数据变了，下次绘制前重建线段。</summary>
        public void Invalidate() => _dirty = true;

        public void Draw()
        {
            if (!_showNormals || Event.current.type != EventType.Repaint) return;
            if (_dirty) RebuildLines();

            _material.SetInt("_ZTest", (int)(_xRay ? CompareFunction.Always : CompareFunction.LessEqual));
            _material.SetPass(0);
            Graphics.DrawMeshNow(_lines, Matrix4x4.identity);
            if (_stage.Tool.Mode == OutlineEditMode.Direction) DrawPoints();   // 画刷模式看热力图，密集的点只会挡住它
        }

        /// <summary>线段长度 = 法线长度 × 强弱，强弱为 0 时只剩一个点。</summary>
        private void RebuildLines()
        {
            _dirty = false;
            int count = _stage.PointCount;
            if (!_lines)
            {
                _lines = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
                _lines.MarkDynamic();
                _lines.vertices = new Vector3[count * 2];
                var indices = new int[count * 2];
                for (int i = 0; i < indices.Length; i++) indices[i] = i;
                _lines.SetIndices(indices, MeshTopology.Lines, 0, false);
            }

            var data     = _stage.Data;
            var vertices = new Vector3[count * 2];
            var colors   = new Color32[count * 2];
            for (int p = 0; p < count; p++)
            {
                Vector3 from = _stage.Positions[p];
                vertices[p * 2]     = from;
                vertices[p * 2 + 1] = from + _stage.Rotation * data.Directions[p] * (_normalLength * data.Strength[p]);
                colors[p * 2] = colors[p * 2 + 1] = InfluenceColor(p, LineColor);
            }
            _lines.vertices = vertices;
            _lines.colors32 = colors;
        }

        /// <summary>受影响越多越接近选中色；只因对称才受影响的点用另一种颜色。</summary>
        private Color InfluenceColor(int point, Color idle)
            => Color.Lerp(idle, _stage.Tool.IsMirroredOnly(point) ? MirroredColor : SelectedColor, _stage.Tool.Influence(point));

        /// <summary>每个点画一个朝向相机的小方块，屏幕上大小固定。</summary>
        private void DrawPoints()
        {
            var cam = Camera.current;
            if (!cam) return;

            Vector3 right = cam.transform.right, up = cam.transform.up, eye = cam.transform.position;
            // 屏幕上约 2.5 像素的半边长，换算成「单位距离处的世界长度」。
            float perUnit = cam.orthographic
                ? cam.orthographicSize * 2f / cam.pixelHeight * 2.5f
                : Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f / cam.pixelHeight * 2.5f;

            bool selectedOnly = _stage.PointCount > MaxPoints;
            GL.Begin(GL.QUADS);
            for (int p = 0; p < _stage.PointCount; p++)
            {
                bool affected = _stage.Tool.Influence(p) > 0f;
                if (selectedOnly && !affected) continue;
                Vector3 toEye    = eye - _stage.Positions[p];
                float   distance = toEye.magnitude;
                bool    selected = _stage.Data.Selected[p];
                float   half     = (cam.orthographic ? perUnit : perUnit * distance) * (selected ? 1.6f : 1f);

                // 略微拉向相机，免得半个方块陷进表面。
                Vector3 center = _stage.Positions[p] + toEye * (half * 1.5f / Mathf.Max(distance, 1e-6f));
                GL.Color(affected ? InfluenceColor(p, PointColor) : PointColor);
                GL.Vertex(center + (-right - up) * half);
                GL.Vertex(center + (-right + up) * half);
                GL.Vertex(center + ( right + up) * half);
                GL.Vertex(center + ( right - up) * half);
            }
            GL.End();
        }
    }
}
