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
        public static string ModeStrength  => OutlineLocale.Pick("描边强弱", "Strength", "強弱");
        public static string ModeDepth     => OutlineLocale.Pick("深度偏移", "Depth Offset", "深度オフセット");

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

        // ── 衰减与对称 ────────────────────────────────────────────────
        public static string ToggleFalloff => OutlineLocale.Pick("衰减", "Falloff", "減衰");
        public static string TipFalloff => OutlineLocale.Pick(
            "选中点周围也一起变化，沿表面由近到远逐渐减弱。\n[ ] 调整范围。",
            "Points around the selection follow along, fading out with distance over the surface.\n" +
            "[ ] changes the range.",
            "選択した点の周囲も、表面に沿った距離に応じて弱まりながら一緒に変化します。\n" +
            "[ ] で範囲を調整します。");
        public static string FieldFalloffRadius => OutlineLocale.Pick("衰减范围", "Falloff range", "減衰の範囲");

        public static string ToggleSymmetry => OutlineLocale.Pick("对称", "Symmetry", "対称");
        public static string TipSymmetry => OutlineLocale.Pick(
            "编辑一侧时，另一侧同步做镜像的变化。",
            "Editing one side applies the mirrored change to the other side.",
            "片側を編集すると、反対側にも鏡像の変化を加えます。");

        public static string SymmetryPartial(int percent) => OutlineLocale.Fmt(
            "只有 {0}% 的点在另一侧有对应点，其余的点不会同步。可换一个轴试试。",
            "Only {0}% of the points have a counterpart on the other side. The rest are not " +
            "mirrored. Try another axis.",
            "反対側に対応する点があるのは {0}% だけです。残りの点は同期されません。" +
            "別の軸も試してください。", percent);

        public static string BtnMirrorSide(string axis, bool fromPositive)
            => fromPositive ? $"+{axis} → −{axis}" : $"−{axis} → +{axis}";
        public static string TipMirrorSide => OutlineLocale.Pick(
            "把整整一侧的数据镜像到另一侧。只复制当前模式的那一种数据。",
            "Mirror a whole side onto the other. Only the data of the current mode is copied.",
            "片側全体を反対側へ鏡像コピーします。現在のモードのデータだけが対象です。");
        public static string UndoMirror => OutlineLocale.Pick("镜像到另一侧", "Mirror to Other Side", "反対側へ鏡像コピー");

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
            "当前设置在网格上没有地方存放强弱。可以改为画到遮罩贴图；或退出编辑，在工具窗口的「描边强弱通道」" +
            "里选一个顶点色通道，再重新进入。",
            "The current settings leave nowhere on the mesh to store strength. Paint to a mask " +
            "texture instead, or exit, pick a vertex color channel under Outline Strength Channel in " +
            "the tool window and start again.",
            "現在の設定では、メッシュに強弱を保存する場所がありません。マスク画像に塗るか、編集を終了して" +
            "ツールウィンドウの「アウトライン強弱のチャンネル」で頂点カラーチャンネルを選んでから、" +
            "もう一度開いてください。");

        // ── 画到哪里 ──────────────────────────────────────────────────
        public static string FieldPaintTo => OutlineLocale.Pick("画到", "Paint to", "塗り先");
        public static string TipPaintTo => OutlineLocale.Pick(
            "网格：强弱存进网格的通道。\n遮罩贴图：直接改写一张 PNG 贴图的 R 通道，网格上的强弱不变。",
            "Mesh: store the strength in a channel of the mesh.\nMask texture: write straight into the " +
            "R channel of a PNG texture. Strength on the mesh is not changed.",
            "メッシュ：強弱をメッシュのチャンネルに保存します。\nマスク画像：PNG 画像の R チャンネルに" +
            "直接書き込みます。メッシュ側の強弱は変更しません。");
        public static string PaintToMesh => OutlineLocale.Pick("网格", "Mesh", "メッシュ");

        public static string BtnNewMask => OutlineLocale.Pick("新建贴图", "New texture", "新規作成");
        public static string TipNewMask => OutlineLocale.Pick(
            "新建一张遮罩贴图并开始在上面画。网格上已有的强弱会带过去。",
            "Create a mask texture and start painting on it. Strength already on the mesh is carried over.",
            "マスク画像を新しく作成して塗り始めます。メッシュにある強弱は引き継がれます。");

        public static string MaskTargetHelp => OutlineLocale.Pick(
            "点「应用」时直接写入这张贴图的 R 通道，只改画过的部分，「还原本次修改」不能退回贴图。\n" +
            "材质的 Outline Strength Source 要设为 Width Mask，并指定同一张贴图。",
            "Apply writes straight into the R channel of this texture and only changes what you " +
            "painted. Revert cannot undo it.\n" +
            "On the material, set Outline Strength Source to Width Mask and assign the same texture.",
            "「適用」を押すと、この画像の R チャンネルのうち塗った部分だけに直接書き込みます。" +
            "「今回の変更を元に戻す」では画像は戻せません。\n" +
            "マテリアルの Outline Strength Source を Width Mask にして、同じ画像を割り当ててください。");

        public static string DialogMaskFailedTitle => OutlineLocale.Pick(
            "无法画到这张贴图", "Cannot paint on this texture", "この画像には塗れません");

        public static string DialogMaskFormatBody(string texture) => OutlineLocale.Fmt(
            "「{0}」不是 8-bit 的 PNG 文件，或带有非标准的伽马信息（gAMA）。\n\n请先另存为普通的 8-bit PNG，或在面板里新建一张。",
            "\"{0}\" is not an 8-bit PNG file, or it carries non-standard gamma information (gAMA).\n\n" +
            "Save it as a plain 8-bit PNG first, or create a new one in the panel.",
            "「{0}」は 8-bit の PNG ファイルではないか、標準でないガンマ情報（gAMA）を含んでいます。\n\n" +
            "通常の 8-bit PNG として保存し直すか、パネルで新しく作成してください。", texture);

        public static string DialogMaskFailedBody(string path, string reason) => OutlineLocale.Fmt(
            "写入贴图失败，画的内容还在，没有应用：\n{0}\n\n{1}\n\n如果文件被版本管理设为只读，请先签出。",
            "The texture could not be written. What you painted is still here and has not been " +
            "applied:\n{0}\n\n{1}\n\nIf version control keeps the file read-only, check it out first.",
            "画像に書き込めませんでした。塗った内容は残っており、まだ適用されていません：\n{0}\n\n{1}\n\n" +
            "バージョン管理で読み取り専用になっている場合は、先にチェックアウトしてください。", path, reason);

        public static string DialogMaskRetryBody(string path, string reason) => OutlineLocale.Fmt(
            "写入贴图失败：\n{0}\n\n{1}\n\n如果文件被版本管理设为只读，请先签出，再点「重试」。\n" +
            "放弃贴图会丢掉画的强弱，其余编辑仍会应用到网格。",
            "The texture could not be written:\n{0}\n\n{1}\n\nIf version control keeps the file read-only, " +
            "check it out first, then press Retry.\n" +
            "Skipping the texture loses the painted strength. Your other edits are still applied to the mesh.",
            "画像に書き込めませんでした：\n{0}\n\n{1}\n\nバージョン管理で読み取り専用になっている場合は、先に" +
            "チェックアウトしてから「再試行」を押してください。\n" +
            "画像をあきらめると塗った強弱は失われますが、ほかの編集はメッシュに適用されます。", path, reason);
        public static string BtnRetry    => OutlineLocale.Pick("重试", "Retry", "再試行");
        public static string BtnSkipMask => OutlineLocale.Pick("放弃贴图", "Skip texture", "画像をあきらめる");

        public static string LogMaskPainted(string path) => OutlineLocale.Fmt(
            "已把画的强弱写入遮罩贴图：{0}",
            "Wrote the painted strength to the mask texture: {0}",
            "塗った強弱をマスク画像に書き込みました：{0}", path);

        public static string DialogSwitchTitle => OutlineLocale.Pick(
            "放弃还没应用的强弱？", "Discard unapplied strength?", "未適用の強弱を破棄しますか？");
        public static string DialogSwitchBody => OutlineLocale.Pick(
            "画好的强弱还没有应用。切换后会丢掉，但可以撤销切换。\n\n" +
            "想保留的话，先点「应用」再重新进入；要转到贴图上，用「导出遮罩贴图」。",
            "The painted strength has not been applied. Switching discards it, though you can undo the " +
            "switch.\n\n" +
            "To keep it, press Apply and start again. To move it to a texture, use Export mask.",
            "塗った強弱はまだ適用されていません。切り替えると破棄されますが、切り替えは元に戻せます。\n\n" +
            "残すには、先に「適用」してから開き直してください。画像に移すには「マスクを書き出し」を使います。");
        public static string BtnSwitch => OutlineLocale.Pick("切换", "Switch", "切り替え");
        public static string UndoTarget => OutlineLocale.Pick("切换画到哪里", "Change Paint Target", "塗り先を変更");

        // ── 与遮罩贴图互转 ────────────────────────────────────────────
        public static string FieldMaskSize => OutlineLocale.Pick("贴图分辨率", "Texture size", "解像度");
        public static string BtnExportMask => OutlineLocale.Pick("导出遮罩贴图", "Export mask", "マスクを書き出し");
        public static string TipExportMask => OutlineLocale.Pick(
            "把当前强弱按贴图 UV 存成灰度图，供材质的 Outline Width Mask 使用。",
            "Save the current strength as a grayscale texture laid out by the texture UV, for " +
            "Outline Width Mask on the material.",
            "現在の強弱をテクスチャ UV に沿ってグレースケール画像として保存します。マテリアルの " +
            "Outline Width Mask で使えます。");

        public static string FieldMask     => OutlineLocale.Pick("遮罩贴图", "Mask texture", "マスク画像");
        public static string BtnImportMask => OutlineLocale.Pick("读入", "Import", "読み込み");
        public static string TipImportMask => OutlineLocale.Pick(
            "用贴图 R 通道的内容替换当前强弱，之后可以继续涂抹。",
            "Replace the current strength with the R channel of the texture. You can keep painting " +
            "afterwards.",
            "テクスチャの R チャンネルの内容で現在の強弱を置き換えます。続けて塗ることもできます。");

        public static string MaskNoUv => OutlineLocale.Pick(
            "这个网格没有可用的贴图 UV（TEXCOORD0），不能使用遮罩贴图。",
            "This mesh has no usable texture UV (TEXCOORD0), so mask textures cannot be used.",
            "このメッシュには使えるテクスチャ UV（TEXCOORD0）がないため、マスク画像は使えません。");

        public static string LogMaskExported(string path) => OutlineLocale.Fmt(
            "已导出遮罩贴图：{0}\n使用时把材质的 Outline Strength Source 设为 Width Mask，再指定这张贴图。",
            "Exported the mask texture: {0}\nTo use it, set Outline Strength Source on the material to " +
            "Width Mask and assign this texture.",
            "マスク画像を書き出しました：{0}\n使うには、マテリアルの Outline Strength Source を " +
            "Width Mask にしてこの画像を割り当ててください。", path);

        public static string DialogMaskTitle => OutlineLocale.Pick(
            "贴图与画的有出入", "The texture differs from what you painted", "画像と塗った内容に差があります");

        public static string DialogMaskBody(int wrong, int total) => OutlineLocale.Fmt(
            "贴图已写好。但有 {0} / {1} 个点从贴图读回的强弱与画的明显不同，常见原因：\n\n" +
            "· 贴图 UV 有重叠（如左右共用一半贴图），两处只能存同一个值；\n" +
            "· 贴图分辨率不够，细小部位挤在一起。\n\n" +
            "可以换用分辨率更高的贴图；UV 重叠时请改用顶点色或随法线存储。",

            "The texture was written, but {0} of {1} point(s) read back a clearly different " +
            "strength. Common causes:\n\n" +
            "· The texture UV overlaps (for example both sides share one half), so both places can " +
            "only hold one value.\n" +
            "· The resolution is too low and small parts run together.\n\n" +
            "Try a texture with a higher resolution. If the UV overlaps, store the strength in vertex " +
            "color or with the normal instead.",

            "画像に書き込みましたが、{1} 点のうち {0} 点で、読み戻した強弱が塗った値と明らかに異なり" +
            "ます。よくある原因：\n\n" +
            "· テクスチャ UV が重なっている（左右で半分を共有しているなど）と、両方に同じ値しか" +
            "保存できません。\n" +
            "· 解像度が足りず、細かい部分が混ざっている。\n\n" +
            "解像度の高い画像を使ってください。UV が重なっている場合は、頂点カラーまたは法線と" +
            "一緒の保存を使ってください。", wrong, total);

        public static string UndoImportMask => OutlineLocale.Pick("读入遮罩贴图", "Import Mask Texture", "マスク画像を読み込み");

        // ── 深度偏移 ──────────────────────────────────────────────────
        public static string TipDepthTarget => OutlineLocale.Pick(
            "0 = 不偏移，1 = 推到最远。",
            "0 = no offset, 1 = pushed back the full distance.",
            "0 = オフセットなし、1 = 最大距離まで押し込む。");

        public static string FieldDepthDistance => OutlineLocale.Pick("最大距离", "Max distance", "最大距離");

        public static string DepthBrushHelp => OutlineLocale.Pick(
            "左键涂抹，Shift 平滑，Ctrl 恢复不偏移，[ ] 调大小。\n颜色：蓝 = 0，红 = 1（内部线消失）。",
            "Drag to paint, Shift to smooth, Ctrl to remove the offset, [ ] to resize.\n" +
            "Colors: blue = 0, red = 1 (inner lines disappear).",
            "ドラッグで塗る、Shift で平滑化、Ctrl でオフセットなしに戻す、[ ] でサイズ変更。\n" +
            "色：青 = 0、赤 = 1（内側の線が消える）。");

        public static string DepthUnavailable => OutlineLocale.Pick(
            "还没有选择存放深度偏移的通道。请退出编辑，在工具窗口的「描边深度偏移通道」里选一个顶点色通道，再重新进入。",
            "No channel is selected for depth offset. Exit, pick a vertex color channel under " +
            "Outline Depth Offset Channel in the tool window, then start again.",
            "深度オフセットの保存先チャンネルが選ばれていません。編集を終了し、ツールウィンドウの" +
            "「アウトライン深度オフセットのチャンネル」で頂点カラーチャンネルを選んでから、" +
            "もう一度開いてください。");

        // Unity 撤销菜单里显示的操作名
        public static string UndoPaint => OutlineLocale.Pick("涂抹描边", "Paint Outline", "アウトラインを塗る");
        public static string UndoFill  => OutlineLocale.Pick("填充描边", "Fill Outline", "アウトラインを塗りつぶす");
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
            "画好的描边强弱与深度偏移会保留。覆盖后仍可用「还原本次修改」退回。",

            "The normal directions of these meshes were edited by hand, and continuing " +
            "overwrites those edits:\n{0}\n\n" +
            "Painted outline strength and depth offset are kept. You can still go back with " +
            "Revert afterwards.",

            "次のメッシュの法線の方向は手動で編集されています。続行すると編集内容が" +
            "上書きされます：\n{0}\n\n" +
            "塗ったアウトラインの強弱と深度オフセットは保持されます。上書き後も「今回の変更を元に戻す」で" +
            "戻せます。", meshes);

        public static string BtnOverwriteEdits => OutlineLocale.Pick(
            "覆盖并生成", "Overwrite", "上書きして生成");

        public static string LogApplied(string mesh) => OutlineLocale.Fmt(
            "已把法线编辑应用到「{0}」。改动尚未保存，如需回退请点「还原」。",
            "Applied the normal edits to \"{0}\". The change is not saved yet — use Revert to roll " +
            "it back.",
            "法線の編集を「{0}」に適用しました。まだ保存されていません。元に戻すには" +
            "「今回の変更を元に戻す」を使ってください。", mesh);
    }
}
