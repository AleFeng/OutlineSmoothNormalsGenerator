using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 描边强弱与宽度遮罩贴图互转，以及把画的内容直接写进已有的贴图。
    ///
    /// 导出时按 TEXCOORD0 把每个三角形画进贴图，再向外扩边，让接缝处的采样不会混进底色。读入与
    /// 核对都按 Shader 的方式采样（顶点阶段、第 0 级 mip、双线性），得到的就是材质上的效果。
    /// </summary>
    public static class OutlineStrengthTexture
    {
        /// <summary>读回的强弱与画的相差超过这个值，肉眼就能看出粗细不同。</summary>
        public const float VisibleError = 0.1f;

        // ─────────────────────────────────────────────────────────────
        //  强弱 → 贴图
        // ─────────────────────────────────────────────────────────────
        /// <summary>画成 <paramref name="size"/> × <paramref name="size"/> 的灰度图，行序自下而上。没画到的地方是满宽。</summary>
        public static float[] Rasterize(Vector2[] uv, int[] triangles, float[] strength, int size)
            => Rasterize(uv, triangles, strength, size, size, 1f, Mathf.Max(4, size / 64));

        /// <param name="neutral">没画到的地方填这个值。UV 重叠处只能留一个值，取离它最远的，也就是画过的那个。</param>
        /// <param name="margin">向外扩边多少个像素。</param>
        private static float[] Rasterize(Vector2[] uv, int[] triangles, float[] values, int width, int height, float neutral,
                                         int margin)
        {
            var pixels = new float[width * height];
            var filled = new bool[width * height];

            for (int i = 0; i < triangles.Length; i += 3)
                FillTriangle(pixels, filled, width, height, neutral, uv, values, triangles[i], triangles[i + 1], triangles[i + 2]);

            // 比一个像素还小的三角形可能一个像素中心都没盖住，至少让顶点所在的像素有值。
            for (int v = 0; v < uv.Length; v++)
            {
                int index = Index(Mathf.FloorToInt(uv[v].x * width), Mathf.FloorToInt(uv[v].y * height), width, height);
                if (filled[index]) continue;
                filled[index] = true;
                pixels[index] = values[v];
            }

            Dilate(pixels, filled, width, height, margin);
            for (int i = 0; i < pixels.Length; i++)
                if (!filled[i]) pixels[i] = neutral;
            return pixels;
        }

        private static void FillTriangle(float[] pixels, bool[] filled, int width, int height, float neutral,
                                         Vector2[] uv, float[] values, int ia, int ib, int ic)
        {
            // 像素中心在 +0.5 处，与采样时的约定一致。
            Vector2 half = new Vector2(0.5f, 0.5f), size = new Vector2(width, height);
            Vector2 a = uv[ia] * size - half, b = uv[ib] * size - half, c = uv[ic] * size - half;
            float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (Mathf.Abs(area) < 1e-9f) return;

            int minX = Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), maxX = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
            int minY = Mathf.CeilToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), maxY = Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
            if (maxX - minX > width * 2 || maxY - minY > height * 2) return;   // 铺满很多格的平铺 UV，画出来也对不上

            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float wb = ((x - a.x) * (c.y - a.y) - (y - a.y) * (c.x - a.x)) / area;
                float wc = ((b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x)) / area;
                float wa = 1f - wb - wc;
                if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
                int   index = Index(x, y, width, height);
                float value = wa * values[ia] + wb * values[ib] + wc * values[ic];
                if (filled[index] && Mathf.Abs(value - neutral) <= Mathf.Abs(pixels[index] - neutral)) continue;
                filled[index] = true;
                pixels[index] = value;
            }
        }

        /// <summary>从已画的区域向外逐圈扩展，每个新像素取已画邻居的平均。</summary>
        private static void Dilate(float[] pixels, bool[] filled, int width, int height, int rings)
        {
            var frontier = new List<int>();
            for (int i = 0; i < filled.Length; i++)
                if (filled[i]) frontier.Add(i);

            var next = new List<(int index, float value)>();
            var seen = new HashSet<int>();
            for (int ring = 0; ring < rings && frontier.Count > 0; ring++)
            {
                next.Clear();
                seen.Clear();
                foreach (int from in frontier)
                    for (int n = 0; n < 9; n++)
                    {
                        int index = Index(from % width + n % 3 - 1, from / width + n / 3 - 1, width, height);
                        if (filled[index] || !seen.Add(index)) continue;

                        float sum = 0f;
                        int count = 0;
                        for (int k = 0; k < 9; k++)
                        {
                            int near = Index(index % width + k % 3 - 1, index / width + k / 3 - 1, width, height);
                            if (!filled[near]) continue;
                            sum += pixels[near];
                            count++;
                        }
                        next.Add((index, sum / count));
                    }

                frontier.Clear();
                foreach (var (index, value) in next)
                {
                    filled[index] = true;
                    pixels[index] = value;
                    frontier.Add(index);
                }
            }
        }

        /// <summary>像素下标，超出范围按平铺绕回。</summary>
        private static int Index(int x, int y, int width, int height)
            => ((y % height + height) % height) * width + (x % width + width) % width;

        /// <summary>存成 PNG 并按「数据」导入：线性、不压缩、无 mip，Shader 读到的才是原值。</summary>
        public static Texture2D Save(float[] pixels, int size, string projectPath)
        {
            File.WriteAllBytes(projectPath, Encode(System.Array.ConvertAll(pixels, v =>
            {
                byte b = OutlineSmoothNormalsCodec.PackUNorm(v);
                return new Color32(b, b, b, 255);
            }), size, size, TextureFormat.R8));

            AssetDatabase.ImportAsset(projectPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(projectPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.SingleChannel;   // 只存 R，显存是 RGB 的三分之一
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
                importer.SetTextureSettings(settings);
                importer.sRGBTexture        = false;
                importer.mipmapEnabled      = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize     = Mathf.Max(importer.maxTextureSize, size);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(projectPath);
        }

        private static byte[] Encode(Color32[] pixels, int width, int height, TextureFormat format)
        {
            var texture = new Texture2D(width, height, format, false, true);
            try
            {
                texture.SetPixels32(pixels);
                return texture.EncodeToPNG();
            }
            finally { Object.DestroyImmediate(texture); }
        }

        // ─────────────────────────────────────────────────────────────
        //  直接改写已有的贴图
        // ─────────────────────────────────────────────────────────────
        // PNG 文件头里的位置。
        private const int PngBitDepth = 24, PngColorType = 25;
        private const int PngGray = 0, PngRgb = 2;   // 颜色类型的取值

        /// <summary>
        /// 能不能直接在这张贴图上画。只支持 8-bit PNG：其他格式要么写不回去，要么写回会损失精度。
        /// 按文件内容判断，不看扩展名。
        ///
        /// 带非标准伽马信息的 PNG 也不行：导入器会按它换算整张图，写回后信息没了，其他通道跟着变。
        /// </summary>
        public static bool CanPaint(Texture2D texture)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            if (!File.Exists(path)) return false;
            var file = File.ReadAllBytes(path);
            return file.Length > PngColorType && file[1] == 'P' && file[2] == 'N' && file[3] == 'G' && file[PngBitDepth] <= 8 &&
                   (HasStandardGamma(file) || AssetImporter.GetAtPath(path) is TextureImporter importer && importer.ignorePngGamma);
        }

        private static bool HasStandardGamma(byte[] png)
        {
            uint Read(long at) => (uint)(png[at] << 24 | png[at + 1] << 16 | png[at + 2] << 8 | png[at + 3]);

            // 8 字节签名之后是一个个数据块：长度 4、类型 4、内容、校验 4。伽马只会出现在像素数据之前。
            for (long at = 8; at + 12 <= png.Length; at += Read(at) + 12L)
                switch (Read(at + 4))
                {
                    case 0x67414D41: return Read(at + 8) == 45455;   // "gAMA"，数值是 1 / 2.2
                    case 0x49444154: return true;                    // "IDAT"，像素数据
                }
            return true;
        }

        /// <summary>
        /// 把画的强弱写进贴图的 R 通道。没画到的像素、其他通道都不变，与别的遮罩合在一张图里也没关系。
        ///
        /// 每个像素按顶点的变化【比例】向 0 或 1 靠拢，而不是直接填成顶点的值：贴图里比顶点更细的内容
        /// 因此不会被抹掉，顶点处读回来又正好是画的值。
        /// </summary>
        /// <param name="before">画之前每个顶点从贴图读到的强弱。</param>
        /// <param name="after">画之后的强弱。</param>
        /// <exception cref="IOException">文件读不出或写不进去。只读时是 UnauthorizedAccessException。</exception>
        public static void Paint(Texture2D texture, Vector2[] uv, int[] triangles, float[] before, float[] after)
        {
            // −1 = 变成 0，0 = 不变，1 = 变成 1。
            var change = new float[after.Length];
            for (int v = 0; v < change.Length; v++)
                change[v] = after[v] < before[v] ? after[v] / before[v] - 1f
                          : after[v] > before[v] ? (after[v] - before[v]) / (1f - before[v]) : 0f;

            string path  = AssetDatabase.GetAssetPath(texture);
            var    file  = File.ReadAllBytes(path);
            var    image = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!image.LoadImage(file)) throw new IOException(path);   // 读坏了不能写回去
                var pixels = image.GetPixels32();

                // 扩边只够双线性采样用到的邻居（贴图导入时可能被缩小）。再宽就会改到共用这张贴图的其他网格。
                int margin  = 1 + Mathf.CeilToInt(Mathf.Max((float)image.width / texture.width, (float)image.height / texture.height));
                var changes = Rasterize(uv, triangles, change, image.width, image.height, 0f, margin);

                // 勾了 sRGB 的贴图，Shader 读到的是换算成线性之后的值。
                bool srgb = QualitySettings.activeColorSpace == ColorSpace.Linear &&
                            AssetImporter.GetAtPath(path) is TextureImporter importer && importer.sRGBTexture;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (changes[i] == 0f) continue;
                    float value = pixels[i].r / 255f;
                    if (srgb) value = Mathf.GammaToLinearSpace(value);
                    value = Mathf.Lerp(value, changes[i] < 0f ? 0f : 1f, Mathf.Abs(changes[i]));
                    if (srgb) value = Mathf.LinearToGammaSpace(value);
                    pixels[i].r = OutlineSmoothNormalsCodec.PackUNorm(value);
                }

                // 保持原来的通道数：灰度图写成彩色会变红，没有 Alpha 的多出 Alpha 会占更多显存。
                var format = file[PngColorType] == PngGray ? TextureFormat.R8
                           : file[PngColorType] == PngRgb  ? TextureFormat.RGB24 : TextureFormat.RGBA32;
                File.WriteAllBytes(path, Encode(pixels, image.width, image.height, format));
            }
            finally { Object.DestroyImmediate(image); }
            AssetDatabase.ImportAsset(path);
        }

        // ─────────────────────────────────────────────────────────────
        //  贴图 → 强弱
        // ─────────────────────────────────────────────────────────────
        /// <summary>按 Shader 的方式，在每个 UV 处采样贴图的 R 通道。</summary>
        public static float[] Sample(Texture2D texture, Vector2[] uv)
        {
            int width = texture.width, height = texture.height;
            var pixels = ReadRed(texture);
            bool clampU = texture.wrapModeU == TextureWrapMode.Clamp, clampV = texture.wrapModeV == TextureWrapMode.Clamp;

            float Texel(int x, int y)
            {
                x = clampU ? Mathf.Clamp(x, 0, width - 1)  : (x % width + width) % width;
                y = clampV ? Mathf.Clamp(y, 0, height - 1) : (y % height + height) % height;
                return pixels[y * width + x];
            }

            return System.Array.ConvertAll(uv, p =>
            {
                float x = p.x * width - 0.5f, y = p.y * height - 0.5f;
                int   ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
                return Mathf.Clamp01(Mathf.Lerp(Mathf.Lerp(Texel(ix, iy),     Texel(ix + 1, iy),     x - ix),
                                                Mathf.Lerp(Texel(ix, iy + 1), Texel(ix + 1, iy + 1), x - ix), y - iy));
            });
        }

        /// <summary>
        /// 经 GPU 拷一份再读，贴图因此不必开启 Read/Write，压缩格式、sRGB 贴图也能得到与
        /// Shader 里相同的数值。
        /// </summary>
        private static float[] ReadRed(Texture2D texture)
        {
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0,
                                                    RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var active = RenderTexture.active;
            var copy   = new Texture2D(texture.width, texture.height, TextureFormat.RGBAHalf, false, true);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                return System.Array.ConvertAll(copy.GetPixels(), c => c.r);
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(copy);
            }
        }
    }
}
