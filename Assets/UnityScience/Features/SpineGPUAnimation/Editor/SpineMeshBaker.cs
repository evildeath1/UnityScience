using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace UnityScience.Editor.SpineGPUAnimation
{
    public static class SpineMeshBaker
    {
        public static Mesh BakeMesh(SkeletonDataAsset skeletonDataAsset)
        {
            SkeletonData skeletonData = skeletonDataAsset.GetSkeletonData(true);
            Skeleton skeleton = new Skeleton(skeletonData);
            skeleton.SetToSetupPose();
            skeleton.UpdateWorldTransform();

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var uv2s = new List<Vector4>();
            var uv3s = new List<Vector4>();
            var triangles = new List<int>();

            var drawOrder = skeleton.DrawOrder;
            float zStep = -0.001f;
            for (int s = 0; s < drawOrder.Count; s++)
            {
                Slot slot = drawOrder.Items[s];
                Attachment attachment = slot.Attachment;
                if (attachment == null) continue;

                float zOffset = s * zStep;

                if (attachment is RegionAttachment region)
                {
                    BakeRegionAttachment(region, slot, zOffset,
                        vertices, uvs, uv2s, uv3s, triangles);
                }
                else if (attachment is MeshAttachment mesh)
                {
                    BakeMeshAttachment(mesh, slot, skeleton, zOffset,
                        vertices, uvs, uv2s, uv3s, triangles);
                }
            }

            var result = new Mesh { name = "BakedSpineMesh" };
            result.SetVertices(vertices);
            result.SetUVs(0, uvs);
            result.SetUVs(2, uv2s);
            result.SetUVs(3, uv3s);
            result.SetTriangles(triangles, 0);
            result.RecalculateBounds();
            return result;
        }

        private static void BakeRegionAttachment(RegionAttachment region, Slot slot,
            float zOffset,
            List<Vector3> vertices, List<Vector2> uvs,
            List<Vector4> uv2s, List<Vector4> uv3s, List<int> triangles)
        {
            int baseVertex = vertices.Count;
            float[] worldVerts = new float[8];
            region.ComputeWorldVertices(slot.Bone, worldVerts, 0, 2);

            int boneIndex = slot.Bone.Data.Index;
            for (int i = 0; i < 4; i++)
            {
                vertices.Add(new Vector3(worldVerts[i * 2], worldVerts[i * 2 + 1], zOffset));
                uv2s.Add(new Vector4(boneIndex, 1f, 0f, 0f));
                uv3s.Add(Vector4.zero);
            }

            float[] regionUVs = region.UVs;
            for (int i = 0; i < 4; i++)
            {
                uvs.Add(new Vector2(regionUVs[i * 2], regionUVs[i * 2 + 1]));
            }

            triangles.Add(baseVertex + 0);
            triangles.Add(baseVertex + 1);
            triangles.Add(baseVertex + 2);
            triangles.Add(baseVertex + 2);
            triangles.Add(baseVertex + 3);
            triangles.Add(baseVertex + 0);
        }

        private static void BakeMeshAttachment(MeshAttachment meshAttachment, Slot slot,
            Skeleton skeleton, float zOffset,
            List<Vector3> vertices, List<Vector2> uvs,
            List<Vector4> uv2s, List<Vector4> uv3s, List<int> triangles)
        {
            int vertexCount = meshAttachment.WorldVerticesLength / 2;
            int baseVertex = vertices.Count;

            float[] worldVerts = new float[meshAttachment.WorldVerticesLength];
            meshAttachment.ComputeWorldVertices(slot, 0, meshAttachment.WorldVerticesLength,
                worldVerts, 0, 2);

            for (int i = 0; i < vertexCount; i++)
            {
                vertices.Add(new Vector3(worldVerts[i * 2], worldVerts[i * 2 + 1], zOffset));
            }

            float[] meshUVs = meshAttachment.UVs;
            for (int i = 0; i < vertexCount; i++)
            {
                uvs.Add(new Vector2(meshUVs[i * 2], meshUVs[i * 2 + 1]));
            }

            int[] bones = meshAttachment.Bones;
            if (bones == null)
            {
                int boneIndex = slot.Bone.Data.Index;
                for (int i = 0; i < vertexCount; i++)
                {
                    uv2s.Add(new Vector4(boneIndex, 1f, 0f, 0f));
                    uv3s.Add(Vector4.zero);
                }
            }
            else
            {
                float[] verts = meshAttachment.Vertices;
                int vi = 0;
                int wi = 0;
                for (int i = 0; i < vertexCount; i++)
                {
                    int boneInfluences = bones[vi++];

                    var influences = new List<(int boneIdx, float weight)>();
                    for (int j = 0; j < boneInfluences; j++)
                    {
                        int boneIdx = bones[vi++];
                        float localX = verts[wi++];
                        float localY = verts[wi++];
                        float weight = verts[wi++];
                        influences.Add((boneIdx, weight));
                    }

                    influences.Sort((a, b) => b.weight.CompareTo(a.weight));

                    float totalWeight = 0f;
                    int count = Mathf.Min(influences.Count, 4);
                    for (int j = 0; j < count; j++)
                        totalWeight += influences[j].weight;

                    float invTotal = totalWeight > 0f ? 1f / totalWeight : 0f;

                    float boneIdx0 = 0, w0 = 0;
                    float boneIdx1 = 0, w1 = 0;
                    float boneIdx2 = 0, w2 = 0;
                    float boneIdx3 = 0, w3 = 0;

                    if (count > 0) { boneIdx0 = influences[0].boneIdx; w0 = influences[0].weight * invTotal; }
                    if (count > 1) { boneIdx1 = influences[1].boneIdx; w1 = influences[1].weight * invTotal; }
                    if (count > 2) { boneIdx2 = influences[2].boneIdx; w2 = influences[2].weight * invTotal; }
                    if (count > 3) { boneIdx3 = influences[3].boneIdx; w3 = influences[3].weight * invTotal; }

                    uv2s.Add(new Vector4(boneIdx0, w0, boneIdx1, w1));
                    uv3s.Add(new Vector4(boneIdx2, w2, boneIdx3, w3));
                }
            }

            int[] meshTriangles = meshAttachment.Triangles;
            for (int i = 0; i < meshTriangles.Length; i++)
            {
                triangles.Add(baseVertex + meshTriangles[i]);
            }
        }
    }
}
