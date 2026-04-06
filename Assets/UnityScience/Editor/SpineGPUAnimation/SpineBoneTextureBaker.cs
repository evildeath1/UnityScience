using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace UnityScience.Editor.SpineGPUAnimation
{
    public struct Affine2D
    {
        public float a, b, c, d, tx, ty;

        public static Affine2D FromBone(Bone bone)
        {
            return new Affine2D
            {
                a = bone.A, b = bone.B,
                c = bone.C, d = bone.D,
                tx = bone.WorldX, ty = bone.WorldY
            };
        }

        public Affine2D Inverse()
        {
            float det = a * d - b * c;
            float inv = 1f / det;
            return new Affine2D
            {
                a = d * inv,
                b = -b * inv,
                c = -c * inv,
                d = a * inv,
                tx = (b * ty - d * tx) * inv,
                ty = (c * tx - a * ty) * inv
            };
        }

        public Affine2D Multiply(Affine2D other)
        {
            return new Affine2D
            {
                a = a * other.a + b * other.c,
                b = a * other.b + b * other.d,
                c = c * other.a + d * other.c,
                d = c * other.b + d * other.d,
                tx = a * other.tx + b * other.ty + tx,
                ty = c * other.tx + d * other.ty + ty
            };
        }

        public Matrix4x4 ToMatrix4x4()
        {
            var m = Matrix4x4.identity;
            m.m00 = a; m.m01 = b; m.m03 = tx;
            m.m10 = c; m.m11 = d; m.m13 = ty;
            return m;
        }
    }

    public struct BakeResult
    {
        public Texture2D animTexture;
        public GPUAnimationData animData;
    }

    public static class SpineBoneTextureBaker
    {
        public static BakeResult Bake(SkeletonDataAsset skeletonDataAsset,
                                      List<string> animationNames, int fps)
        {
            SkeletonData skeletonData = skeletonDataAsset.GetSkeletonData(true);
            Skeleton skeleton = new Skeleton(skeletonData);
            int boneCount = skeleton.Bones.Count;

            var clipInfos = new List<GPUAnimClipInfo>();
            int totalFrames = 0;
            foreach (string animName in animationNames)
            {
                var anim = skeletonData.FindAnimation(animName);
                if (anim == null) continue;
                int frameCount = Mathf.Max(1, Mathf.CeilToInt(anim.Duration * fps) + 1);
                clipInfos.Add(new GPUAnimClipInfo
                {
                    name = animName,
                    startFrame = totalFrames,
                    frameCount = frameCount,
                    duration = anim.Duration,
                    loop = true
                });
                totalFrames += frameCount;
            }

            if (totalFrames == 0)
                return default;

            skeleton.SetToSetupPose();
            skeleton.UpdateWorldTransform();
            var setupTransforms = new Affine2D[boneCount];
            var setupInverses = new Affine2D[boneCount];
            var setupMatrices = new Matrix4x4[boneCount];
            var boneNames = new string[boneCount];
            for (int b = 0; b < boneCount; b++)
            {
                setupTransforms[b] = Affine2D.FromBone(skeleton.Bones.Items[b]);
                setupInverses[b] = setupTransforms[b].Inverse();
                setupMatrices[b] = setupTransforms[b].ToMatrix4x4();
                boneNames[b] = skeleton.Bones.Items[b].Data.Name;
            }

            int texWidth = boneCount * 2;
            var texture = new Texture2D(texWidth, totalFrames, TextureFormat.RGBAHalf, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            foreach (var clipInfo in clipInfos)
            {
                var anim = skeletonData.FindAnimation(clipInfo.name);
                for (int f = 0; f < clipInfo.frameCount; f++)
                {
                    float time = clipInfo.duration > 0
                        ? (float)f / Mathf.Max(1, clipInfo.frameCount - 1) * clipInfo.duration
                        : 0f;

                    skeleton.SetToSetupPose();
                    anim.Apply(skeleton, 0, time, false, null, 1f, MixBlend.Setup, MixDirection.In);
                    skeleton.UpdateWorldTransform();

                    int row = clipInfo.startFrame + f;
                    for (int b = 0; b < boneCount; b++)
                    {
                        Affine2D current = Affine2D.FromBone(skeleton.Bones.Items[b]);
                        Affine2D relative = current.Multiply(setupInverses[b]);

                        texture.SetPixel(b * 2, row,
                            new Color(relative.a, relative.b, relative.c, relative.d));
                        texture.SetPixel(b * 2 + 1, row,
                            new Color(relative.tx, relative.ty, 0f, 0f));
                    }
                }
            }

            texture.Apply(false, false);

            var animData = ScriptableObject.CreateInstance<GPUAnimationData>();
            animData.boneCount = boneCount;
            animData.fps = fps;
            animData.clips = clipInfos.ToArray();
            animData.boneNames = boneNames;
            animData.setupBoneMatrices = setupMatrices;

            return new BakeResult { animTexture = texture, animData = animData };
        }
    }
}
