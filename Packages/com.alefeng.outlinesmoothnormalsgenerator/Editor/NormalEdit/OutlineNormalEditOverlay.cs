using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>Scene 视图里的法线编辑面板，仅在编辑时出现。</summary>
    [Overlay(typeof(SceneView), "outline-normal-edit", "Outline Normal Edit", true)]
    internal sealed class OutlineNormalEditOverlay : IMGUIOverlay, ITransientOverlay
    {
        private const float PanelWidth = 280f;

        private static readonly int PropOutlineWidth = Shader.PropertyToID("_OutlineWidth");

        public bool visible => OutlineNormalEditStage.Current;

        public override void OnGUI()
        {
            var stage = OutlineNormalEditStage.Current;
            if (!stage || !stage.Data) return;
            displayName = LocNormalEdit.Title;

            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 116f;
            EditorGUILayout.BeginVertical(GUILayout.Width(PanelWidth));

            if (!stage.StartedFromMesh)
                EditorGUILayout.HelpBox(LocNormalEdit.StartedFromCalculation, MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            if (OutlineEditorGUI.DrawSegmentChip(LocNormalEdit.ModeDirection, !stage.Tool.StrengthMode, 24f))
                stage.Tool.StrengthMode = false;
            if (OutlineEditorGUI.DrawSegmentChip(LocNormalEdit.ModeStrength, stage.Tool.StrengthMode, 24f))
                stage.Tool.StrengthMode = true;
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(4);

            if (stage.Tool.StrengthMode) DrawStrength(stage);
            else                         DrawDirection(stage);
            GUILayout.Space(6);
            DrawDisplay(stage);
            GUILayout.Space(6);
            DrawExit(stage);

            EditorGUILayout.EndVertical();
            EditorGUIUtility.labelWidth = prevLabelWidth;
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
                Button(LocNormalEdit.BtnSmooth, LocNormalEdit.TipSmooth, () => tool.Smooth(_smoothAmount));
                EditorGUILayout.EndHorizontal();
            }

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

        private static void DrawStrength(OutlineNormalEditStage stage)
        {
            if (!stage.CanEditStrength)
            {
                EditorGUILayout.HelpBox(LocNormalEdit.StrengthUnavailable, MessageType.Warning);
                return;
            }

            var tool  = stage.Tool;
            var brush = tool.Brush;
            EditorGUI.BeginChangeCheck();
            brush.Target   = EditorGUILayout.Slider(
                new GUIContent(LocNormalEdit.FieldTarget, LocNormalEdit.TipTarget), brush.Target, 0f, 1f);
            brush.Radius   = EditorGUILayout.Slider(LocNormalEdit.FieldRadius, brush.Radius, 0f, brush.MaxRadius);
            brush.Amount   = EditorGUILayout.Slider(LocNormalEdit.FieldAmount, brush.Amount, 0.01f, 1f);
            brush.Hardness = EditorGUILayout.Slider(LocNormalEdit.FieldHardness, brush.Hardness, 0f, 0.99f);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(tool.SelectedCount == 0))
                Button(LocNormalEdit.BtnFillSelected, LocNormalEdit.TipFillSelected, () => tool.FillStrength(true));
            Button(LocNormalEdit.BtnFillAll, LocNormalEdit.TipFillAll, () => tool.FillStrength(false));
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(LocNormalEdit.BrushHelp, MessageType.None);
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
