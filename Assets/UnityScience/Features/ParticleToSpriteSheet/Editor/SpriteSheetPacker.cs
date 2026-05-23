using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using SDFGen = UnityScience.Editor.SDFGenerator.SDFGenerator;

namespace UnityScience.Editor.ParticleToSpriteSheet
{
    public enum ExportFormat
    {
        IndividualPNGs,
        SpriteSheet,
        Both
    }

    public static class SpriteSheetPacker
    {
        public static string[] ExportFrames(
            List<Texture2D> frames,
            string prefabName,
            string exportDir,
            ExportFormat format,
            int fps,
            int sheetColumns = 0,
            bool generateSDF = false,
            float sdfMaxDistance = 16f)
        {
            if (frames == null || frames.Count == 0)
                return new string[0];

            string outputDir = Path.Combine(exportDir, prefabName);
            if (!Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var exportedFiles = new List<string>();

            if (format == ExportFormat.IndividualPNGs || format == ExportFormat.Both)
            {
                ExportIndividualPNGs(frames, prefabName, outputDir, exportedFiles);
            }

            string sdfPath = null;
            if (generateSDF)
            {
                sdfPath = ExportSDFSheet(frames, prefabName, exportDir, sheetColumns, sdfMaxDistance);
                if (sdfPath != null)
                    exportedFiles.Add(sdfPath);
            }

            if (format == ExportFormat.SpriteSheet || format == ExportFormat.Both)
            {
                ExportSpriteSheet(frames, prefabName, outputDir, fps, sheetColumns, exportedFiles,
                    sdfPath, generateSDF ? sdfMaxDistance : 0f);
            }

            AssetDatabase.Refresh();
            return exportedFiles.ToArray();
        }

        private static void ExportIndividualPNGs(
            List<Texture2D> frames,
            string prefabName,
            string outputDir,
            List<string> exportedFiles)
        {
            for (int i = 0; i < frames.Count; i++)
            {
                byte[] png = frames[i].EncodeToPNG();
                string fileName = $"{prefabName}_frame_{i:D3}.png";
                string filePath = Path.Combine(outputDir, fileName);
                File.WriteAllBytes(filePath, png);
                exportedFiles.Add(filePath);

                EditorUtility.DisplayProgressBar(
                    "Exporting PNGs",
                    $"Frame {i + 1}/{frames.Count}",
                    (float)(i + 1) / frames.Count);
            }
            EditorUtility.ClearProgressBar();
        }

        public static string ExportSDFSheet(
            List<Texture2D> frames,
            string prefabName,
            string outputDir,
            int sheetColumns,
            float sdfMaxDistance)
        {
            if (frames == null || frames.Count == 0) return null;

            int cols = sheetColumns > 0 ? sheetColumns : Mathf.CeilToInt(Mathf.Sqrt(frames.Count));

            Texture2D sdfSheet = SDFGen.PackSDFSheet(frames.ToArray(), cols, sdfMaxDistance);
            if (sdfSheet == null) return null;

            string dir = Path.Combine(outputDir, prefabName);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            byte[] png = sdfSheet.EncodeToPNG();
            string sdfPath = Path.Combine(dir, $"{prefabName}_sdf.png");
            File.WriteAllBytes(sdfPath, png);

            Object.DestroyImmediate(sdfSheet);
            return sdfPath;
        }

        private static void ExportSpriteSheet(
            List<Texture2D> frames,
            string prefabName,
            string outputDir,
            int fps,
            int sheetColumns,
            List<string> exportedFiles,
            string sdfTexturePath = null,
            float sdfMaxDistance = 0f)
        {
            int frameW = frames[0].width;
            int frameH = frames[0].height;
            int count = frames.Count;

            int cols = sheetColumns > 0 ? sheetColumns : Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / cols);

            var sheet = new Texture2D(cols * frameW, rows * frameH, TextureFormat.RGBA32, false);

            var clearPixels = new Color[sheet.width * sheet.height];
            sheet.SetPixels(clearPixels);

            for (int i = 0; i < count; i++)
            {
                int col = i % cols;
                int row = rows - 1 - (i / cols);
                int x = col * frameW;
                int y = row * frameH;
                sheet.SetPixels(x, y, frameW, frameH, frames[i].GetPixels());

                EditorUtility.DisplayProgressBar(
                    "Packing Sprite Sheet",
                    $"Frame {i + 1}/{count}",
                    (float)(i + 1) / count);
            }
            sheet.Apply();
            EditorUtility.ClearProgressBar();

            byte[] sheetPng = sheet.EncodeToPNG();
            string sheetPath = Path.Combine(outputDir, $"{prefabName}_sheet.png");
            File.WriteAllBytes(sheetPath, sheetPng);
            exportedFiles.Add(sheetPath);

            string json = JsonUtility.ToJson(new SheetMetadata
            {
                frameCount = count,
                columns = cols,
                rows = rows,
                frameWidth = frameW,
                frameHeight = frameH,
                fps = fps,
                sdfTexturePath = sdfTexturePath ?? "",
                sdfMaxDistance = sdfMaxDistance
            }, true);
            string jsonPath = Path.Combine(outputDir, $"{prefabName}_sheet.json");
            File.WriteAllText(jsonPath, json);
            exportedFiles.Add(jsonPath);

            Object.DestroyImmediate(sheet);
        }

        [System.Serializable]
        private struct SheetMetadata
        {
            public int frameCount;
            public int columns;
            public int rows;
            public int frameWidth;
            public int frameHeight;
            public int fps;
            public string sdfTexturePath;
            public float sdfMaxDistance;
        }
    }
}
