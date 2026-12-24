using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>Scene 视图里的法线编辑面板，仅在编辑时出现。</summary>
    [Overlay(typeof(SceneView), "outline-normal-edit", "Outline Normal Edit", true)]
    internal sealed class OutlineNormalEditOverlay : IMGUIOverlay, ITransientOverlay
    {
        private const float PanelWidth     = 280f;
        private const float ScrollbarWidth = 16f;

        private const float ExitHeight     = 46f;   // 「应用 / 退出」一行，含上下边距

        private Vector2 _scroll;
        private float   _contentHeight, _top;   // 上一次绘制时内容区的实际高度、面板内容在视图里的起点

        private static readonly int PropOutlineWidth = Shader.PropertyToID("_OutlineWidth");
        private static readonly int PropDepthOffset  = Shader.PropertyToID("_OutlineDepthOffset");

        public bool visible => OutlineNormalEditStage.Current;

        public override void OnGUI()
        {
            var stage = OutlineNormalEditStage.Current;
            if (!stage || !stage.Data) return;
            displayName = LocNormalEdit.Title;

            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 116f;

            // Scene 视图较矮时内容区改为滚动；「应用 / 退出」留在外面，始终看得见。
            // 至少留半个视图高：面板停靠在底部时，变矮会让起点下移，只按起点算会越缩越小。
            float viewHeight = containerWindow.position.height;
            float available = Mathf.Max(viewHeight - _top - ExitHeight, viewHeight * 0.5f);
            bool  scrolling = _contentHeight > available;
            if (scrolling)
                _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Width(PanelWidth + ScrollbarWidth),
                                                          GUILayout.Height(available));
            EditorGUILayout.BeginVertical(GUILayout.Width(PanelWidth));

            if (!stage.StartedFromMesh)
                EditorGUILayout.HelpBox(LocNormalEdit.StartedFromCalculation, MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            DrawModeChip(stage.Tool, LocNormalEdit.ModeDirection, OutlineEditMode.Direction);
            DrawModeChip(stage.Tool, LocNormalEdit.ModeStrength,  OutlineEditMode.Strength);
            DrawModeChip(stage.Tool, LocNormalEdit.ModeDepth,     OutlineEditMode.Depth);
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(4);

            if (stage.Tool.Mode == OutlineEditMode.Direction) DrawDirection(stage);
            else                                              DrawBrush(stage);
            GUILayout.Space(6);
            DrawSymmetry(stage.Tool);
            GUILayout.Space(6);
            DrawDisplay(stage);

            EditorGUILayout.EndVertical();
            float contentHeight = GUILayoutUtility.GetLastRect().height;
            if (scrolling) EditorGUILayout.EndScrollView();

            GUILayout.Space(6);
            EditorGUILayout.BeginVertical(GUILayout.Width(PanelWidth));
            DrawExit(stage);
            EditorGUILayout.EndVertical();
            EditorGUIUtility.labelWidth = prevLabelWidth;

            // 放在最后更新，下一轮才生效：Layout 与 Repaint 必须按同一组数值排版。
            if (Event.current.type == EventType.Repaint)
            {
                _top           = GUIUtility.GUIToScreenPoint(Vector2.zero).y - containerWindow.position.y;
                _contentHeight = contentHeight;
            }
        }

        private static void DrawModeChip(OutlineNormalEditTool tool, string label, OutlineEditMode mode)
        {
            if (OutlineEditorGUI.DrawSegmentChip(label, tool.Mode == mode, 24f)) tool.Mode = mode;
        }

        private float _smoothAmount = 0.5f;

        private void DrawDirection(OutlineNormalEditStage stage)
        {
            var tool = stage.Tool;
            GUILayout.Label(LocNormalEdit.SelectionCount(tool.SelectedCount, stage.PointCount), EditorStyles.miniLabel);

            using (new EditorGUI.DisabledScope(tool.SelectedCount == 0))
            {
                EditorGUI.BeginChangeCheck();
                var average   = tool.AverageDirection();
                var direction = EditorGUILayout.Vector3Field(GUIContent.none, new Vector3(   // 去掉 1e-13 之类的尾数
                    Mathf.Round(average.x * 1e4f) / 1e4f, Mathf.Round(average.y * 1e4f) / 1e4f, Mathf.Round(average.z * 1e4f) / 1e4f));
                if (EditorGUI.EndChangeCheck()) tool.SetDirection(direction);

                EditorGUILayout.BeginHorizontal();
                Button(LocNormalEdit.BtnAverage, LocNormalEdit.TipAverage, tool.Average);
                Button(LocNormalEdit.BtnFlip, LocNormalEdit.TipFlip, tool.Flip);
                Button(LocNormalEdit.BtnReset, LocNormalEdit.TipReset, tool.ResetDirections);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                Button(LocNormalEdit.BtnCopy, LocNormalEdit.TipCopy, tool.CopyDirection);
                using (new EditorGUI.DisabledScope(!tool.HasClipboard))
                    Button(LocNormalEdit.BtnPaste, LocNormalEdit.TipPaste, tool.PasteDirection);
                Button(LocNormalEdit.BtnLinked, LocNormalEdit.TipLinked, tool.SelectLinked);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                _smoothAmount = EditorGUILayout.Slider(LocNormalEdit.FieldSmoothAmount, _smoothAmount, 0f, 1f);
                if (GUILayout.Button(new GUIContent(LocNormalEdit.BtnSmooth, LocNormalEdit.TipSmooth), GUILayout.ExpandWidth(false)))
                    tool.Smooth(_smoothAmount);
                EditorGUILayout.EndHorizontal();
            }

            tool.Falloff = EditorGUILayout.Toggle(
                new GUIContent(LocNormalEdit.ToggleFalloff, LocNormalEdit.TipFalloff), tool.Falloff);
            if (tool.Falloff)
                tool.FalloffRadius = EditorGUILayout.Slider(LocNormalEdit.FieldFalloffRadius, tool.FalloffRadius,
                                                            0f, tool.MaxFalloffRadius);

            EditorGUI.BeginChangeCheck();
            tool.AimEnabled = EditorGUILayout.Toggle(
                new GUIContent(LocNormalEdit.ToggleAim, LocNormalEdit.TipAim), tool.AimEnabled);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            if (tool.AimEnabled)
                using (new EditorGUI.DisabledScope(tool.SelectedCount == 0))
                {
                    EditorGUILayout.BeginHorizontal();
                    Button(LocNormalEdit.BtnAimAway, LocNormalEdit.TipAimAway, () => tool.Aim(true));
                    Button(LocNormalEdit.BtnAimAt, LocNormalEdit.TipAimAt, () => tool.Aim(false));
                    EditorGUILayout.EndHorizontal();
                }
        }

        private static void DrawBrush(OutlineNormalEditStage stage)
        {
            var  tool  = stage.Tool;
            bool depth = tool.Mode == OutlineEditMode.Depth;
            if (!depth) DrawStrengthTarget(stage);
            if (!tool.CanPaint)
            {
                if (depth || !stage.Data.ToMask)
                    EditorGUILayout.HelpBox(depth ? LocNormalEdit.DepthUnavailable : LocNormalEdit.StrengthUnavailable,
                                            MessageType.Warning);
                return;
            }

            var brush = tool.Brush;
            EditorGUI.BeginChangeCheck();
            brush.Target   = EditorGUILayout.Slider(
                new GUIContent(LocNormalEdit.FieldTarget, depth ? LocNormalEdit.TipDepthTarget : LocNormalEdit.TipTarget),
                brush.Target, 0f, 1f);
            brush.Radius   = EditorGUILayout.Slider(LocNormalEdit.FieldRadius, brush.Radius, 0f, brush.MaxRadius);
            brush.Amount   = EditorGUILayout.Slider(LocNormalEdit.FieldAmount, brush.Amount, 0.01f, 1f);
            brush.Hardness = EditorGUILayout.Slider(LocNormalEdit.FieldHardness, brush.Hardness, 0f, 0.99f);
            if (depth)
                stage.OutlineMaterial.SetFloat(PropDepthOffset, EditorGUILayout.Slider(
                    new GUIContent(LocNormalEdit.FieldDepthDistance, LocWindow.FieldDepthOffsetTooltip),
                    stage.OutlineMaterial.GetFloat(PropDepthOffset), 0f, 1f));
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(tool.SelectedCount == 0))
                Button(LocNormalEdit.BtnFillSelected, LocNormalEdit.TipFillSelected, () => tool.Fill(true));
            Button(LocNormalEdit.BtnFillAll, LocNormalEdit.TipFillAll, () => tool.Fill(false));
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(depth ? LocNormalEdit.DepthBrushHelp : LocNormalEdit.BrushHelp, MessageType.None);
            if (!depth && !stage.Data.ToMask) DrawMask(stage);
        }

        /// <summary>强弱画到网格还是遮罩贴图。会弹出对话框，因此都不在绘制途中切换。</summary>
        private static void DrawStrengthTarget(OutlineNormalEditStage stage)
        {
            void Switch(bool toMask, Texture2D mask) => EditorApplication.delayCall += () =>
            {
                if (stage) stage.SetStrengthTarget(toMask, mask);
            };

            var data = stage.Data;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent(LocNormalEdit.FieldPaintTo, LocNormalEdit.TipPaintTo));
            using (new EditorGUI.DisabledScope(!stage.HasTextureUv))
            {
                bool toMask = GUILayout.Toolbar(data.ToMask ? 1 : 0, new[] { LocNormalEdit.PaintToMesh, LocNormalEdit.FieldMask },
                                                EditorStyles.miniButton) == 1;
                // 切到贴图时接着用上次那张。
                if (toMask != data.ToMask) Switch(toMask, toMask && _mask && OutlineStrengthTexture.CanPaint(_mask) ? _mask : null);
            }
            EditorGUILayout.EndHorizontal();
            if (!stage.HasTextureUv) EditorGUILayout.HelpBox(LocNormalEdit.MaskNoUv, MessageType.Info);
            if (!data.ToMask) return;

            EditorGUI.BeginChangeCheck();
            var picked = (Texture2D)EditorGUILayout.ObjectField(LocNormalEdit.FieldMask, data.Mask, typeof(Texture2D), false,
                                                                GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (EditorGUI.EndChangeCheck())
            {
                _mask = picked;
                Switch(true, picked);
            }
            if (!data.Mask)
                DrawMaskSize(LocNormalEdit.BtnNewMask, LocNormalEdit.TipNewMask, stage, () => stage.SetStrengthTarget(true, _mask));
            EditorGUILayout.HelpBox(LocNormalEdit.MaskTargetHelp, MessageType.Info);
            GUILayout.Space(4);
        }

        private static readonly int[]    MaskSizes     = { 512, 1024, 2048, 4096 };
        private static readonly string[] MaskSizeNames = { "512", "1024", "2048", "4096" };
        private static int       _maskSize = 1024;
        private static Texture2D _mask;

        /// <summary>强弱与遮罩贴图互转。</summary>
        private static void DrawMask(OutlineNormalEditStage stage)
        {
            using (new EditorGUI.DisabledScope(!stage.HasTextureUv))
            {
                DrawMaskSize(LocNormalEdit.BtnExportMask, LocNormalEdit.TipExportMask, stage, null);

                EditorGUILayout.BeginHorizontal();
                _mask = (Texture2D)EditorGUILayout.ObjectField(LocNormalEdit.FieldMask, _mask, typeof(Texture2D), false,
                                                               GUILayout.Height(EditorGUIUtility.singleLineHeight));
                using (new EditorGUI.DisabledScope(!_mask))
                    Button(LocNormalEdit.BtnImportMask, LocNormalEdit.TipImportMask, () => stage.ImportStrength(_mask));
                EditorGUILayout.EndHorizontal();
            }
        }

        /// <summary>贴图分辨率与「把当前强弱存成贴图」按钮。</summary>
        private static void DrawMaskSize(string button, string tooltip, OutlineNormalEditStage stage, System.Action onSaved)
        {
            EditorGUILayout.BeginHorizontal();
            _maskSize = EditorGUILayout.IntPopup(LocNormalEdit.FieldMaskSize, _maskSize, MaskSizeNames, MaskSizes);
            // 会弹出保存对话框，不能在绘制途中做。
            Button(button, tooltip, () => EditorApplication.delayCall += () =>
            {
                if (!stage) return;
                string path = EditorUtility.SaveFilePanelInProject(button, stage.MeshName + "_OutlineWidth", "png", tooltip);
                if (string.IsNullOrEmpty(path)) return;
                _mask = stage.ExportStrength(path, _maskSize);
                onSaved?.Invoke();
            });
            EditorGUILayout.EndHorizontal();
        }

        private static readonly string[] AxisNames = { "X", "Y", "Z" };

        private static void DrawSymmetry(OutlineNormalEditTool tool)
        {
            EditorGUILayout.BeginHorizontal();
            tool.Symmetry = EditorGUILayout.Toggle(
                new GUIContent(LocNormalEdit.ToggleSymmetry, LocNormalEdit.TipSymmetry), tool.Symmetry);
            using (new EditorGUI.DisabledScope(!tool.Symmetry))
                tool.SymmetryAxis = GUILayout.Toolbar(tool.SymmetryAxis, AxisNames, EditorStyles.miniButton);
            EditorGUILayout.EndHorizontal();
            if (!tool.Symmetry) return;

            float rate = tool.Mirror.MatchRate;
            if (rate < 0.9f)
                EditorGUILayout.HelpBox(LocNormalEdit.SymmetryPartial(Mathf.FloorToInt(rate * 100f)), MessageType.Warning);

            string axis = AxisNames[tool.SymmetryAxis];
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(tool.Mode != OutlineEditMode.Direction && !tool.CanPaint))
            {
                Button(LocNormalEdit.BtnMirrorSide(axis, true), LocNormalEdit.TipMirrorSide, () => tool.MirrorSide(true));
                Button(LocNormalEdit.BtnMirrorSide(axis, false), LocNormalEdit.TipMirrorSide, () => tool.MirrorSide(false));
            }
            EditorGUILayout.EndHorizontal();
        }

        private static void Button(string label, string tooltip, System.Action action)
        {
            if (GUILayout.Button(new GUIContent(label, tooltip))) action();
        }

        private static void DrawDisplay(OutlineNormalEditStage stage)
        {
            OutlineEditorGUI.DrawParamHeader(LocNormalEdit.HeaderDisplay);
            var view = stage.View;
            EditorGUI.BeginChangeCheck();
            view.ShowNormals  = EditorGUILayout.Toggle(LocNormalEdit.ToggleShowNormals, view.ShowNormals);
            view.NormalLength = EditorGUILayout.Slider(LocNormalEdit.FieldNormalLength, view.NormalLength,
                                                       0f, view.MaxNormalLength);
            view.XRay         = EditorGUILayout.Toggle(
                new GUIContent(LocNormalEdit.ToggleXRay, LocNormalEdit.ToggleXRayTooltip), view.XRay);

            if (stage.HasContext)
                stage.ShowContext = EditorGUILayout.Toggle(LocNormalEdit.ToggleShowContext, stage.ShowContext);

            float width = EditorGUILayout.Slider(LocWindow.FieldOutlineWidth,
                                                 stage.OutlineMaterial.GetFloat(PropOutlineWidth), 0f, 0.1f);
            if (EditorGUI.EndChangeCheck())
            {
                stage.OutlineMaterial.SetFloat(PropOutlineWidth, width);
                SceneView.RepaintAll();
            }
        }

        private static void DrawExit(OutlineNormalEditStage stage)
        {
            EditorGUILayout.BeginHorizontal();
            // 切换舞台会重建 Scene 视图的界面，不能在绘制途中做。
            if (OutlineEditorGUI.DrawAccentButton(new GUIContent(LocNormalEdit.BtnApply, LocNormalEdit.BtnApplyTooltip),
                    OutlineEditorStyles.Accent, OutlineEditorStyles.OnAccent, fontSize: 11, height: 24f, bold: true))
                EditorApplication.delayCall += stage.ApplyAndClose;
            if (OutlineEditorGUI.DrawAccentButton(new GUIContent(LocNormalEdit.BtnExit),
                    OutlineEditorStyles.Card * 1.5f, OutlineEditorStyles.TextOnNeutral, fontSize: 11, height: 24f, bold: false))
                EditorApplication.delayCall += stage.RequestClose;
            EditorGUILayout.EndHorizontal();
        }
    }
}
