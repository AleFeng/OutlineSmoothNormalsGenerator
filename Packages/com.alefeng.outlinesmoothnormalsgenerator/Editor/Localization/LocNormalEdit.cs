namespace OutlineSmoothNormalsGenerator
{
    /// <summary>法线编辑（Scene 视图里的编辑舞台与面板）的文案。术语规则同 <see cref="LocWindow"/>。</summary>
    internal static class LocNormalEdit
    {
        public static string Title => OutlineLocale.Pick("法线编辑", "Normal Editing", "法線編集");

        // ═══════════════════════════════════════════════════════════════
        //  工具窗口里的入口
        // ═══════════════════════════════════════════════════════════════
        public static string BtnOpen => OutlineLocale.Pick(
            "✎  在 Scene 视图中编辑法线", "✎  Edit Normals in Scene View", "✎  Scene ビューで法線を編集");

        public static string BtnOpenTooltip => OutlineLocale.Pick(
            "打开独立的编辑舞台，手动调整焦点网格的平滑法线方向与描边强弱。\n" +
            "点「应用」之前不会改动网格。",
            "Opens an isolated editing stage to adjust the smooth normal directions and outline " +
            "strength of the focused mesh by hand.\n" +
            "The mesh is not modified until you click Apply.",
            "専用の編集ステージを開き、フォーカス中のメッシュのスムース法線の方向と" +
            "アウトラインの強弱を手動で調整します。\n" +
            "「適用」を押すまでメッシュは変更されません。");

        public static string EditingNotice(string mesh) => OutlineLocale.Fmt(
            "正在 Scene 视图中编辑「{0}」的法线。应用或退出之后，这里才能继续操作。",
            "Editing the normals of \"{0}\" in the Scene view. Apply or exit there to use this " +
            "panel again.",
            "Scene ビューで「{0}」の法線を編集中です。適用または終了すると、" +
            "このパネルを再び操作できます。", mesh);

        // ═══════════════════════════════════════════════════════════════
        //  面板
        // ═══════════════════════════════════════════════════════════════
        public static string StartedFromCalculation => OutlineLocale.Pick(
            "当前存储通道里没有可用的平滑法线，已从自动计算的结果开始。",
            "The current storage channel holds no usable smooth normals, so editing starts from " +
            "the calculated result.",
            "現在の保存チャンネルに使えるスムース法線がないため、自動計算の結果から開始しました。");

        // ── 方向 ──────────────────────────────────────────────────────
        public static string ModeDirection => OutlineLocale.Pick("法线方向", "Direction", "法線の方向");
        public static string ModeStrength  => OutlineLocale.Pick("描边强弱", "Outline Strength", "アウトラインの強弱");

        public static string SelectionCount(int selected, int total) => OutlineLocale.Fmt(
            "已选 {0} / {1} 个点", "{0} / {1} points selected", "{0} / {1} 点を選択中", selected, total);

        public static string BtnAverage => OutlineLocale.Pick("平均", "Average", "平均化");
        public static string TipAverage => OutlineLocale.Pick(
            "选中的点统一成同一个平均方向。",
            "Give all selected points the same averaged direction.",
            "選択した点をすべて同じ平均方向に揃えます。");

        public static string BtnFlip => OutlineLocale.Pick("翻转", "Flip", "反転");
        public static string TipFlip => OutlineLocale.Pick(
            "方向取反。", "Reverse the direction.", "方向を逆にします。");

        public static string BtnReset => OutlineLocale.Pick("重置", "Reset", "リセット");
        public static string TipReset => OutlineLocale.Pick(
            "恢复为自动计算的平滑法线。",
            "Go back to the automatically calculated smooth normal.",
            "自動計算されたスムース法線に戻します。");

        public static string BtnCopy => OutlineLocale.Pick("复制", "Copy", "コピー");
        public static string TipCopy => OutlineLocale.Pick(
            "复制选中点的平均方向（Ctrl+C）。",
            "Copy the average direction of the selected points (Ctrl+C).",
            "選択した点の平均方向をコピーします（Ctrl+C）。");

        public static string BtnPaste => OutlineLocale.Pick("粘贴", "Paste", "貼り付け");
        public static string TipPaste => OutlineLocale.Pick(
            "把复制的方向赋给选中的点（Ctrl+V）。",
            "Assign the copied direction to the selected points (Ctrl+V).",
            "コピーした方向を選択した点に適用します（Ctrl+V）。");

        public static string BtnLinked => OutlineLocale.Pick("选相连", "Linked", "つながりを選択");
        public static string TipLinked => OutlineLocale.Pick(
            "把选区扩展到相连的整块网格（L）。",
            "Extend the selection to the whole connected piece (L).",
            "つながっている部分全体に選択を広げます（L）。");

        public static string FieldSmoothAmount => OutlineLocale.Pick("平滑强度", "Smooth amount", "平滑化の強さ");
        public static string BtnSmooth => OutlineLocale.Pick("平滑", "Smooth", "平滑化");
        public static string TipSmooth => OutlineLocale.Pick(
            "向相邻点的方向靠拢，可反复点击。",
            "Move towards the direction of neighboring points. Click repeatedly for more.",
            "隣り合う点の方向に近づけます。繰り返しクリックできます。");

        public static string ToggleAim => OutlineLocale.Pick("目标点", "Target point", "ターゲット点");
        public static string TipAim => OutlineLocale.Pick(
            "显示一个可拖动的目标点，让法线指向它或从它散开。",
            "Show a draggable target that normals can point at or spread away from.",
            "ドラッグできるターゲットを表示し、法線をそこへ向けたり、そこから広げたりします。");

        public static string BtnAimAway => OutlineLocale.Pick("从目标散开", "Away from target", "ターゲットから広げる");
        public static string TipAimAway => OutlineLocale.Pick(
            "从目标点向外散开，适合头发、球形部位。",
            "Spread outwards from the target. Good for hair and rounded parts.",
            "ターゲットから外側へ広げます。髪や丸みのある部位に向いています。");

        public static string BtnAimAt => OutlineLocale.Pick("指向目标", "Point at target", "ターゲットへ向ける");
        public static string TipAimAt => OutlineLocale.Pick(
            "全部指向目标点。", "Point every normal at the target.", "すべてターゲットへ向けます。");

        // ── 强弱 ──────────────────────────────────────────────────────
        public static string FieldTarget => OutlineLocale.Pick("目标值", "Target value", "目標値");
        public static string TipTarget => OutlineLocale.Pick(
            "0 = 无描边，1 = 材质设定的宽度。",
            "0 = no outline, 1 = the width set on the material.",
            "0 = アウトラインなし、1 = マテリアルで設定した幅。");

        public static string FieldRadius   => OutlineLocale.Pick("笔刷大小", "Brush size", "ブラシサイズ");
        public static string FieldAmount   => OutlineLocale.Pick("笔刷力度", "Brush strength", "ブラシの強さ");
        public static string FieldHardness => OutlineLocale.Pick("边缘硬度", "Hardness", "輪郭の硬さ");

        public static string BtnFillSelected => OutlineLocale.Pick("填充选中", "Fill selected", "選択を塗る");
        public static string TipFillSelected => OutlineLocale.Pick(
            "把选中的点设为目标值。先在「法线方向」里选点。",
            "Set the selected points to the target value. Select points in Direction mode first.",
            "選択した点を目標値にします。先に「法線の方向」で点を選択してください。");

        public static string BtnFillAll => OutlineLocale.Pick("填充全部", "Fill all", "すべて塗る");
        public static string TipFillAll => OutlineLocale.Pick(
            "把整个网格设为目标值。", "Set the whole mesh to the target value.", "メッシュ全体を目標値にします。");

        public static string BrushHelp => OutlineLocale.Pick(
            "左键涂抹，Shift 平滑，Ctrl 恢复满宽，[ ] 调大小。\n颜色：蓝 = 0，红 = 1。",
            "Drag to paint, Shift to smooth, Ctrl to restore full width, [ ] to resize.\n" +
            "Colors: blue = 0, red = 1.",
            "ドラッグで塗る、Shift で平滑化、Ctrl で最大幅に戻す、[ ] でサイズ変更。\n" +
            "色：青 = 0、赤 = 1。");

        public static string StrengthUnavailable => OutlineLocale.Pick(
            "当前设置没有地方存放强弱。请退出编辑，在工具窗口的「描边强弱通道」里选一个顶点色通道，再重新进入。",
            "There is nowhere to store strength with the current settings. Exit, pick a vertex " +
            "color channel under Outline Strength Channel in the tool window, then start again.",
            "現在の設定では強弱を保存する場所がありません。編集を終了し、ツールウィンドウの" +
            "「アウトライン強弱のチャンネル」で頂点カラーチャンネルを選んでから、もう一度開いてください。");

        // Unity 撤销菜单里显示的操作名
        public static string UndoPaint => OutlineLocale.Pick("涂抹描边强弱", "Paint Outline Strength", "アウトラインの強弱を塗る");
        public static string UndoFill  => OutlineLocale.Pick("填充描边强弱", "Fill Outline Strength", "アウトラインの強弱を塗りつぶす");
        public static string UndoSelect => OutlineLocale.Pick("选择法线点", "Select Normal Points", "法線の点を選択");
        public static string UndoRotate => OutlineLocale.Pick("旋转法线", "Rotate Normals", "法線を回転");
        public static string UndoSet    => OutlineLocale.Pick("设置法线方向", "Set Normal Direction", "法線の方向を設定");

        // ── 显示 ──────────────────────────────────────────────────────
        public static string HeaderDisplay => OutlineLocale.Pick("显示", "Display", "表示");

        public static string ToggleShowNormals => OutlineLocale.Pick("显示法线", "Show normals", "法線を表示");

        public static string FieldNormalLength => OutlineLocale.Pick("法线长度", "Normal length", "法線の長さ");

        public static string ToggleXRay => OutlineLocale.Pick("透视", "X-Ray", "透過");

        public static string ToggleXRayTooltip => OutlineLocale.Pick(
            "被模型挡住的点也显示，也能选中。",
            "Also show and select points hidden behind the model.",
            "モデルに隠れた点も表示し、選択できるようにします。");

        public static string ToggleShowContext => OutlineLocale.Pick(
            "显示其他网格", "Show other meshes", "他のメッシュを表示");

        public static string BtnApply => OutlineLocale.Pick("应用", "Apply", "適用");

        public static string BtnApplyTooltip => OutlineLocale.Pick(
            "写回网格并退出编辑。之后仍需在工具窗口里保存。",
            "Write the result back to the mesh and exit. You still need to save in the tool window.",
            "メッシュへ書き戻して編集を終了します。その後ツールウィンドウで保存が必要です。");

        public static string BtnExit => OutlineLocale.Pick("退出", "Exit", "終了");

        public static string BtnDiscard => OutlineLocale.Pick("放弃改动", "Discard", "変更を破棄");

        public static string BtnKeepEditing => OutlineLocale.Pick("继续编辑", "Keep editing", "編集を続ける");

        // ═══════════════════════════════════════════════════════════════
        //  对话框与提示
        // ═══════════════════════════════════════════════════════════════
        public static string DialogLeaveTitle => OutlineLocale.Pick(
            "应用法线编辑？", "Apply the normal edits?", "法線の編集を適用しますか？");

        public static string DialogLeaveBody(string mesh) => OutlineLocale.Fmt(
            "对「{0}」的法线编辑还没有应用到网格。",
            "Your normal edits to \"{0}\" have not been applied to the mesh yet.",
            "「{0}」の法線の編集がまだメッシュに適用されていません。", mesh);

        public static string DialogMeshChangedTitle => OutlineLocale.Pick(
            "网格已改变，无法应用", "The mesh has changed", "メッシュが変更されたため適用できません");

        public static string DialogMeshChangedBody => OutlineLocale.Pick(
            "编辑期间原网格被重新导入或删除，顶点已经对不上，写回会损坏数据。\n\n" +
            "请退出并放弃这次改动，再重新进入编辑。",

            "The source mesh was reimported or deleted while you were editing. Its vertices no " +
            "longer match, and writing back would corrupt the data.\n\n" +
            "Exit, discard these edits, and start editing again.",

            "編集中に元のメッシュが再インポートまたは削除されました。頂点が一致しないため、" +
            "書き戻すとデータが壊れます。\n\n" +
            "終了して今回の変更を破棄し、もう一度編集を始めてください。");

        public static string NotifyExitBeforePlay => OutlineLocale.Pick(
            "请先应用或退出法线编辑，再进入播放模式",
            "Apply or exit normal editing before entering Play mode",
            "再生モードに入る前に、法線編集を適用または終了してください");

        public static string DialogOverwriteEditsTitle => OutlineLocale.Pick(
            "覆盖手动修改的法线？", "Overwrite manual normal edits?", "手動で編集した法線を上書きしますか？");

        public static string DialogOverwriteEditsBody(string meshes) => OutlineLocale.Fmt(
            "以下网格的法线方向手动修改过，继续会覆盖这些修改：\n{0}\n\n" +
            "画好的描边强弱会保留。覆盖后仍可用「还原本次修改」退回。",

            "The normal directions of these meshes were edited by hand, and continuing " +
            "overwrites those edits:\n{0}\n\n" +
            "Painted outline strength is kept. You can still go back with Revert afterwards.",

            "次のメッシュの法線の方向は手動で編集されています。続行すると編集内容が" +
            "上書きされます：\n{0}\n\n" +
            "塗ったアウトラインの強弱は保持されます。上書き後も「今回の変更を元に戻す」で" +
            "戻せます。", meshes);

        public static string BtnOverwriteEdits => OutlineLocale.Pick(
            "覆盖并生成", "Overwrite", "上書きして生成");

        public static string BtnSkipEdited => OutlineLocale.Pick(
            "跳过这些网格", "Skip these meshes", "これらをスキップ");

        public static string LogApplied(string mesh) => OutlineLocale.Fmt(
            "已把法线编辑应用到「{0}」。改动尚未保存，如需回退请点「还原」。",
            "Applied the normal edits to \"{0}\". The change is not saved yet — use Revert to roll " +
            "it back.",
            "法線の編集を「{0}」に適用しました。まだ保存されていません。元に戻すには" +
            "「今回の変更を元に戻す」を使ってください。", mesh);
    }
}
