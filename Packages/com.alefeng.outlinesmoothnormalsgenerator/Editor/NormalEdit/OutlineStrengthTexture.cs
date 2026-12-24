using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OutlineSmoothNormalsGenerator
{
    /// <summary>
    /// 描边强弱与宽度遮罩贴图互转。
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
        {
            var pixels = new float[size * size];
            var filled = new bool[size * size];

            for (int i = 0; i < triangles.Length; i += 3)
                FillTriangle(pixels, filled, size, uv, strength, triangles[i], triangles[i + 1], triangles[i + 2]);

            // 比一个像素还小的三角形可能一个像素中心都没盖住，至少让顶点所在的像素有值。
            for (int v = 0; v < uv.Length; v++)
            {
                int index = Index(Mathf.FloorToInt(uv[v].x * size), Mathf.FloorToInt(uv[v].y * size), size);
                if (filled[index]) continue;
                filled[index] = true;
                pixels[index] = strength[v];
            }

            Dilate(pixels, filled, size, Mathf.Max(4, size / 64));
            for (int i = 0; i < pixels.Length; i++)
                if (!filled[i]) pixels[i] = 1f;
            return pixels;
        }

        private static void FillTriangle(float[] pixels, bool[] filled, int size, Vector2[] uv, float[] strength,
                                         int ia, int ib, int ic)
        {
            // 像素中心在 +0.5 处，与采样时的约定一致。
            Vector2 half = new Vector2(0.5f, 0.5f);
            Vector2 a = uv[ia] * size - half, b = uv[ib] * size - half, c = uv[ic] * size - half;
            float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (Mathf.Abs(area) < 1e-9f) return;

            int minX = Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), maxX = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
            int minY = Mathf.CeilToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), maxY = Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
            if (maxX - minX > size * 2 || maxY - minY > size * 2) return;   // 铺满很多格的平铺 UV，画出来也对不上

            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float wb = ((x - a.x) * (c.y - a.y) - (y - a.y) * (c.x - a.x)) / area;
                float wc = ((b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x)) / area;
                float wa = 1f - wb - wc;
                if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
                int index     = Index(x, y, size);
                filled[index] = true;
                pixels[index] = Mathf.Clamp01(wa * strength[ia] + wb * strength[ib] + wc * strength[ic]);
            }
        }

        /// <summary>从已画的区域向外逐圈扩展，每个新像素取已画邻居的平均。</summary>
        private static void Dilate(float[] pixels, bool[] filled, int size, int rings)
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
                        int index = Index(from % size + n % 3 - 1, from / size + n / 3 - 1, size);
                        if (filled[index] || !seen.Add(index)) continue;

                        float sum = 0f;
                        int count = 0;
                        for (int k = 0; k < 9; k++)
                        {
                            int near = Index(index % size + k % 3 - 1, index / size + k / 3 - 1, size);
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
        private static int Index(int x, int y, int size)
            => ((y % size + size) % size) * size + (x % size + size) % size;

        /// <summary>存成 PNG 并按「数据」导入：线性、不压缩、无 mip，Shader 读到的才是原值。</summary>
        public static Texture2D Save(float[] pixels, int size, string projectPath)
        {
            var texture = new Texture2D(size, size, TextureFormat.R8, false, true);
            try
            {
                texture.SetPixelData(System.Array.ConvertAll(pixels, OutlineSmoothNormalsCodec.PackUNorm), 0);
                File.WriteAllBytes(projectPath, texture.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(texture); }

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
