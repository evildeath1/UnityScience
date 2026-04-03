using UnityEngine;

namespace UnityScience.Editor.ParticleToSpriteSheet
{
    public struct BoundsResult
    {
        public Bounds MaxBounds;
        public int BaseWidth;
        public int BaseHeight;
        public int TotalFrames;
    }

    public static class BoundsCalculator
    {
        private const int BaseShortEdge = 256;
        private const float Padding = 1.05f; // 5% padding

        public static BoundsResult Calculate(GameObject root, int fps)
        {
            var allPS = root.GetComponentsInChildren<ParticleSystem>();
            if (allPS.Length == 0)
                return default;

            // Find max duration across all particle systems
            float maxLifetime = 0f;
            foreach (var ps in allPS)
            {
                var main = ps.main;
                float total = main.duration + main.startLifetime.constantMax;
                if (total > maxLifetime)
                    maxLifetime = total;
            }

            int totalFrames = Mathf.CeilToInt(maxLifetime * fps);
            if (totalFrames <= 0) totalFrames = 1;

            float dt = 1f / fps;

            // Reset all systems
            foreach (var ps in allPS)
            {
                ps.useAutoRandomSeed = false;
                ps.randomSeed = 42;
                ps.Clear();
                ps.Simulate(0f, false, true);
            }

            Bounds combined = new Bounds(root.transform.position, Vector3.zero);
            bool boundsInitialized = false;
            var particles = new ParticleSystem.Particle[0];

            for (int f = 0; f < totalFrames; f++)
            {
                // Step each PS independently to accumulate time
                foreach (var ps in allPS)
                {
                    ps.Simulate(dt, false, false);
                }

                // Sample particle positions + sizes
                foreach (var ps in allPS)
                {
                    int count = ps.particleCount;
                    if (count == 0) continue;
                    if (particles.Length < count)
                        particles = new ParticleSystem.Particle[count];
                    ps.GetParticles(particles, count);

                    for (int i = 0; i < count; i++)
                    {
                        Vector3 pos = particles[i].position;
                        float halfSize = particles[i].GetCurrentSize(ps) * 0.5f;
                        var pBounds = new Bounds(pos, new Vector3(halfSize * 2f, halfSize * 2f, 0f));

                        if (!boundsInitialized)
                        {
                            combined = pBounds;
                            boundsInitialized = true;
                        }
                        else
                        {
                            combined.Encapsulate(pBounds);
                        }
                    }
                }
            }

            if (!boundsInitialized)
                combined = new Bounds(root.transform.position, Vector3.one);

            // Apply padding
            combined.size *= Padding;

            // Calculate base resolution preserving aspect ratio
            float width = combined.size.x;
            float height = combined.size.y;
            int baseW, baseH;

            if (width >= height)
            {
                baseH = BaseShortEdge;
                baseW = Mathf.CeilToInt(BaseShortEdge * (width / height));
            }
            else
            {
                baseW = BaseShortEdge;
                baseH = Mathf.CeilToInt(BaseShortEdge * (height / width));
            }

            // Ensure even dimensions
            baseW = (baseW + 1) & ~1;
            baseH = (baseH + 1) & ~1;

            return new BoundsResult
            {
                MaxBounds = combined,
                BaseWidth = baseW,
                BaseHeight = baseH,
                TotalFrames = totalFrames
            };
        }
    }
}
