using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>正在编辑哪一种数据。</summary>
    internal enum OutlineEditMode { Direction, Strength, Depth }

    /// <summary>
    /// 法线编辑的交互：选择、旋转手柄、目标点、快捷键，以及面板按钮背后的各项操作。
    /// 键位沿用 Unity 自己的习惯。
    /// </summary>
    internal sealed class OutlineNormalEditTool
    {
        private const float ClickRadius   = 12f;   // 单击选点的命中半径（像素）
        private const float DragThreshold = 5f;    // 超过这个距离才算拖框

        private static readonly int ControlHint = "OutlineNormalEditTool".GetHashCode();

        private readonly OutlineNormalEditStage _stage;
        // 旋转手柄：拖动期间始终从起始方向重算，不逐帧累积误差。
        private bool _rotating;
        private Quaternion _handleRotation = Quaternion.identity;
        private Quaternion _dragStart;
        private Vector3[] _directionsAtDragStart;

        private Vector2 _mouseDown, _mouseDrag;
        private bool _boxSelecting;

        private bool _aimEnabled;
        private Vector3 _aimTarget;
        private Vector3? _clipboard;

        private OutlineNormalEditData Data => _stage.Data;

        public OutlineNormalEditTool(OutlineNormalEditStage stage)
        {
            _stage     = stage;
            _aimTarget = stage.Bounds.center;
            MaxFalloffRadius = Mathf.Max(stage.Bounds.size.magnitude * 0.5f, 1e-4f);
            _falloffRadius   = MaxFalloffRadius * 0.2f;
            Brush      = new OutlineStrengthBrush(stage);
        }

        public OutlineStrengthBrush Brush { get; }

        private OutlineEditMode _mode;

        public OutlineEditMode Mode
        {
            get => _mode;
            set
            {
                _mode              = value;
                _stage.ShowHeatmap = CanPaint;
                SceneView.RepaintAll();
            }
        }

        /// <summary>当前是画刷模式，并且有地方存放画出来的数据。</summary>
        public bool CanPaint => _mode == OutlineEditMode.Strength && _stage.CanEditStrength ||
                                _mode == OutlineEditMode.Depth    && _stage.CanEditDepth;

        /// <summary>画刷正在画的那份数据。</summary>
        public float[] Painted => _mode == OutlineEditMode.Depth ? Data.Depth : Data.Strength;

        public int  SelectedCount { get; private set; }

        // ── 对称与衰减 ────────────────────────────────────────────────
        private bool  _symmetry, _falloff;
        private int   _symmetryAxis;
        private float _falloffRadius;
        private OutlineMirror _mirror;

        // 由选区、衰减、对称共同决定；_main 照原样操作，_mirrored 做镜像操作。
        private float[] _weights, _main, _mirrored;
        private bool[]  _weightsFor;   // 算出上面三项时的选区

        /// <summary>左右对称：改一侧时另一侧同步变化。</summary>
        public bool Symmetry { get => _symmetry; set => SetInfluence(ref _symmetry, value); }

        /// <summary>对称轴，0 / 1 / 2 = X / Y / Z（舞台里看到的坐标轴）。</summary>
        public int SymmetryAxis
        {
            get => _symmetryAxis;
            set { if (_symmetryAxis != value) _mirror = null; SetInfluence(ref _symmetryAxis, value); }
        }

        /// <summary>衰减：选中点周围一起按距离渐变。</summary>
        public bool Falloff { get => _falloff; set => SetInfluence(ref _falloff, value); }

        public float FalloffRadius
        {
            get => _falloffRadius;
            set => SetInfluence(ref _falloffRadius, Mathf.Clamp(value, MaxFalloffRadius * 0.005f, MaxFalloffRadius));
        }

        public float MaxFalloffRadius { get; }

        public OutlineMirror Mirror => _symmetry
            ? _mirror ??= OutlineMirror.Build(_stage.Positions, _stage.Bounds, _symmetryAxis) : null;

        private void SetInfluence<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field       = value;
            _weightsFor = null;
            _stage.SelectionChanged();
        }

        private void UpdateWeights()
        {
            if (_weightsFor != null && _weightsFor.SequenceEqual(Data.Selected)) return;
            _weightsFor = (bool[])Data.Selected.Clone();
            _weights    = _falloff
                ? OutlineNormalOps.Falloff(Data.Selected, _stage.Positions, _stage.Neighbors, _falloffRadius)
                : System.Array.ConvertAll(Data.Selected, s => s ? 1f : 0f);
            _main     = _weights;
            _mirrored = null;
            Mirror?.Split(_weights, out _main, out _mirrored);
        }

        /// <summary>编辑会影响这个点多少，0–1，含镜像带来的影响。</summary>
        public float Influence(int point)
            => _mirrored == null ? _main[point] : Mathf.Max(_main[point], _mirrored[point]);

        /// <summary>这个点只因为对称才受影响。</summary>
        public bool IsMirroredOnly(int point) => _weights[point] <= 0f;
        public bool HasClipboard => _clipboard.HasValue;

        /// <summary>显示可拖动的目标点。</summary>
        public bool AimEnabled { get => _aimEnabled; set => _aimEnabled = value; }

        /// <summary>数据变了（含撤销）：重新统计选区。</summary>
        public void Refresh()
        {
            SelectedCount = 0;
            foreach (bool s in Data.Selected)
                if (s) SelectedCount++;
            UpdateWeights();
        }

        public void OnSceneGUI(SceneView view)
        {
            var e = Event.current;
            HandleCommands(e, view);
            HandleKeys(e);

            if (_mode != OutlineEditMode.Direction)
            {
                if (CanPaint) Brush.OnSceneGUI();
                return;
            }

            int id = GUIUtility.GetControlID(ControlHint, FocusType.Passive);
            DrawHandles();
            HandleSelection(id, e);
        }

        #region 手柄

        private void DrawHandles()
        {
            if (_aimEnabled)
            {
                EditorGUI.BeginChangeCheck();
                var target = Handles.PositionHandle(_aimTarget, Quaternion.identity);
                Handles.color = OutlineEditorStyles.Warning;
                Handles.DrawWireDisc(_aimTarget, Camera.current ? Camera.current.transform.forward : Vector3.forward,
                                     HandleUtility.GetHandleSize(_aimTarget) * 0.12f);
                if (EditorGUI.EndChangeCheck()) _aimTarget = target;
            }

            if (SelectedCount == 0 || SelectionTakesPriority()) return;

            if (!_rotating) _handleRotation = BaseHandleRotation();
            EditorGUI.BeginChangeCheck();
            var rotation = Handles.RotationHandle(_handleRotation, SelectionCenter());
            if (EditorGUI.EndChangeCheck())
            {
                if (!_rotating)
                {
                    _rotating  = true;
                    _dragStart = _handleRotation;
                    _stage.RecordUndo(LocNormalEdit.UndoRotate);
                    _directionsAtDragStart = (Vector3[])Data.Directions.Clone();
                }
                _handleRotation = rotation;

                // 手柄给的是世界空间的增量，方向存在对象空间，两边各换算一次。
                var delta = rotation * Quaternion.Inverse(_dragStart);
                Apply((weights, mirrored) =>
                {
                    var turn = Quaternion.Inverse(_stage.Rotation) * (mirrored ? Mirror.Reflect(delta) : delta) * _stage.Rotation;
                    OutlineNormalOps.Rotate(Data.Directions, _directionsAtDragStart, weights, turn);
                });
                _stage.DataChanged();
            }
            if (_rotating && GUIUtility.hotControl == 0) _rotating = false;
        }

        /// <summary>
        /// 按着加选 / 减选键、鼠标下又有点时，这次点击归选择，不归旋转手柄 —— 否则手柄圆环附近的
        /// 点永远加选不上。只在判定点击归属的事件里跳过手柄，照常绘制；拖动开始后不受影响，
        /// 按住 Ctrl 仍是角度吸附。
        /// </summary>
        private bool SelectionTakesPriority()
        {
            var e = Event.current;
            return !_rotating && (e.type == EventType.Layout || e.type == EventType.MouseDown) &&
                   (e.shift || EditorGUI.actionKey) && PointAt(e.mousePosition).Count > 0;
        }

        /// <summary>Global：世界轴；Local：Z 轴沿选中点的平均法线。</summary>
        private Quaternion BaseHandleRotation()
        {
            if (Tools.pivotRotation == PivotRotation.Global) return Quaternion.identity;
            var average = _stage.Rotation * AverageDirection();
            return average == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(average);
        }

        private Vector3 SelectionCenter()
        {
            var sum = Vector3.zero;
            for (int p = 0; p < _stage.PointCount; p++)
                if (Data.Selected[p]) sum += _stage.Positions[p];
            return sum / SelectedCount;
        }
        #endregion

        #region 选择

        private void HandleSelection(int id, Event e)
        {
            switch (e.GetTypeForControl(id))
            {
                case EventType.Layout:
                    // 没点中任何手柄时由本工具接管，否则 Unity 会去选场景物体。
                    HandleUtility.AddDefaultControl(id);
                    break;

                case EventType.MouseDown:
                    if (e.button != 0 || e.alt || Tools.viewToolActive || HandleUtility.nearestControl != id) break;
                    GUIUtility.hotControl = id;
                    _mouseDown    = e.mousePosition;
                    _boxSelecting = false;
                    e.Use();
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id) break;
                    _mouseDrag     = e.mousePosition;
                    _boxSelecting |= (_mouseDrag - _mouseDown).magnitude > DragThreshold;
                    e.Use();
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    Select(_boxSelecting ? PointsInRect(BoxRect(e.mousePosition)) : PointAt(e.mousePosition),
                           e.shift, EditorGUI.actionKey);
                    _boxSelecting = false;
                    e.Use();
                    break;

                case EventType.Repaint:
                    if (GUIUtility.hotControl != id || !_boxSelecting) break;
                    Handles.BeginGUI();
                    Handles.DrawSolidRectangleWithOutline(BoxRect(_mouseDrag),
                        new Color(0.33f, 0.78f, 1f, 0.12f), OutlineEditorStyles.Accent);
                    Handles.EndGUI();
                    break;
            }
        }

        private Rect BoxRect(Vector2 mouse)
        {
            var min = Vector2.Min(_mouseDown, mouse);
            return new Rect(min, Vector2.Max(_mouseDown, mouse) - min);
        }

        /// <summary>Shift 加选，Ctrl（macOS 为 Cmd）减选，都不按则替换。</summary>
        private void Select(List<int> points, bool add, bool subtract)
            => ChangeSelection(selected =>
            {
                if (!add && !subtract) System.Array.Clear(selected, 0, selected.Length);
                foreach (int p in points) selected[p] = !subtract;
            });

        private List<int> PointsInRect(Rect rect)
        {
            var result = new List<int>();
            for (int p = 0; p < _stage.PointCount; p++)
                if (TryProject(p, out var gui) && rect.Contains(gui) && _stage.IsPointVisible(p)) result.Add(p);
            return result;
        }

        /// <summary>离鼠标最近的可见点；命中半径内没有则为空。</summary>
        private List<int> PointAt(Vector2 mouse)
        {
            var candidates = new List<(float distance, int point)>();
            for (int p = 0; p < _stage.PointCount; p++)
                if (TryProject(p, out var gui) && (gui - mouse).magnitude is var d && d <= ClickRadius)
                    candidates.Add((d, p));
            candidates.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (var c in candidates)
                if (_stage.IsPointVisible(c.point)) return new List<int> { c.point };
            return new List<int>();
        }

        private bool TryProject(int point, out Vector2 gui)
        {
            var world = _stage.Positions[point];
            gui = HandleUtility.WorldToGUIPoint(world);
            return Camera.current.WorldToViewportPoint(world).z > 0f;   // 相机背后的点投影会翻到画面里
        }

        private void ChangeSelection(System.Action<bool[]> change)
        {
            var next = (bool[])Data.Selected.Clone();
            change(next);
            if (next.SequenceEqual(Data.Selected)) return;   // 点空白处之类，不留一步空撤销
            _stage.RecordUndo(LocNormalEdit.UndoSelect);
            Data.Selected = next;
            _stage.SelectionChanged();
        }
        #endregion

        #region 快捷键

        private void HandleCommands(Event e, SceneView view)
        {
            if (e.type != EventType.ValidateCommand && e.type != EventType.ExecuteCommand) return;

            System.Action action = e.commandName switch
            {
                "SelectAll"             => SelectAll,
                "DeselectAll"           => ClearSelection,
                "InvertSelection"       => InvertSelection,
                "Copy"                  => CopyDirection,
                "Paste"                 => PasteDirection,
                "FrameSelected"         => () => FrameSelection(view),
                "FrameSelectedWithLock" => () => FrameSelection(view),
                _                       => null,
            };
            if (action == null) return;
            if (e.type == EventType.ExecuteCommand) action();
            e.Use();
        }

        private void HandleKeys(Event e)
        {
            if (e.type != EventType.KeyDown || e.alt || EditorGUI.actionKey) return;
            switch (e.keyCode)
            {
                case KeyCode.Escape when SelectedCount > 0: ClearSelection(); break;
                case KeyCode.L      when SelectedCount > 0: SelectLinked();   break;
                case KeyCode.LeftBracket  when _falloff && _mode == OutlineEditMode.Direction: FalloffRadius /= 1.15f; break;
                case KeyCode.RightBracket when _falloff && _mode == OutlineEditMode.Direction: FalloffRadius *= 1.15f; break;
                default: return;
            }
            e.Use();
        }
        #endregion

        #region 操作

        public void SelectAll()       => ChangeSelection(s => { for (int i = 0; i < s.Length; i++) s[i] = true; });
        public void ClearSelection()  => ChangeSelection(s => System.Array.Clear(s, 0, s.Length));
        public void InvertSelection() => ChangeSelection(s => { for (int i = 0; i < s.Length; i++) s[i] = !s[i]; });
        public void SelectLinked()    => ChangeSelection(s => OutlineNormalOps.SelectLinked(s, _stage.Neighbors));

        /// <summary>选中点的平均方向（对象空间）。对称时只算为准的一侧，否则左右会互相抵消。</summary>
        public Vector3 AverageDirection() => OutlineNormalOps.Average(Data.Directions, _main);

        public void SetDirection(Vector3 direction) => SetDirection(LocNormalEdit.UndoSet, direction);

        private void SetDirection(string label, Vector3 direction)
            => Edit(label, (from, weights, mirrored) =>
                OutlineNormalOps.Set(Data.Directions, from, weights, mirrored ? ReflectDirection(direction) : direction));

        public void Average() => SetDirection(LocNormalEdit.BtnAverage, AverageDirection());

        public void Smooth(float amount)
            => Edit(LocNormalEdit.BtnSmooth, (from, weights, _) =>
                OutlineNormalOps.Smooth(Data.Directions, from, weights, _stage.Neighbors, amount));

        public void Flip()
            => Edit(LocNormalEdit.BtnFlip, (from, weights, _) => OutlineNormalOps.Flip(Data.Directions, from, weights));

        public void ResetDirections()
            => Edit(LocNormalEdit.BtnReset, (from, weights, _) =>
                OutlineNormalOps.Copy(Data.Directions, from, weights, _stage.CalculatedDirections), keepOnPlane: false);

        public void Aim(bool away)
            => Edit(away ? LocNormalEdit.BtnAimAway : LocNormalEdit.BtnAimAt, (from, weights, mirrored) =>
                OutlineNormalOps.Aim(Data.Directions, from, weights, _stage.Positions,
                                     mirrored ? Mirror.ReflectPoint(_aimTarget) : _aimTarget, away,
                                     Quaternion.Inverse(_stage.Rotation)));

        public void CopyDirection()
        {
            var average = AverageDirection();
            if (average != Vector3.zero) _clipboard = average;
        }

        public void PasteDirection()
        {
            if (_clipboard.HasValue) SetDirection(LocNormalEdit.BtnPaste, _clipboard.Value);
        }

        /// <summary>把选中的点（或全部点）设为画刷的目标值。</summary>
        public void Fill(bool selectedOnly)
        {
            _stage.RecordUndo(LocNormalEdit.UndoFill);
            var values = Painted;
            for (int p = 0; p < values.Length; p++)
                values[p] = Mathf.Lerp(values[p], Brush.Target, selectedOnly ? Influence(p) : 1f);
            _stage.DataChanged();
        }

        /// <summary>把整整一侧的数据（当前模式的那一种）镜像到另一侧。</summary>
        public void MirrorSide(bool fromPositive)
        {
            _stage.RecordUndo(LocNormalEdit.UndoMirror);
            if (_mode == OutlineEditMode.Direction) Mirror.CopySide(Data.Directions, fromPositive, ReflectDirection);
            else                                    Mirror.CopySide(Painted, fromPositive, v => v);
            _stage.DataChanged();
        }

        /// <summary>对称面在世界空间，方向存在对象空间，两边各换算一次。</summary>
        private Vector3 ReflectDirection(Vector3 direction)
            => (Quaternion.Inverse(_stage.Rotation) * Mirror.Reflect(_stage.Rotation * direction)).normalized;

        private void Edit(string label, System.Action<Vector3[], float[], bool> change, bool keepOnPlane = true)
        {
            if (SelectedCount == 0) return;
            _stage.RecordUndo(label);
            var from = (Vector3[])Data.Directions.Clone();
            Apply((weights, mirrored) => change(from, weights, mirrored), keepOnPlane);
            _stage.DataChanged();
        }

        /// <summary>先处理选区，对称时再对另一侧做镜像的同一操作。</summary>
        private void Apply(System.Action<float[], bool> change, bool keepOnPlane = true)
        {
            change(_main, false);
            if (_mirrored == null) return;
            change(_mirrored, true);
            if (keepOnPlane) Mirror.KeepOnPlane(Data.Directions, _main, _stage.Rotation);
        }

        private void FrameSelection(SceneView view)
        {
            var bounds = _stage.Bounds;
            if (SelectedCount > 0)
            {
                bool first = true;
                for (int p = 0; p < _stage.PointCount; p++)
                {
                    if (!Data.Selected[p]) continue;
                    if (first) bounds = new Bounds(_stage.Positions[p], Vector3.zero);
                    else       bounds.Encapsulate(_stage.Positions[p]);
                    first = false;
                }
                // 只选一个点时包围盒大小为零，留出能看清周围的余量。
                bounds.Expand(_stage.Bounds.size.magnitude * 0.1f);
            }
            view.Frame(bounds, false);
        }
        #endregion
    }
}
