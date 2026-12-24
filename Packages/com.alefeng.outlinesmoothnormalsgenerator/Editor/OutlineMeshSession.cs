using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 本次编辑器会话里各网格的状态：有没有未保存的改动、方向是否手动改过、数据是按什么设置写的。
    ///
    /// 状态跟着【网格】走，不跟窗口走：切换选中对象、最大化 Scene 视图（会重建停靠的窗口）、
    /// 重新编译脚本之后都必须还在，否则用户会以为改动已经落盘。
    /// <see cref="ScriptableSingleton{T}"/> 不带 FilePath 时正好如此：跨重编译保留，不写磁盘。
    /// </summary>
    internal sealed class OutlineMeshSession : ScriptableSingleton<OutlineMeshSession>
    {
        [Serializable]
        private class EditRecord
        {
            public Mesh Mesh;
            public List<string> Keys;
        }

        [Serializable]
        private class ConfigRecord
        {
            public Mesh Mesh;
            public bool HasConfig;   // false = 本次会话里已清除，不能再去看编辑文件里的旧记录
            public OutlineBakeConfig Config;
        }

        [SerializeField] private List<Mesh> dirty = new List<Mesh>();
        [SerializeField] private List<EditRecord> edits = new List<EditRecord>();
        [SerializeField] private List<ConfigRecord> configs = new List<ConfigRecord>();

        public static bool IsDirty(Mesh mesh) => instance.dirty.Contains(mesh);

        public static void SetDirty(Mesh mesh, bool value)
        {
            instance.dirty.RemoveAll(m => !m || m == mesh);
            if (value) instance.dirty.Add(mesh);
        }

        /// <summary>
        /// 网格上的平滑法线是按什么设置写的。只知道本次会话里写过的，以及编辑文件里有记录的；
        /// 不知道、或已被清除时返回 null。
        /// </summary>
        public static OutlineBakeConfig? ConfigOf(Mesh mesh)
        {
            var record = instance.configs.Find(r => r.Mesh == mesh);
            if (record != null) return record.HasConfig ? record.Config : (OutlineBakeConfig?)null;
            return EditFileRecord(mesh)?.config;
        }

        /// <summary>传 null 表示网格上已没有平滑法线。</summary>
        public static void SetConfig(Mesh mesh, OutlineBakeConfig? config)
        {
            instance.configs.RemoveAll(r => !r.Mesh || r.Mesh == mesh);
            instance.configs.Add(new ConfigRecord
            {
                Mesh = mesh, HasConfig = config.HasValue, Config = config.GetValueOrDefault(),
            });
        }

        private static OutlineEditFile.Record EditFileRecord(Mesh mesh)
            => GetWritability(mesh, out string path) == MeshWritability.ImportedSubAsset
                ? OutlineEditFile.Load(path)?.Find(mesh.name) : null;

        // ─────────────────────────────────────────────────────────────
        //  模型重新导入
        // ─────────────────────────────────────────────────────────────
        /// <summary>有模型被重新导入，其中网格的内容已换成新的。参数是这些模型的资产路径。</summary>
        public static event Action<ICollection<string>> ModelsReimported;

        /// <summary>
        /// 重新导入沿用同一批 Mesh 对象、只换内容，之前记下的状态全部作废。正常保存之后的重新
        /// 导入不会走到「未保存」那一步；美术更新了模型、而改动还没保存时才会，必须让用户知道。
        /// </summary>
        public static void OnModelsImported(string[] paths)
        {
            var imported = new HashSet<string>(paths.Where(p => AssetImporter.GetAtPath(p) is ModelImporter));
            if (imported.Count == 0) return;

            bool Affected(Mesh m) => m && imported.Contains(AssetDatabase.GetAssetPath(m));
            var lost = instance.dirty.Where(Affected).Select(m => m.name).ToList();
            if (lost.Count > 0)
                Debug.LogWarning($"{LocLog.Prefix} {LocEditFile.LogUnsavedLost(string.Join(", ", lost))}");

            instance.dirty.RemoveAll(Affected);
            instance.edits.RemoveAll(r => Affected(r.Mesh));
            instance.configs.RemoveAll(r => Affected(r.Mesh));
            ModelsReimported?.Invoke(imported);
        }

        // ─────────────────────────────────────────────────────────────
        //  「手动改过方向」标记
        // ─────────────────────────────────────────────────────────────
        private const string LabelPrefix = "OSN-Edited-";

        /// <summary>
        /// 手动改过方向的存储位置（如 BA / Tangent / UV1），重新生成会覆盖它们时要先提醒。
        ///
        /// 独立 .asset 的标记随时同步成资产标签（存于 .meta）：网格可能由 Ctrl+S 等途径落盘，
        /// 不能等到点本工具的「保存」才写。重启 Unity、换人打开后仍会提醒。模型里的网格则看
        /// 编辑文件里有没有记录。
        /// </summary>
        public static IReadOnlyCollection<string> ManualEdits(Mesh mesh)
        {
            var record = instance.edits.Find(r => r.Mesh == mesh);
            if (record != null) return record.Keys;

            var keys = new List<string>();
            if (GetWritability(mesh, out _) == MeshWritability.Writable)
                foreach (string label in AssetDatabase.GetLabels(mesh))
                    if (TryParseLabel(mesh, label, out string key)) keys.Add(key);
            if (EditFileRecord(mesh) is OutlineEditFile.Record saved && saved.edits.EditedCount > 0)
                keys.Add(saved.config.DirectionKey);
            Store(mesh, keys);
            return keys;
        }

        public static void SetManualEdits(Mesh mesh, IEnumerable<string> keys)
        {
            var list = keys.Distinct().ToList();
            Store(mesh, list);

            // 模型文件里的网格反正存不下来，只写独立 .asset。
            if (GetWritability(mesh, out _) != MeshWritability.Writable) return;
            var labels = AssetDatabase.GetLabels(mesh);
            var next   = labels.Where(l => !TryParseLabel(mesh, l, out _))
                               .Concat(list.Select(k => LabelPrefix + k + LabelSuffix(mesh))).ToArray();
            if (!next.OrderBy(l => l).SequenceEqual(labels.OrderBy(l => l))) AssetDatabase.SetLabels(mesh, next);
        }

        private static void Store(Mesh mesh, List<string> keys)
        {
            instance.edits.RemoveAll(r => !r.Mesh || r.Mesh == mesh);
            instance.edits.Add(new EditRecord { Mesh = mesh, Keys = keys });
        }

        /// <summary>标签属于整个资产文件；一个文件里存了多个网格时，用后缀区分是哪一个的。</summary>
        private static string LabelSuffix(Mesh mesh)
            => !AssetDatabase.IsMainAsset(mesh) &&
               AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out _, out long id) ? $".{id}" : "";

        private static bool TryParseLabel(Mesh mesh, string label, out string key)
        {
            key = null;
            if (!label.StartsWith(LabelPrefix)) return false;
            string body = label.Substring(LabelPrefix.Length);
            int    dot  = body.IndexOf('.');
            if ((dot < 0 ? "" : body.Substring(dot)) != LabelSuffix(mesh)) return false;
            key = dot < 0 ? body : body.Substring(0, dot);
            return true;
        }

        // ─────────────────────────────────────────────────────────────
        //  网格可写性
        // ─────────────────────────────────────────────────────────────
        public enum MeshWritability
        {
            /// <summary>独立 .asset，写入后可以真正保存。</summary>
            Writable,
            /// <summary>由模型导入器（.fbx 等）生成的子资产：写入不会持久化。</summary>
            ImportedSubAsset,
            /// <summary>Unity 内置资源（Cube/Sphere 等），只读。</summary>
            BuiltIn,
            /// <summary>运行时生成、尚未存盘的网格。</summary>
            NotAnAsset,
        }

        /// <summary>
        /// 判断网格能否真正被保存。
        ///
        /// ⚠ 关键点：对 .fbx 里的网格，AssetDatabase.GetAssetPath 会返回一个
        ///   【非空】路径，但那是不可变的导入子资产 —— SaveAssetIfDirty 对它
        ///   是空操作，数据会在下次重导入时被源文件重新生成而丢失。
        ///   仅凭路径非空就报告「保存成功」，正是此前谎报的根源。
        /// </summary>
        public static MeshWritability GetWritability(Mesh mesh, out string path)
        {
            path = AssetDatabase.GetAssetPath(mesh);

            if (string.IsNullOrEmpty(path))
                return MeshWritability.NotAnAsset;

            // 内置资源位于 Library/unity default resources 之类，不在 Assets/ 下。
            if (!path.StartsWith("Assets/"))
                return MeshWritability.BuiltIn;

            if (AssetImporter.GetAtPath(path) is ModelImporter)
                return MeshWritability.ImportedSubAsset;

            return MeshWritability.Writable;
        }
    }
}
