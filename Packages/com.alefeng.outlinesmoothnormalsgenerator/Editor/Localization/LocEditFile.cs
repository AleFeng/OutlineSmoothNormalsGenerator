namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 保留与转移手动编辑的文案：编辑文件、重新生成时保留、从其他网格套用。术语规则同
    /// <see cref="LocWindow"/>。
    /// </summary>
    internal static class LocEditFile
    {
        // ═══════════════════════════════════════════════════════════════
        //  保存到编辑文件
        // ═══════════════════════════════════════════════════════════════
        public static string BtnSave => OutlineLocale.Pick(
            "保存到编辑文件", "Save to Edit File", "編集ファイルに保存");

        public static string BtnSaveTooltip => OutlineLocale.Pick(
            "用于 FBX 等模型里的网格。在模型旁边生成「模型名.osnedits」，之后模型每次导入都会" +
            "自动生成平滑法线并套回手动编辑，模型文件更新后也不丢。\n\n" +
            "不修改模型文件本身。删除该文件即恢复原样。",

            "For meshes inside a model such as an FBX. Creates \"<model>.osnedits\" next to the " +
            "model. From then on every import generates the smooth normals and puts your manual " +
            "edits back, even after the model file is updated.\n\n" +
            "The model file itself is not modified. Delete the edit file to go back to the original.",

            "FBX などのモデル内のメッシュ用です。モデルの隣に「モデル名.osnedits」を作成します。" +
            "以後はモデルをインポートするたびに、スムース法線の生成と手動編集の復元が自動で行われ、" +
            "モデルファイルを更新しても編集は失われません。\n\n" +
            "モデルファイル自体は変更しません。このファイルを削除すると元に戻ります。");

        public static string LogSaved(string path, int meshes) => OutlineLocale.Fmt(
            "已把 {1} 个网格保存到编辑文件：{0}",
            "Saved {1} mesh(es) to the edit file: {0}",
            "{1} 個のメッシュを編集ファイルに保存しました：{0}", path, meshes);

        public static string DialogCannotSaveTitle => OutlineLocale.Pick(
            "无法保存到编辑文件", "Cannot save to the edit file", "編集ファイルに保存できません");

        public static string DialogDuplicateNamesBody(string model, string names) => OutlineLocale.Fmt(
            "模型「{0}」里有同名的网格（{1}），编辑文件靠名字区分，无法对应。\n\n" +
            "请在建模软件里改成不同的名字，或改用「另存为独立 Mesh」。",

            "The model \"{0}\" contains meshes that share a name ({1}). Edit files tell meshes " +
            "apart by name, so they cannot be matched.\n\n" +
            "Give them different names in your modeling software, or use Duplicate to standalone " +
            "Mesh instead.",

            "モデル「{0}」に同じ名前のメッシュ（{1}）があります。編集ファイルは名前で区別するため、" +
            "対応付けできません。\n\n" +
            "モデリングソフトで別の名前に変えるか、「独立した Mesh として保存」を使ってください。",
            model, names);

        public static string Unreadable(string path) => OutlineLocale.Fmt(
            "编辑文件无法读取，可能已损坏，或由更新版本的插件生成：{0}",
            "The edit file cannot be read. It may be damaged, or created by a newer version of " +
            "this package: {0}",
            "編集ファイルを読み取れません。破損しているか、新しいバージョンのパッケージで作成" +
            "された可能性があります：{0}", path);

        public static string DialogUnreadableBody(string path) => OutlineLocale.Fmt(
            "已有的编辑文件无法读取，为免覆盖里面的内容，没有保存：\n{0}\n\n" +
            "请先修复或删除它，再重新保存。",

            "The existing edit file cannot be read. Nothing was saved, so that its contents are " +
            "not overwritten:\n{0}\n\n" +
            "Repair or delete it first, then save again.",

            "既存の編集ファイルを読み取れません。内容を上書きしないよう、保存を中止しました：\n{0}\n\n" +
            "修復または削除してから、もう一度保存してください。", path);

        public static string DialogWriteFailedBody(string path, string reason) => OutlineLocale.Fmt(
            "写入编辑文件失败，改动仍未保存：\n{0}\n\n{1}\n\n" +
            "如果文件被版本管理设为只读，请先签出再保存。",

            "The edit file could not be written. Your changes are still unsaved:\n{0}\n\n{1}\n\n" +
            "If version control keeps the file read-only, check it out first.",

            "編集ファイルに書き込めませんでした。変更はまだ保存されていません：\n{0}\n\n{1}\n\n" +
            "バージョン管理で読み取り専用になっている場合は、先にチェックアウトしてください。", path, reason);

        public static string DialogUndecodableBody(string mesh) => OutlineLocale.Fmt(
            "读不出「{0}」上的平滑法线，没有保存，改动仍在内存里。\n\n" +
            "常见原因是网格没有切线，却选了切线空间存储。请在模型导入设置里生成切线，或改用对象空间，" +
            "重新生成后再保存。",

            "The smooth normals on \"{0}\" cannot be read. Nothing was saved; the changes are still " +
            "in memory.\n\n" +
            "Usually the mesh has no tangents while tangent space storage is selected. Generate " +
            "tangents in the model import settings or switch to object space, then generate and " +
            "save again.",

            "「{0}」のスムース法線を読み取れないため、保存を中止しました。変更はメモリに残っています。\n\n" +
            "多くの場合、メッシュに接線がないのに接線空間での保存を選んでいることが原因です。モデルの" +
            "インポート設定で接線を生成するか、オブジェクト空間に切り替え、生成し直してから保存して" +
            "ください。", mesh);

        public static string DialogNothingToSaveBody => OutlineLocale.Pick(
            "这个模型的网格上没有平滑法线，编辑文件没有内容可存。\n\n" +
            "只做了「清除」的改动无法存进编辑文件，如需保留请用「另存为独立 Mesh」。",

            "The meshes of this model hold no smooth normals, so there is nothing to put in an edit " +
            "file.\n\n" +
            "Clearing a channel cannot be stored in an edit file. Use Duplicate to standalone Mesh " +
            "to keep such a change.",

            "このモデルのメッシュにはスムース法線がないため、編集ファイルに保存する内容がありません。\n\n" +
            "チャンネルのクリアだけの変更は編集ファイルに保存できません。残すには「独立した Mesh " +
            "として保存」を使ってください。");

        public static string LogEmptied(string path) => OutlineLocale.Fmt(
            "平滑法线已全部清除，编辑文件随之删除，模型恢复原样：{0}",
            "All smooth normals were cleared, so the edit file was deleted and the model is back to " +
            "its original state: {0}",
            "スムース法線がすべてクリアされたため、編集ファイルを削除し、モデルを元に戻しました：{0}", path);

        public static string RecordDamaged(string path, string mesh) => OutlineLocale.Fmt(
            "编辑文件里「{1}」的数据已损坏，已忽略：{0}",
            "The data of \"{1}\" in the edit file is damaged and was ignored: {0}",
            "編集ファイル内の「{1}」のデータが破損しているため無視しました：{0}", path, mesh);

        // ═══════════════════════════════════════════════════════════════
        //  导入时套回
        // ═══════════════════════════════════════════════════════════════
        public static string LogApplied(string model, int meshes, int points) => OutlineLocale.Fmt(
            "已按编辑文件处理「{0}」：{1} 个网格，套回 {2} 个点的手动方向。",
            "Applied the edit file to \"{0}\": {1} mesh(es), manual directions of {2} point(s) " +
            "restored.",
            "編集ファイルを「{0}」に適用しました：{1} 個のメッシュ、{2} 点の手動の方向を復元。",
            model, meshes, points);

        public static string LogMissed(string mesh, int missed, int total) => OutlineLocale.Fmt(
            "「{0}」有 {1} / {2} 个手动编辑过的点在新模型上找不到对应位置，没有套用。请检查这些部位。",
            "{1} of {2} manually edited point(s) of \"{0}\" have no matching position on the new " +
            "model and were not applied. Please check those areas.",
            "「{0}」の手動編集した {2} 点のうち {1} 点は、新しいモデルに対応する位置がなく適用されて" +
            "いません。該当する部分を確認してください。", mesh, missed, total);

        public static string LogMeshGone(string path, string mesh) => OutlineLocale.Fmt(
            "编辑文件里的网格「{1}」在模型中找不到，可能已改名或删除：{0}",
            "The mesh \"{1}\" in the edit file no longer exists in the model. It may have been " +
            "renamed or removed: {0}",
            "編集ファイル内のメッシュ「{1}」がモデルに見つかりません。名前の変更または削除の" +
            "可能性があります：{0}", path, mesh);

        public static string LogUnsavedLost(string meshes) => OutlineLocale.Fmt(
            "模型已重新导入，以下网格尚未保存的改动已被还原：{0}",
            "The model was reimported. Unsaved changes to these meshes were reverted: {0}",
            "モデルが再インポートされ、次のメッシュの未保存の変更は元に戻りました：{0}", meshes);

        // ═══════════════════════════════════════════════════════════════
        //  重新生成时保留
        // ═══════════════════════════════════════════════════════════════
        public static string DialogKeepTitle => OutlineLocale.Pick(
            "保留手动修改的法线？", "Keep manual normal edits?", "手動で編集した法線を残しますか？");

        public static string DialogKeepBody(string meshes) => OutlineLocale.Fmt(
            "以下网格的法线方向手动修改过：\n{0}\n\n" +
            "· 保留：重新计算其余的点，手动改过的点不变。\n" +
            "· 覆盖：全部重新计算，手动修改会丢失。\n\n" +
            "画好的描边强弱与深度偏移始终保留，之后也可用「还原本次修改」退回。",

            "The normal directions of these meshes were edited by hand:\n{0}\n\n" +
            "· Keep: recalculate the other points and leave the edited ones as they are.\n" +
            "· Overwrite: recalculate everything. The manual edits are lost.\n\n" +
            "Painted outline strength and depth offset are always kept, and Revert can take you " +
            "back afterwards.",

            "次のメッシュの法線の方向は手動で編集されています：\n{0}\n\n" +
            "· 残す：ほかの点だけを再計算し、手動で編集した点はそのままにします。\n" +
            "· 上書き：すべて再計算します。手動の編集は失われます。\n\n" +
            "塗ったアウトラインの強弱と深度オフセットは常に保持されます。生成後も「今回の変更を" +
            "元に戻す」で戻せます。", meshes);

        public static string BtnKeep => OutlineLocale.Pick("保留手动修改", "Keep edits", "編集を残す");

        // ═══════════════════════════════════════════════════════════════
        //  从其他网格套用
        // ═══════════════════════════════════════════════════════════════
        public static string FieldSource => OutlineLocale.Pick("编辑来源", "Edit source", "編集の取得元");

        public static string FieldSourceTooltip => OutlineLocale.Pick(
            "从另一个网格取得手动编辑，按位置套用到焦点网格上。\n" +
            "适合模型更新之后，把旧的独立 Mesh 上的编辑搬到新模型。",
            "Take the manual edits of another mesh and apply them to the focused mesh by position.\n" +
            "Useful after a model update, to move the edits from the old standalone Mesh to the " +
            "new model.",
            "別のメッシュの手動編集を、位置に基づいてフォーカス中のメッシュへ適用します。\n" +
            "モデルを更新したあと、以前の独立した Mesh の編集を新しいモデルへ移すときに便利です。");

        public static string BtnTransfer => OutlineLocale.Pick("套用编辑", "Apply edits", "編集を適用");

        public static string DialogTransferTitle => OutlineLocale.Pick(
            "无法套用编辑", "Cannot apply the edits", "編集を適用できません");

        public static string DialogNoEditsBody(string mesh) => OutlineLocale.Fmt(
            "在「{0}」上没有找到手动编辑。\n\n" +
            "如果它使用了别的存储方式，请先把工具窗口的存储设置改成与它一致，套用后再改回来。",

            "No manual edits were found on \"{0}\".\n\n" +
            "If it uses a different storage mode, set the storage options in the tool window to " +
            "match it first, and change them back after applying.",

            "「{0}」に手動編集が見つかりませんでした。\n\n" +
            "別の保存方式を使っている場合は、先にツールウィンドウの保存設定を同じにしてから" +
            "適用し、そのあと元に戻してください。", mesh);

        public static string DialogNoMatchBody(string from, string to) => OutlineLocale.Fmt(
            "「{0}」与「{1}」的顶点位置对不上，没有可以套用的点。两者需要是同一个模型的不同版本。",
            "The vertex positions of \"{0}\" and \"{1}\" do not match, so there is nothing to " +
            "apply. They must be versions of the same model.",
            "「{0}」と「{1}」の頂点位置が一致せず、適用できる点がありません。同じモデルの別" +
            "バージョンである必要があります。", from, to);

        public static string LogTransferred(string from, string to, int points) => OutlineLocale.Fmt(
            "已把「{0}」的手动编辑套用到「{1}」，其中方向 {2} 个点。改动尚未保存。",
            "Applied the manual edits of \"{0}\" to \"{1}\", including {2} edited direction(s). The " +
            "change is not saved yet.",
            "「{0}」の手動編集を「{1}」に適用しました（方向は {2} 点）。まだ保存されていません。",
            from, to, points);
    }
}
