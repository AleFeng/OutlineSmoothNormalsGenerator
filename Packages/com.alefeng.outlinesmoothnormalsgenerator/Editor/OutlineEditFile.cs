using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 编辑文件：与模型放在一起的 <c>模型名.fbx.osnedits</c>，记录模型里各网格的存储设置与手动
    /// 编辑。模型每次导入时由 <see cref="OutlineNormalsImportProcessor"/> 重新生成并套回，因此
    /// 模型文件更新后编辑不会丢，也不必另存独立 Mesh。
    ///
    /// 用普通文本文件而不是 ScriptableObject 资产：导入模型时只能依赖源文件，那一刻别的资产
    /// 可能还没导入（例如刚拉取的工程第一次打开），读磁盘文件则没有先后问题。
    /// </summary>
    [Serializable]
    internal sealed class OutlineEditFile
    {
        public const string Extension = ".osnedits";

        /// <summary>2：可能有同名网格的记录，1.10.0 只按名字查找，会套错；没有时仍写 1，旧版照常能读。</summary>
        private const int CurrentVersion = 2;

        [Serializable]
        internal sealed class Record
        {
            /// <summary>模型里的网格名。</summary>
            public string mesh;

            /// <summary>使用这个网格的物体在模型里的层级路径，用来区分同名网格。1.10.0 的文件里没有。</summary>
            public string path;

            /// <summary>保存时，模型里还有别的网格同名。</summary>
            public bool shared;

            public OutlineBakeConfig config;
            public OutlineEditSet edits;

            /// <summary>提示里用的名字，同名时带上路径才分得清是哪一个。</summary>
            public string Label => shared ? $"{mesh} ({path})" : mesh;
        }

        [SerializeField] private int version;
        [SerializeField] private List<Record> meshes = new List<Record>();

        public static string PathFor(string modelPath) => modelPath + Extension;

        /// <summary>有记录损坏、已被忽略。此时不能回写，否则那些内容会从磁盘上消失。</summary>
        public bool IsDamaged { get; private set; }

        public IEnumerable<Record> Records => meshes;
        public bool IsEmpty => meshes.Count == 0;

        public void Remove(Record record) => meshes.Remove(record);

        public void Add(Record record)
        {
            meshes.Add(record);
            // 顺序固定，版本对比时差异最小
            meshes = meshes.OrderBy(r => r.mesh, StringComparer.Ordinal).ThenBy(r => r.path, StringComparer.Ordinal).ToList();
        }

        /// <summary>模型里的全部网格，以及第一个使用它的物体的层级路径。</summary>
        public static List<(Mesh mesh, string path)> MeshesOf(GameObject model)
        {
            var users = model.GetComponentsInChildren<MeshFilter>(true).Select(f => (mesh: f.sharedMesh, f.transform))
                .Concat(model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => (mesh: r.sharedMesh, r.transform)));
            var seen  = new HashSet<Mesh>();
            return users.Where(u => u.mesh && seen.Add(u.mesh))
                        .Select(u => (u.mesh, AnimationUtility.CalculateTransformPath(u.transform, model.transform))).ToList();
        }

        /// <summary>
        /// 每个网格对应哪条记录。先看名字与路径；路径变了（改过层级，或旧文件里没有路径）时，名字
        /// 在保存时和现在都没有重复，才按名字对应 —— 同名的不去猜，套错比不套更糟。
        /// </summary>
        public Dictionary<Mesh, Record> Match(List<(Mesh mesh, string path)> model)
        {
            var result = new Dictionary<Mesh, Record>();
            foreach (var sameName in model.GroupBy(m => m.mesh.name))
            foreach (var (mesh, path) in sameName)
            {
                if (sameName.Count(m => m.path == path) > 1) continue;   // 连路径也相同，分不出是哪一个
                var record = meshes.Find(r => r.mesh == sameName.Key && r.path == path) ??
                             (sameName.Count() == 1 ? meshes.Find(r => r.mesh == sameName.Key && !r.shared) : null);
                if (record != null) result[mesh] = record;
            }
            return result;
        }

        /// <summary>读取模型旁的编辑文件。没有时返回 null；读不懂时提示并返回 null，不影响导入。</summary>
        public static OutlineEditFile Load(string modelPath)
        {
            string path = PathFor(modelPath);
            if (!File.Exists(path)) return null;

            OutlineEditFile file = null;
            try { file = JsonUtility.FromJson<OutlineEditFile>(File.ReadAllText(path)); }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{LocLog.Prefix} {LocEditFile.Unreadable(path)}\n{e.Message}");
                return null;
            }

            if (file == null || file.meshes == null || file.version > CurrentVersion)
            {
                Debug.LogWarning($"{LocLog.Prefix} {LocEditFile.Unreadable(path)}");
                return null;
            }
            foreach (var bad in file.meshes.FindAll(r => r.edits == null || !r.edits.IsValid()))
            {
                Debug.LogWarning($"{LocLog.Prefix} {LocEditFile.RecordDamaged(path, bad.Label)}");
                file.meshes.Remove(bad);
                file.IsDamaged = true;
            }
            return file;
        }

        public void Save(string modelPath)
        {
            version = meshes.Exists(r => r.shared) ? CurrentVersion : 1;
            File.WriteAllText(PathFor(modelPath), JsonUtility.ToJson(this, true));
        }
    }
}
