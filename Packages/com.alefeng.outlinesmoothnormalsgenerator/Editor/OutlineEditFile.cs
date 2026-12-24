using System;
using System.Collections.Generic;
using System.IO;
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
        private const int CurrentVersion = 1;

        [Serializable]
        internal sealed class Record
        {
            /// <summary>模型里的网格名。</summary>
            public string mesh;
            public OutlineBakeConfig config;
            public OutlineEditSet edits;
        }

        [SerializeField] private int version = CurrentVersion;
        [SerializeField] private List<Record> meshes = new List<Record>();

        public static string PathFor(string modelPath) => modelPath + Extension;

        public Record Find(string meshName) => meshes.Find(r => r.mesh == meshName);

        /// <summary>有记录损坏、已被忽略。此时不能回写，否则那些内容会从磁盘上消失。</summary>
        public bool IsDamaged { get; private set; }

        public IEnumerable<Record> Records => meshes;
        public bool IsEmpty => meshes.Count == 0;

        public void Remove(string meshName) => meshes.RemoveAll(r => r.mesh == meshName);

        public void Set(Record record)
        {
            Remove(record.mesh);
            meshes.Add(record);
            meshes.Sort((a, b) => string.CompareOrdinal(a.mesh, b.mesh));   // 顺序固定，版本对比时差异最小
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
                Debug.LogWarning($"{LocLog.Prefix} {LocEditFile.RecordDamaged(path, bad.mesh)}");
                file.meshes.Remove(bad);
                file.IsDamaged = true;
            }
            return file;
        }

        public void Save(string modelPath) => File.WriteAllText(PathFor(modelPath), JsonUtility.ToJson(this, true));
    }
}
