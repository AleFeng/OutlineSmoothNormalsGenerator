using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 本次编辑器会话里各网格的状态：有没有未保存的改动、方向是否手动改过、数据是按什么设置写的，
    /// 以及「还原本次修改」用的快照。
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

        /// <summary>
        /// 改动之前的网格，供「还原本次修改」使用。
        ///
        /// 为什么不用 Undo：Undo.RecordObject 依赖 SerializedObject 差分，而网格几何存在打包的
        /// 原生数据块里，顶点数组的撤销并不可靠；对不可变的 FBX 导入子资产更是完全无能为力。
        ///
        /// 只还原本工具会写的通道（顶点色、切线、TEXCOORD），不碰顶点 / 三角形等几何数据。
        /// </summary>
        [Serializable]
        private class Snapshot
        {
            public Mesh Mesh;

            /// <summary>隐藏的副本。由引擎保管就能跨重新编译保留，不必把大数组逐个序列化。</summary>
            public Mesh Copy;

            /// <summary>当时的「手动改过」标记与写入设置，随数据一起退回。</summary>
            public List<string> ManualEdits;
            public bool HasConfig;
            public OutlineBakeConfig Config;

            /// <summary>抓快照时就已有未保存的改动。</summary>
            public bool WasDirty;
        }

        [SerializeField] private List<Mesh> dirty = new List<Mesh>();
        [SerializeField] private List<EditRecord> edits = new List<EditRecord>();
        [SerializeField] private List<ConfigRecord> configs = new List<ConfigRecord>();
        [SerializeField] private List<Snapshot> snapshots = new List<Snapshot>();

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
            => GetWritability(mesh, out string path) == MeshWritability.ImportedSubAsset &&
               OutlineEditFile.Load(path) is OutlineEditFile file &&
               file.Match(OutlineEditFile.MeshesOf(AssetDatabase.LoadAssetAtPath<GameObject>(path)))
                   .TryGetValue(mesh, out var record) ? record : null;

        // ─────────────────────────────────────────────────────────────
        //  还原快照
        // ─────────────────────────────────────────────────────────────
        /// <summary>
        /// 批量生成会一次改动多个网格，因此每个网格各存一份，还原时一起退回。
        /// </summary>
        public static bool HasSnapshots => instance.snapshots.Count > 0;

        /// <summary>改动网格之前调用。已有的会被覆盖：始终以最近一次改动之前的状态为准。</summary>
        public static void CaptureSnapshot(Mesh mesh)
        {
            DropSnapshots(m => m == mesh);

            var copy = Instantiate(mesh);
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.ClearBlendShapes();   // 用不到，却可能比网格本身还大

            var config = ConfigOf(mesh);
            instance.snapshots.Add(new Snapshot
            {
                Mesh = mesh, Copy = copy, ManualEdits = ManualEdits(mesh).ToList(),
                HasConfig = config.HasValue, Config = config.GetValueOrDefault(), WasDirty = IsDirty(mesh),
            });
        }

        /// <summary>作废符合条件的快照。原网格已不存在的一并清掉。</summary>
        public static void DropSnapshots(Predicate<Mesh> which)
        {
            foreach (var snap in instance.snapshots.FindAll(s => !s.Mesh || which(s.Mesh)))
            {
                instance.snapshots.Remove(snap);
                DestroyImmediate(snap.Copy);
            }
        }

        /// <summary>把所有有快照的网格退回去并清空快照，返回退回了哪些网格。</summary>
        public static List<Mesh> RestoreSnapshots()
        {
            var restored = new List<Mesh>();
            foreach (var snap in instance.snapshots)
            {
                var mesh = snap.Mesh;
                if (!mesh || !snap.Copy) continue;

                // 空数组即代表「该通道原本就没有数据」，赋回去正好清空。
                mesh.colors32 = snap.Copy.colors32;
                mesh.tangents = snap.Copy.tangents;
                for (int channel = 0; channel < 8; channel++) CopyUv(snap.Copy, mesh, channel);
                SetManualEdits(mesh, snap.ManualEdits);
                SetConfig(mesh, snap.HasConfig ? snap.Config : (OutlineBakeConfig?)null);

                // 退回后的数据是否与磁盘一致：当时本就没保存，或之后保存过（磁盘上是更新的
                // 版本），都仍需保存。一律当成「已保存」会让改动悄悄丢掉。
                EditorUtility.SetDirty(mesh);
                SetDirty(mesh, snap.WasDirty || !IsDirty(mesh));
                restored.Add(mesh);
            }
            DropSnapshots(_ => true);
            return restored;
        }

        /// <summary>
        /// 按原来的分量数复制一个 TEXCOORD 通道。
        ///
        /// 不能一律用 <c>SetUVs(i, List&lt;Vector4&gt;)</c>：Unity 严格按传入列表的类型设定该通道的
        /// 分量数，那样还原一次就会把每个非空 UV 通道统统撑成 4 分量 —— 包括 FBX 的主贴图 UV，
        /// 而且对 .asset 网格会直接落盘。分量数还是本工具识别 UV 里装的是什么的唯一线索。
        /// </summary>
        private static void CopyUv(Mesh from, Mesh to, int channel)
        {
            int dim = from.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord0 + channel);
            if (dim == 4) Copy<Vector4>(from.GetUVs, to.SetUVs);
            else if (dim == 3) Copy<Vector3>(from.GetUVs, to.SetUVs);
            else
            {
                // SetUVs 只有 2 / 3 / 4 分量的重载。1 分量按 2 分量写回，多一个恒为 0 的分量。
                if (dim == 1) Debug.LogWarning($"{LocLog.Prefix} {LocWindow.LogUvDimFallback(to.name, channel, dim)}", to);
                Copy<Vector2>(from.GetUVs, to.SetUVs);   // 空列表写回去正好清空
            }

            void Copy<T>(Action<int, List<T>> get, Action<int, List<T>> set)
            {
                var values = new List<T>();
                get(channel, values);
                set(channel, values);
            }
        }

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
            DropSnapshots(Affected);   // 顶点数都可能变了，不能再写回去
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
