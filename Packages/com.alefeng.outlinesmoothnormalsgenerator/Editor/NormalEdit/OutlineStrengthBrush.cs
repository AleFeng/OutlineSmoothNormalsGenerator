using UnityEditor;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 画强弱或深度偏移（取决于当前模式）：左键涂向目标值，Shift 平滑，Ctrl 恢复默认，[ ] 调大小。
    /// </summary>
    internal sealed class OutlineStrengthBrush
    {
        private static readonly int ControlHint = "OutlineStrengthBrush".GetHashCode();

        private readonly OutlineNormalEditStage _stage;
        private float _radius;
        private Vector2? _mouse;   // 光圈位置；鼠标离开窗口后为空
        private bool _strokeRecorded;

        // 两种数据各记各的目标值，切换模式时不必反复调。默认值都是「让描边消失」的那一端。
        private float _strengthTarget = 0f, _depthTarget = 1f;

        public float Target
        {
            get => PaintsDepth ? _depthTarget : _strengthTarget;
            set { if (PaintsDepth) _depthTarget = value; else _strengthTarget = value; }
        }

        /// <summary>没画过时的值：强弱是满宽，深度是不偏移。</summary>
        private float Neutral => PaintsDepth ? 0f : 1f;
        private bool  PaintsDepth => _stage.Tool.Mode == OutlineEditMode.Depth;

        public float Amount   = 0.5f;
        public float Hardness = 0.5f;

        public float Radius { get => _radius; set => _radius = Mathf.Clamp(value, MaxRadius * 0.005f, MaxRadius); }
        public float MaxRadius { get; }

        public OutlineStrengthBrush(OutlineNormalEditStage stage)
        {
            _stage    = stage;
            MaxRadius = Mathf.Max(stage.Bounds.size.magnitude * 0.5f, 1e-4f);
            Radius    = MaxRadius * 0.15f;
        }

        public void OnSceneGUI()
        {
            var e  = Event.current;
            if (e.type == EventType.MouseLeaveWindow) _mouse = null;
            else if (e.isMouse)                       _mouse = e.mousePosition;

            int id = GUIUtility.GetControlID(ControlHint, FocusType.Passive);
            switch (e.GetTypeForControl(id))
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(id);
                    break;

                case EventType.MouseMove:
                    SceneView.RepaintAll();   // 光圈跟着鼠标走
                    break;

                case EventType.MouseDown:
                    if (e.button != 0 || e.alt || Tools.viewToolActive || HandleUtility.nearestControl != id) break;
                    GUIUtility.hotControl = id;
                    _strokeRecorded = false;
                    Dab(e);
                    e.Use();
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id) break;
                    Dab(e);
                    e.Use();
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;

                case EventType.KeyDown when e.keyCode == KeyCode.LeftBracket || e.keyCode == KeyCode.RightBracket:
                    Radius *= e.keyCode == KeyCode.LeftBracket ? 1f / 1.15f : 1.15f;
                    SceneView.RepaintAll();
                    e.Use();
                    break;

                case EventType.Repaint:
                    DrawCursor(e);
                    break;
            }
        }

        // shortcut: 每个鼠标事件落一笔、笔触之间不补间，甩得很快时会出现间隔；有人反馈再按间距补点。
        private void Dab(Event e)
        {
            if (!_stage.Raycast(e.mousePosition, out var hit)) return;

            // 一次按下到松开算一步；碰到模型才记，点空白处不留空撤销。
            if (!_strokeRecorded) _stage.RecordUndo(LocNormalEdit.UndoPaint);
            _strokeRecorded = true;

            var values  = _stage.Tool.Painted;
            var weights = OutlineNormalOps.BrushWeights(_stage.Positions, hit.point, _radius, Hardness);
            if (!_stage.View.XRay) MaskBackFacing(weights);
            weights = _stage.Tool.Mirror?.Union(weights) ?? weights;

            if (e.shift)
                OutlineNormalOps.SmoothValues(values, weights, _stage.Neighbors, Amount);
            else
                OutlineNormalOps.PaintValues(values, weights, EditorGUI.actionKey ? Neutral : Target, Amount);
            _stage.DataChanged();
        }

        /// <summary>
        /// 明显背对相机的点不涂：薄片的另一面离笔刷很近，会被一起刷掉而看不出来。
        /// 轮廓边上略微朝后的点仍要涂 —— 眼前看到的描边正是由它们撑起来的。
        /// </summary>
        private void MaskBackFacing(float[] weights)
        {
            var cam = Camera.current.transform;
            for (int p = 0; p < weights.Length; p++)
            {
                if (weights[p] <= 0f) continue;
                var toEye = Camera.current.orthographic ? -cam.forward : cam.position - _stage.Positions[p];
                if (Vector3.Dot(_stage.Rotation * _stage.CalculatedDirections[p], toEye.normalized) < -0.5f) weights[p] = 0f;
            }
        }

        private void DrawCursor(Event e)
        {
            if (!_mouse.HasValue || !_stage.Raycast(_mouse.Value, out var hit)) return;
            Handles.color = e.shift ? OutlineEditorStyles.Accent : EditorGUI.actionKey ? OutlineEditorStyles.Success : Color.white;
            Handles.DrawWireDisc(hit.point, hit.normal, _radius, 2f);
            Handles.DrawWireDisc(hit.point, hit.normal, _radius * Hardness);
            if (_stage.Tool.Mirror is OutlineMirror mirror)
                Handles.DrawWireDisc(mirror.ReflectPoint(hit.point), mirror.Reflect(hit.normal), _radius);
        }
    }
}
