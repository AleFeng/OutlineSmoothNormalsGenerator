using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using DepthChannel = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.DepthChannel;
using StorageMode = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.StorageMode;
using StrengthChannel = OutlineSmoothNormalsGenerator.OutlineSmoothNormalsGeneratorWindow.StrengthChannel;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 法线编辑舞台：像 Prefab 模式一样，让 Scene 视图只显示正在编辑的模型。
    ///
    /// 用独立舞台而不是在用户场景里就地编辑：不会弄脏场景、不会误选其他物体，Project 里
    /// 的模型资产也能编辑；而且始终用绑定姿势，不必反算骨骼动画。
    ///
    /// 编辑只作用于临时网格副本，点「应用」才写回原网格。副本按当前存储设置实时编码，
    /// 所以看到的描边就是最终效果，包括 8-bit 量化误差。
    /// </summary>
    internal sealed class OutlineNormalEditStage : PreviewSceneStage
    {
        /// <summary>进入舞台所需的一切，由工具窗口填好。</summary>
        internal struct Request
        {
            public OutlineSmoothNormalsGeneratorWindow Window;
            public Object TargetSource;
            public Mesh Mesh;
            public Matrix4x4 Matrix;

            /// <summary>写到哪、怎么写 —— 进入时从工具窗口取一次，编辑期间不变。</summary>
            public OutlineBakeConfig Config;

            /// <summary>
            /// 已知通道里就是（手动改过的）平滑法线，不必再猜 —— 翻转、指向目标之后方向可以朝里，
            /// 靠「大多朝外」去猜会误判成没有数据。
            /// </summary>
            public bool TrustExisting;

            /// <summary>忽略网格上已有的强弱，从满宽开始。</summary>
            public bool ResetStrength;

            /// <summary>忽略网格上已有的深度偏移，从不偏移开始。</summary>
            public bool ResetDepth;

            /// <summary>一起显示、但不可编辑的其他网格。</summary>
            public List<(Mesh mesh, Matrix4x4 matrix)> Context;

            /// <summary>预览材质，所有权移交给舞台。</summary>
            public Material BaseMaterial, OutlineMaterial;
        }

        /// <summary>正在编辑时返回舞台，否则为 null。</summary>
        public static OutlineNormalEditStage Current => StageUtility.GetCurrentStage() as OutlineNormalEditStage;

        private static readonly int PropStrengthSource = Shader.PropertyToID("_OutlineStrengthSrc");

        private Request _request;
        private Mesh _workingMesh;
        private Mesh _heatmapMesh;
        private MeshRenderer _heatmap;
        private Material _heatmapMaterial;
        private Mesh _colliderMesh;   // 独立一份：反复改写 _workingMesh 会让碰撞体每次重新烘焙
        private readonly List<GameObject> _contextObjects = new List<GameObject>();
        private bool _applied;
        private bool _opened;

        private Vector3[] _sourceVertices;   // 进入时的顶点，应用前用来确认网格没被重新导入

        // 每个顶点的初始数据。没改过的点写回时原样使用，不受归并取平均的影响。
        private Vector3[] _vertexDirections;
        private float[]   _vertexDepth;
        private int[]     _vertexToPoint;
        private int[][]   _neighbors;
        private Vector3[] _initialDirections;
        private float[]   _initialDepth;

        /// <summary>开始画之前的强弱：网格上原有的，或所选遮罩贴图里的。</summary>
        private sealed class StrengthSource { public float[] Vertices, Points; }

        private StrengthSource _meshStrength;
        private readonly Dictionary<Texture2D, StrengthSource> _maskStrength = new Dictionary<Texture2D, StrengthSource>();
        private StrengthSource InitialStrength => Data.Mask ? _maskStrength[Data.Mask] : _meshStrength;

        /// <summary>
        /// 临时网格的存储设置。原网格没地方放强弱时，借一个空着的顶点色通道，画在贴图上的强弱才看得到。
        /// </summary>
        private OutlineBakeConfig _workingConfig;

        public OutlineNormalEditData Data { get; private set; }
        public OutlineNormalEditView View { get; private set; }
        public OutlineNormalEditTool Tool { get; private set; }
        public OutlineBakeConfig Settings => _request.Config;
        public Material OutlineMaterial => _request.OutlineMaterial;
        public string MeshName => _request.Mesh ? _request.Mesh.name : "";

        /// <summary>点的世界坐标，舞台里不会变。</summary>
        public Vector3[] Positions { get; private set; }

        /// <summary>自动计算的平滑法线，「重置」用。</summary>
        public Vector3[] CalculatedDirections { get; private set; }

        public int PointCount => Positions.Length;

        /// <summary>对象空间方向 → 世界方向的旋转。</summary>
        public Quaternion Rotation { get; private set; }

        public Bounds Bounds { get; private set; }

        /// <summary>起始方向取自网格已有数据；false = 没有可用数据，改为自动计算。</summary>
        public bool StartedFromMesh { get; private set; }

        /// <summary>方向存顶点色且没选强弱通道时，网格上没有地方可放强弱。</summary>
        private bool MeshHoldsStrength =>
            Settings.Strength != StrengthChannel.WithNormal || Settings.Mode != StorageMode.VertexColor;

        public bool CanEditStrength => Data.ToMask ? Data.Mask : MeshHoldsStrength;

        /// <summary>选了深度偏移通道才能画。</summary>
        public bool CanEditDepth => Settings.Depth != DepthChannel.Off;

        public bool DirectionChanged { get; private set; }
        public bool StrengthChanged  { get; private set; }
        public bool DepthChanged     { get; private set; }
        public bool HasChanges => DirectionChanged || StrengthChanged || DepthChanged;

        #region 进入与退出

        /// <summary>进入编辑。网格数据无法处理时返回 false，不切换舞台。</summary>
        public static bool Open(Request request)
        {
            var stage = CreateInstance<OutlineNormalEditStage>();
            stage.hideFlags = HideFlags.HideAndDontSave;
            stage.name      = request.Mesh.name;
            stage._request  = request;
            // 不清掉当前所在的 Prefab 舞台，退出编辑后回到那里，它里面的组件才能继续回填。
            if (stage.Prepare()) StageUtility.GoToStage(stage, false);
            if (Current != stage)
            {
                // 数据无法处理，或用户在「保存 Prefab」对话框里取消了切换。
                stage.ReleaseObjects();
                if (stage) DestroyImmediate(stage);
                return false;
            }

            var view = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView
                                                     : EditorWindow.GetWindow<SceneView>();
            view.Focus();
            // 从模型正面（+Z）略偏上看过去，而不是沿用主场景里碰巧的视角。
            view.LookAt(stage.Bounds.center, Quaternion.Euler(12f, 200f, 0f), stage.Bounds.extents.magnitude * 1.1f,
                        false, true);
            return true;
        }

        /// <summary>读取并整理网格数据。</summary>
        private bool Prepare()
        {
            NormalizeMatrices();

            var mesh               = _request.Mesh;
            _workingMesh           = Instantiate(mesh);
            _workingMesh.name      = mesh.name;
            _workingMesh.hideFlags = HideFlags.HideAndDontSave;

            // 在副本上算：网格没有法线时 Calculate 会就地补一份，不能动到原网格。
            var calculated = OutlineSmoothNormalsCalculator.Calculate(_workingMesh, Settings.MergeTolerance);
            if (calculated == null || calculated.Length == 0) return false;   // 原因已由 Calculate 打印

            var decoded = Settings.Decode(mesh);
            StartedFromMesh   = decoded != null &&
                                (_request.TrustExisting || LooksLikeSmoothNormals(decoded, calculated));
            _vertexDirections = StartedFromMesh ? decoded : calculated;
            _vertexDepth      = _request.ResetDepth
                ? new float[mesh.vertexCount] : Settings.ReadDepth(mesh);

            var vertices   = _sourceVertices = mesh.vertices;
            _vertexToPoint = OutlineSmoothNormalsCalculator.BuildPointMap(vertices, Settings.MergeTolerance, out int count);

            Positions            = new Vector3[count];
            CalculatedDirections = new Vector3[count];
            _initialDirections   = new Vector3[count];
            var seen             = new bool[count];
            for (int v = 0; v < vertices.Length; v++)
            {
                int p = _vertexToPoint[v];
                if (!seen[p]) Positions[p] = _request.Matrix.MultiplyPoint3x4(vertices[v]);
                seen[p] = true;
                CalculatedDirections[p]  = calculated[v];   // 同一点上的计算结果本就相同
                _initialDirections[p]   += _vertexDirections[v];
            }
            for (int p = 0; p < count; p++)
                _initialDirections[p] = _initialDirections[p].sqrMagnitude > 1e-8f
                    ? _initialDirections[p].normalized : CalculatedDirections[p];

            _initialDepth = AveragePerPoint(_vertexDepth);
            _meshStrength = ToSource(_request.ResetStrength ? StorageWriter.FullStrength(mesh.vertexCount) : Settings.ReadStrength(mesh));

            _workingConfig = Settings;
            if (!MeshHoldsStrength)
            {
                int direction = (int)StrengthChannel.R + (int)Settings.VcChannel;   // 方向占用相邻的两个通道
                for (var channel = StrengthChannel.R; channel <= StrengthChannel.A; channel++)
                    if ((int)channel != direction && (int)channel != direction + 1 && (int)channel != (int)Settings.Depth)
                        _workingConfig.Strength = channel;
            }

            Rotation = _request.Matrix.rotation;
            Bounds   = GeometryUtility.CalculateBounds(Positions, Matrix4x4.identity);

            Data            = CreateInstance<OutlineNormalEditData>();
            Data.hideFlags  = HideFlags.HideAndDontSave;
            Data.Directions = (Vector3[])_initialDirections.Clone();
            Data.Strength   = (float[])_meshStrength.Points.Clone();
            Data.Depth      = (float[])_initialDepth.Clone();
            Data.Selected   = new bool[count];

            View = new OutlineNormalEditView(this);
            Tool = new OutlineNormalEditTool(this);
            return true;
        }

        /// <summary>
        /// 世界方向与对象空间方向之间只用一个旋转换算，这要求矩阵只含旋转与等比缩放。镜像、
        /// 非等比缩放、切变时改为按网格自身的坐标显示（其他网格换算到同一坐标系）：朝向可能
        /// 与场景里不同，但看到的、改到的方向一定是对的。
        /// </summary>
        private void NormalizeMatrices()
        {
            if (IsRotationAndUniformScale(_request.Matrix)) return;

            var toMesh = Mathf.Abs(_request.Matrix.determinant) > 1e-12f ? _request.Matrix.inverse : Matrix4x4.zero;
            _request.Matrix  = Matrix4x4.identity;
            _request.Context = _request.Context.ConvertAll(c => (c.mesh, toMesh * c.matrix));
        }

        private static bool IsRotationAndUniformScale(Matrix4x4 m)
        {
            Vector3 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2);
            float scale = x.magnitude, tolerance = scale * 1e-3f;
            return scale > 1e-6f && m.determinant > 0f &&
                   Mathf.Abs(y.magnitude - scale) < tolerance && Mathf.Abs(z.magnitude - scale) < tolerance &&
                   Mathf.Abs(Vector3.Dot(x, y)) < tolerance * scale &&
                   Mathf.Abs(Vector3.Dot(x, z)) < tolerance * scale &&
                   Mathf.Abs(Vector3.Dot(y, z)) < tolerance * scale;
        }

        /// <summary>
        /// 解码结果像不像平滑法线。通道里可能是 AO、贴图 UV 等，照样解得出方向，只是与表面
        /// 无关；而平滑法线（哪怕手动改过）绝大多数仍朝外。对不上就当作没有可用数据。
        /// </summary>
        private static bool LooksLikeSmoothNormals(Vector3[] decoded, Vector3[] reference)
        {
            if (decoded == null || decoded.Length != reference.Length) return false;
            int outward = 0;
            for (int i = 0; i < decoded.Length; i++)
                if (Vector3.Dot(decoded[i], reference[i]) > 0f) outward++;
            return outward > decoded.Length * 0.7f;
        }

        protected override bool OnOpenStage()
        {
            if (!base.OnOpenStage()) return false;
            _opened = true;

            BuildScene();
            DataChanged();

            SceneView.duringSceneGui             += OnSceneGUI;
            Undo.undoRedoPerformed               += DataChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;

            // 重载脚本会丢掉所有未应用的编辑，推迟到退出编辑之后。必须与 OnCloseStage 成对。
            EditorApplication.LockReloadAssemblies();
            Tools.hidden = true;
            return true;
        }

        protected override void OnCloseStage()
        {
            try
            {
                if (_opened)
                {
                    _opened = false;
                    SceneView.duringSceneGui               -= OnSceneGUI;
                    Undo.undoRedoPerformed                 -= DataChanged;
                    EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                    EditorApplication.UnlockReloadAssemblies();
                    Tools.hidden = false;

                    // 从面包屑等入口离开时拦不住，只能问要不要留下改动。
                    if (!_applied && HasChanges &&
                        EditorUtility.DisplayDialog(LocNormalEdit.DialogLeaveTitle, LocNormalEdit.DialogLeaveBody(MeshName),
                                                    LocNormalEdit.BtnApply, LocNormalEdit.BtnDiscard))
                        WriteBack(leaving: true);
                }
            }
            finally
            {
                // 写回失败也必须收尾，否则预览场景和临时对象会一直留着。
                ReleaseObjects();
                base.OnCloseStage();
            }
        }

        private void ReleaseObjects()
        {
            if (Data)
            {
                Undo.ClearUndo(Data);
                DestroyImmediate(Data);
            }
            View?.Dispose();
            View = null;
            if (_workingMesh)             DestroyImmediate(_workingMesh);
            if (_colliderMesh)            DestroyImmediate(_colliderMesh);
            if (_heatmapMesh)             DestroyImmediate(_heatmapMesh);
            if (_heatmapMaterial)         DestroyImmediate(_heatmapMaterial);
            if (_request.BaseMaterial)    DestroyImmediate(_request.BaseMaterial);
            if (_request.OutlineMaterial) DestroyImmediate(_request.OutlineMaterial);
        }

        /// <summary>写回原网格并退出；写不回去时留在编辑里，由用户决定放弃。</summary>
        public void ApplyAndClose()
        {
            if (WriteBack()) StageUtility.GoBackToPreviousStage();
        }

        /// <summary>退出；有未应用的改动时先问。</summary>
        public void RequestClose()
        {
            if (HasChanges)
            {
                // 0 = 应用，1 = 继续编辑（关掉对话框也算），2 = 放弃
                int choice = EditorUtility.DisplayDialogComplex(
                    LocNormalEdit.DialogLeaveTitle, LocNormalEdit.DialogLeaveBody(MeshName),
                    LocNormalEdit.BtnApply, LocNormalEdit.BtnKeepEditing, LocNormalEdit.BtnDiscard);
                if (choice == 1) return;
                if (choice == 0 && !WriteBack()) return;
                _applied = true;   // 已经答复过，OnCloseStage 不再问
            }
            StageUtility.GoBackToPreviousStage();
        }

        /// <summary>
        /// 写回原网格与遮罩贴图。写不进去时提示并返回 false，由调用者留在编辑里。
        /// </summary>
        /// <param name="leaving">已经在离开，留不下来：贴图写不进去时只能当场重试，或放弃贴图、只写网格。</param>
        private bool WriteBack(bool leaving = false)
        {
            // 重新导入通常沿用同一个 Mesh 对象、只换内容，照旧的顶点下标写回会写乱。
            if (!_request.Mesh || !_request.Mesh.vertices.SequenceEqual(_sourceVertices))
            {
                EditorUtility.DisplayDialog(LocNormalEdit.DialogMeshChangedTitle, LocNormalEdit.DialogMeshChangedBody,
                                            LocWindow.BtnOk);
                return false;
            }
            if (Data.ToMask && StrengthChanged && !WriteMask(leaving) && !leaving) return false;
            _applied = true;

            // 没有编辑也可能需要写：方向来自自动计算，或强弱要重置、要从「没画过」设成满宽。
            bool writeDirection = DirectionChanged || !StartedFromMesh;
            bool writeStrength  = StrengthChanged && !Data.ToMask || _request.ResetStrength ||
                                  Settings.Strength != StrengthChannel.WithNormal &&
                                  StorageWriter.IsStrengthUnpainted(_request.Mesh, Settings.Strength);
            bool writeDepth     = DepthChanged || _request.ResetDepth ||
                                  StorageWriter.IsDepthUnpainted(_request.Mesh, Settings.Depth);
            if (!writeDirection && !writeStrength && !writeDepth) return true;

            // 编辑期间工具窗口可能已被关掉（最大化 Scene 视图也会重建它），需要时重新打开。
            var window = _request.Window
                ? _request.Window
                : OutlineSmoothNormalsGeneratorWindow.ReopenForEdit(_request.TargetSource, _request.Mesh, Settings);

            window.ApplyNormalEdit(_request.Mesh, writeDirection, DirectionChanged, mesh =>
            {
                if (mesh.normals.Length != mesh.vertexCount) mesh.normals = _workingMesh.normals;   // 与「生成」一致
                if (writeDirection) Settings.WriteDirections(mesh, VertexDirections());
                Settings.WriteStrength(mesh, Data.ToMask ? _meshStrength.Vertices : VertexStrength());
                Settings.WriteDepth(mesh, VertexDepth());
            });
            return true;
        }

        /// <summary>把画的强弱写进所选的遮罩贴图。写不进去时提示并返回 false。</summary>
        private bool WriteMask(bool canRetry)
        {
            var    strength = VertexStrength();
            string path     = AssetDatabase.GetAssetPath(Data.Mask);
            try { OutlineStrengthTexture.Paint(Data.Mask, _workingMesh.uv, _workingMesh.triangles, InitialStrength.Vertices, strength); }
            // 编辑期间贴图被删掉时路径为空，是 ArgumentException。
            catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException || e is System.ArgumentException)
            {
                if (canRetry)
                    return EditorUtility.DisplayDialog(LocNormalEdit.DialogMaskFailedTitle,
                                                       LocNormalEdit.DialogMaskRetryBody(path, e.Message),
                                                       LocNormalEdit.BtnRetry, LocNormalEdit.BtnSkipMask) && WriteMask(true);
                EditorUtility.DisplayDialog(LocNormalEdit.DialogMaskFailedTitle,
                                            LocNormalEdit.DialogMaskFailedBody(path, e.Message), LocWindow.BtnOk);
                return false;
            }
            Debug.Log($"{LocLog.Prefix} {LocNormalEdit.LogMaskPainted(path)}", Data.Mask);
            WarnMaskMismatch(Data.Mask, strength);
            return true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode) return;
            EditorApplication.isPlaying = false;
            if (SceneView.lastActiveSceneView)
                SceneView.lastActiveSceneView.ShowNotification(new GUIContent(LocNormalEdit.NotifyExitBeforePlay));
        }

        protected override GUIContent CreateHeaderContent()
            => new GUIContent($"{LocNormalEdit.Title} · {MeshName}");
        #endregion

        #region 场景内容

        private void BuildScene()
        {
            AddRenderer("Base", _workingMesh, _request.Matrix, _request.BaseMaterial);
            var outline = AddRenderer("Outline", _workingMesh, _request.Matrix, _request.OutlineMaterial);
            if (_workingConfig.Strength != Settings.Strength)
            {
                // 只对正在编辑的网格生效：材质还要画其他网格，它们的那个通道里没有强弱。
                var block = new MaterialPropertyBlock();
                block.SetFloat(PropStrengthSource, (float)_workingConfig.Strength);
                outline.SetPropertyBlock(block);
            }
            foreach (var (mesh, matrix) in _request.Context)
            {
                _contextObjects.Add(AddRenderer(mesh.name, mesh, matrix, _request.BaseMaterial).gameObject);
                // 没生成过平滑法线的网格，解出来的方向是乱的，画描边只会干扰。
                if (LooksLikeSmoothNormals(Settings.Decode(mesh), mesh.normals))
                    _contextObjects.Add(AddRenderer(mesh.name + " Outline", mesh, matrix, _request.OutlineMaterial).gameObject);
            }
            ShowContext = false;   // 默认隐藏：头发、衣服往往正好挡住要编辑的部位

            _heatmapMesh           = Instantiate(_workingMesh);
            _heatmapMesh.hideFlags = HideFlags.HideAndDontSave;
            _heatmapMaterial       = OutlineNormalEditView.CreateColoredMaterial();
            _heatmapMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Back);
            _heatmapMaterial.SetFloat("_ZBias", -1f);   // 与模型表面重合，拉近一点免得闪烁
            _heatmap         = AddRenderer("Heatmap", _heatmapMesh, _request.Matrix, _heatmapMaterial);
            _heatmap.enabled = false;

            // 用来判断点有没有被模型挡住、笔刷落在哪里；在舞台自己的物理场景里，不影响用户场景。
            _colliderMesh = Instantiate(_workingMesh);
            _colliderMesh.hideFlags = HideFlags.HideAndDontSave;
            var collider = CreateObject("Collider");
            ApplyMatrix(collider.transform, _request.Matrix);
            collider.AddComponent<MeshCollider>().sharedMesh = _colliderMesh;
            Physics.SyncTransforms();

            // 主光 + 背面补光，不依赖场景的环境光设置，暗面也看得清。
            AddLight(1.1f, Quaternion.Euler(50f, -30f, 0f));
            AddLight(0.5f, Quaternion.Euler(-30f, 150f, 0f));
        }

        private void AddLight(float intensity, Quaternion rotation)
        {
            var light = CreateObject("Light").AddComponent<Light>();
            light.type               = LightType.Directional;
            light.intensity          = intensity;
            light.transform.rotation = rotation;
            // 平行光与位置无关；放到远处，免得它的图标挡在模型前面。
            light.transform.position = Bounds.center + Vector3.up * (Bounds.size.magnitude * 1000f);
        }

        public bool HasContext => _contextObjects.Count > 0;

        /// <summary>是否显示其他勾选的网格作参照。</summary>
        public bool ShowContext
        {
            get => HasContext && _contextObjects[0].activeSelf;
            set { foreach (var go in _contextObjects) go.SetActive(value); }
        }

        private GameObject CreateObject(string objectName)
        {
            var go = new GameObject(objectName) { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }

        private static void ApplyMatrix(Transform transform, Matrix4x4 matrix)
        {
            transform.SetPositionAndRotation(matrix.GetPosition(), matrix.rotation);
            transform.localScale = matrix.lossyScale;
        }

        internal MeshRenderer AddRenderer(string objectName, Mesh mesh, Matrix4x4 matrix, Material material)
        {
            var go = CreateObject(objectName);
            ApplyMatrix(go.transform, matrix);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            return renderer;
        }

        private void OnSceneGUI(SceneView view)
        {
            View.Draw();
            Tool.OnSceneGUI(view);
        }

        /// <summary>从当前相机看，该点是否没有被模型挡住。</summary>
        public bool IsPointVisible(int point)
        {
            if (View.XRay) return true;

            // 射线直接取「相机 → 点」，不经屏幕坐标：取整误差会让轮廓边上的点被误判为挡住。
            var     cam      = Camera.current;
            Vector3 target   = Positions[point];
            float   size     = Bounds.size.magnitude;
            Vector3 origin   = cam.orthographic ? target - cam.transform.forward * (size * 2f) : cam.transform.position;
            Vector3 toTarget = target - origin;
            float   distance = toTarget.magnitude - size * 0.002f;   // 点就在表面上，留一点余量
            return distance <= 0f || !scene.GetPhysicsScene().Raycast(origin, toTarget.normalized, distance);
        }

        /// <summary>每个点的相邻点，用到才算。</summary>
        public int[][] Neighbors
            => _neighbors ??= OutlineNormalOps.BuildNeighbors(_colliderMesh.triangles, _vertexToPoint, PointCount);

        /// <summary>鼠标位置打到模型表面的哪里。</summary>
        public bool Raycast(Vector2 gui, out RaycastHit hit)
        {
            var ray = HandleUtility.GUIPointToWorldRay(gui);
            return scene.GetPhysicsScene().Raycast(ray.origin, ray.direction, out hit);
        }

        /// <summary>热力图：画强弱或深度偏移时叠在模型上，蓝 = 0，红 = 1。</summary>
        public bool ShowHeatmap
        {
            get => _heatmap && _heatmap.enabled;
            set
            {
                if (!_heatmap) return;
                _heatmap.enabled = value;
                if (value) UpdateHeatmap();
                SceneView.RepaintAll();
            }
        }

        private void UpdateHeatmap()
        {
            var values = Tool.Mode == OutlineEditMode.Depth ? VertexDepth() : VertexStrength();
            var colors = new Color[values.Length];
            for (int v = 0; v < colors.Length; v++)
            {
                colors[v]   = Color.HSVToRGB((1f - values[v]) * 0.66f, 1f, 1f);
                colors[v].a = 0.55f;
            }
            _heatmapMesh.colors = colors;
        }
        #endregion

        #region 数据

        /// <summary>改动 <see cref="Data"/> 之前调用，之后调 <see cref="DataChanged"/>。</summary>
        public void RecordUndo(string label) => Undo.RegisterCompleteObjectUndo(Data, label);

        /// <summary>数据变了（编辑、撤销、重做）：重新编码临时网格并刷新显示。</summary>
        public void DataChanged()
        {
            if (!Data) return;

            DirectionChanged = StrengthChanged = DepthChanged = false;
            var initialStrength = InitialStrength.Points;
            for (int p = 0; p < PointCount; p++)
            {
                DirectionChanged |= Data.Directions[p] != _initialDirections[p];
                StrengthChanged  |= Data.Strength[p]   != initialStrength[p];
                DepthChanged     |= Data.Depth[p]      != _initialDepth[p];
            }

            _workingConfig.WriteDirections(_workingMesh, VertexDirections());
            _workingConfig.WriteStrength(_workingMesh, VertexStrength());
            _workingConfig.WriteDepth(_workingMesh, VertexDepth());
            ShowHeatmap = Tool.CanPaint;   // 切换画到哪里、撤销切换之后，能不能画会变
            SelectionChanged();
        }

        /// <summary>只有选区变了：不必重新编码网格。</summary>
        public void SelectionChanged()
        {
            Tool.Refresh();
            View.Invalidate();
            SceneView.RepaintAll();
        }

        private Vector3[] VertexDirections()
        {
            var result = new Vector3[_vertexToPoint.Length];
            for (int v = 0; v < result.Length; v++)
            {
                int p = _vertexToPoint[v];
                result[v] = Data.Directions[p] == _initialDirections[p] ? _vertexDirections[v] : Data.Directions[p];
            }
            return result;
        }

        private float[] VertexStrength() => ToVertices(Data.Strength, InitialStrength.Points, InitialStrength.Vertices);
        private float[] VertexDepth()    => ToVertices(Data.Depth, _initialDepth, _vertexDepth);

        private float[] ToVertices(float[] points, float[] initialPoints, float[] initialVertices)
        {
            var result = new float[_vertexToPoint.Length];
            for (int v = 0; v < result.Length; v++)
            {
                int p = _vertexToPoint[v];
                result[v] = points[p] == initialPoints[p] ? initialVertices[v] : points[p];
            }
            return result;
        }

        private StrengthSource ToSource(float[] vertices) => new StrengthSource { Vertices = vertices, Points = AveragePerPoint(vertices) };

        /// <summary>一个点上有多个顶点（如 UV 接缝两侧）时取平均。</summary>
        private float[] AveragePerPoint(float[] vertices)
        {
            var sum     = new float[PointCount];
            var members = new int[PointCount];
            for (int v = 0; v < vertices.Length; v++)
            {
                sum[_vertexToPoint[v]] += vertices[v];
                members[_vertexToPoint[v]]++;
            }
            for (int p = 0; p < sum.Length; p++) sum[p] /= members[p];
            return sum;
        }

        /// <summary>
        /// 能不能使用遮罩贴图：要有贴图 UV。平滑法线存在 TEXCOORD0 时，那里已经不是贴图 UV 了。
        /// </summary>
        public bool HasTextureUv => _workingMesh.uv.Length == _workingMesh.vertexCount &&
                                    !(Settings.Mode == StorageMode.UV && Settings.UvChannel == 0);

        /// <summary>把当前强弱导出成遮罩贴图。</summary>
        public Texture2D ExportStrength(string projectPath, int size)
        {
            var strength = VertexStrength();
            var pixels   = OutlineStrengthTexture.Rasterize(_workingMesh.uv, _workingMesh.triangles, strength, size);
            var texture  = OutlineStrengthTexture.Save(pixels, size, projectPath);
            Debug.Log($"{LocLog.Prefix} {LocNormalEdit.LogMaskExported(projectPath)}", texture);
            WarnMaskMismatch(texture, strength);
            return texture;
        }

        /// <summary>贴图写好后读回核对，与画的明显不同时提示。</summary>
        private void WarnMaskMismatch(Texture2D texture, float[] strength)
        {
            var readBack = OutlineStrengthTexture.Sample(texture, _workingMesh.uv);
            var wrong    = new HashSet<int>();
            for (int v = 0; v < strength.Length; v++)
                if (Mathf.Abs(readBack[v] - strength[v]) > OutlineStrengthTexture.VisibleError) wrong.Add(_vertexToPoint[v]);
            if (wrong.Count > 0)
                EditorUtility.DisplayDialog(LocNormalEdit.DialogMaskTitle,
                                            LocNormalEdit.DialogMaskBody(wrong.Count, PointCount), LocWindow.BtnOk);
        }

        /// <summary>用遮罩贴图的内容替换当前强弱。</summary>
        public void ImportStrength(Texture2D texture)
        {
            RecordUndo(LocNormalEdit.UndoImportMask);
            Data.Strength = AveragePerPoint(OutlineStrengthTexture.Sample(texture, _workingMesh.uv));
            DataChanged();
        }

        /// <summary>切换强弱画到网格还是遮罩贴图。贴图可以先不指定。</summary>
        public void SetStrengthTarget(bool toMask, Texture2D mask)
        {
            if (mask && !OutlineStrengthTexture.CanPaint(mask))
            {
                EditorUtility.DisplayDialog(LocNormalEdit.DialogMaskFailedTitle,
                                            LocNormalEdit.DialogMaskFormatBody(mask.name), LocWindow.BtnOk);
                return;
            }
            if (toMask == Data.ToMask && mask == Data.Mask) return;
            if (StrengthChanged && !EditorUtility.DisplayDialog(LocNormalEdit.DialogSwitchTitle, LocNormalEdit.DialogSwitchBody,
                                                                LocNormalEdit.BtnSwitch, LocWindow.BtnCancel)) return;

            if (mask) _maskStrength[mask] = ToSource(OutlineStrengthTexture.Sample(mask, _workingMesh.uv));
            RecordUndo(LocNormalEdit.UndoTarget);
            Data.ToMask   = toMask;
            Data.Mask     = mask;
            Data.Strength = (float[])InitialStrength.Points.Clone();
            DataChanged();
        }
        #endregion
    }
}
