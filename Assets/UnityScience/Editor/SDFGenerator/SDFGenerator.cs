using UnityEngine;
using UnityEditor;

namespace UnityScience.Editor.SDFGenerator
{
    public static class SDFGenerator
    {
        private struct Point
        {
            public float dx, dy;
            public float DistSq => dx * dx + dy * dy;
        }

        private static readonly float LARGE = 1e10f;

        /// <summary>
        /// Generate SDF from a single texture. Reads the alpha channel as boundary.
        /// Returns R8-equivalent: 0.5 = boundary, >0.5 = inside, &lt;0.5 = outside.
        /// </summary>
        public static Texture2D GenerateSDF(Texture2D source, float maxDistance)
        {
            int w = source.width;
            int h = source.height;
            Color32[] pixels = source.GetPixels32();
            float[] sdf = GenerateSDF(pixels, w, h, maxDistance);

            var result = new Texture2D(w, h, TextureFormat.R8, false);
            var output = new Color[w * h];
            for (int i = 0; i < sdf.Length; i++)
                output[i] = new Color(sdf[i], 0f, 0f, 1f);
            result.SetPixels(output);
            result.Apply();
            return result;
        }

        /// <summary>
        /// Generate SDF from raw pixel data. Returns normalized float array.
        /// 0.5 = boundary, >0.5 = inside, &lt;0.5 = outside.
        /// </summary>
        public static float[] GenerateSDF(Color32[] pixels, int width, int height, float maxDistance)
        {
            int len = width * height;
            bool[] inside = new bool[len];
            for (int i = 0; i < len; i++)
                inside[i] = pixels[i].a >= 128;

            Point[] gridOuter = InitGrid(inside, width, height, false);
            Compute8SSEDT(gridOuter, width, height);

            Point[] gridInner = InitGrid(inside, width, height, true);
            Compute8SSEDT(gridInner, width, height);

            float[] result = new float[len];
            float invMax = 0.5f / Mathf.Max(maxDistance, 1f);
            for (int i = 0; i < len; i++)
            {
                float distOuter = Mathf.Sqrt(gridOuter[i].DistSq);
                float distInner = Mathf.Sqrt(gridInner[i].DistSq);
                float sd = distOuter - distInner;
                result[i] = Mathf.Clamp01(0.5f - sd * invMax);
            }

            return result;
        }

        /// <summary>
        /// Generate SDF for multiple frames and pack into a single sprite sheet.
        /// </summary>
        public static Texture2D PackSDFSheet(Texture2D[] frames, int columns, float maxDistance)
        {
            if (frames == null || frames.Length == 0) return null;

            int frameW = frames[0].width;
            int frameH = frames[0].height;
            int count = frames.Length;
            int cols = columns > 0 ? columns : Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / cols);

            var sheet = new Texture2D(cols * frameW, rows * frameH, TextureFormat.R8, false);
            var clearPixels = new Color[sheet.width * sheet.height];
            sheet.SetPixels(clearPixels);

            for (int i = 0; i < count; i++)
            {
                float[] sdf = GenerateSDF(frames[i].GetPixels32(),
                    frames[i].width, frames[i].height, maxDistance);

                var frameColors = new Color[frameW * frameH];
                for (int p = 0; p < sdf.Length; p++)
                    frameColors[p] = new Color(sdf[p], 0f, 0f, 1f);

                int col = i % cols;
                int row = rows - 1 - (i / cols);
                int x = col * frameW;
                int y = row * frameH;
                sheet.SetPixels(x, y, frameW, frameH, frameColors);

                EditorUtility.DisplayProgressBar(
                    "Generating SDF Sheet",
                    $"Frame {i + 1}/{count}",
                    (float)(i + 1) / count);
            }
            sheet.Apply();
            EditorUtility.ClearProgressBar();
            return sheet;
        }

        private static Point[] InitGrid(bool[] inside, int w, int h, bool invert)
        {
            int len = w * h;
            var grid = new Point[len];
            for (int i = 0; i < len; i++)
            {
                bool isTarget = invert ? !inside[i] : inside[i];
                if (isTarget)
                {
                    grid[i].dx = 0f;
                    grid[i].dy = 0f;
                }
                else
                {
                    grid[i].dx = LARGE;
                    grid[i].dy = LARGE;
                }
            }
            return grid;
        }

        private static void Compute8SSEDT(Point[] grid, int w, int h)
        {
            // Forward pass: top-to-bottom, left-to-right
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Compare(grid, w, h, x, y, i, -1,  0);
                    Compare(grid, w, h, x, y, i, -1, -1);
                    Compare(grid, w, h, x, y, i,  0, -1);
                    Compare(grid, w, h, x, y, i,  1, -1);
                }
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    Compare(grid, w, h, x, y, i, 1, 0);
                }
            }

            // Backward pass: bottom-to-top, right-to-left
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    Compare(grid, w, h, x, y, i,  1, 0);
                    Compare(grid, w, h, x, y, i,  1, 1);
                    Compare(grid, w, h, x, y, i,  0, 1);
                    Compare(grid, w, h, x, y, i, -1, 1);
                }
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Compare(grid, w, h, x, y, i, -1, 0);
                }
            }
        }

        private static void Compare(Point[] grid, int w, int h,
            int x, int y, int i, int ox, int oy)
        {
            int nx = x + ox;
            int ny = y + oy;
            if (nx < 0 || nx >= w || ny < 0 || ny >= h) return;

            int ni = ny * w + nx;
            Point neighbor = grid[ni];
            float newDx = neighbor.dx + ox;
            float newDy = neighbor.dy + oy;
            float newDistSq = newDx * newDx + newDy * newDy;

            if (newDistSq < grid[i].DistSq)
            {
                grid[i].dx = newDx;
                grid[i].dy = newDy;
            }
        }
    }
}
