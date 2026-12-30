using UnityEngine;
using UnityEngine.Rendering;

namespace TowerTrials
{
    // Bounded mesh-effect pool and native particle bursts. No per-frame object creation.
    [DefaultExecutionOrder(-50)]
    public sealed class CombatFeedback : MonoBehaviour
    {
        private const int PoolSize = 24;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly Color Gold = new Color(1, 0.72f, 0.20f);
        private static readonly Color Ice = new Color(0.40f, 0.88f, 1);
        private sealed class Pulse
        {
            public Transform transform;
            public MeshFilter filter;
            public MeshRenderer renderer;
            public MaterialPropertyBlock properties = new MaterialPropertyBlock();
            public float age, life, size, endSize, lift;
            public Vector3 origin;
            public Color color;
            public Transform target;
            public bool active, orb;
        }
        private readonly Pulse[] pulses = new Pulse[PoolSize];
        private Mesh quad;
        private CombatStrokes strokes;
        private Material glow, ring;
        private ParticleSystem sparks, motes;
        private bool reduced;
        private Camera view;
        private Vector3 cameraRest;
        private float shake, shakeTime, strength;
        public int ImpactCount { get; private set; }
        public int SlashCount { get; private set; }
        public int ActivePulseCount { get; private set; }
        public int ParticleCount => sparks == null ? 0 : sparks.particleCount;

        public void Configure(Camera camera, float intensity, int chapter = 0)
        {
            view = camera;
            cameraRest = view.transform.position;
            strength = intensity;
            glow = Resources.Load<Material>("Materials/FX_Glow");
            ring = Resources.Load<Material>("Materials/FX_Ring");
            var slash = Resources.Load<Material>("Materials/FX_Slash");
            if (glow == null || ring == null || slash == null)
                throw new System.InvalidOperationException("Prepare the combat effect materials before playing.");
            quad = BuildQuad();
            strokes = new CombatStrokes(transform, slash);
            for (int i = 0; i < pulses.Length; i++)
            {
                var obj = new GameObject("PooledEffect_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(transform, false);
                var renderer = obj.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                pulses[i] = new Pulse { transform = obj.transform, filter = obj.GetComponent<MeshFilter>(), renderer = renderer };
                obj.SetActive(false);
            }
            sparks = MakeParticles("CombatSparks", 160, false);
            motes = MakeParticles("AmbientMotes", 32, true);
            var main = motes.main;
            Color tint = GameUiTheme.ChapterColors[chapter];
            tint.a = 0.62f;
            main.startColor = tint;
            main.startSize = chapter == 2 ? 0.095f : 0.065f;
            main.gravityModifier = chapter == 2 ? 0.018f : -0.009f;
            reduced = GamePreferences.ReducedMotion;
            if (reduced) motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private ParticleSystem MakeParticles(string name, int count, bool ambient)
        {
            var obj = new GameObject(name, typeof(ParticleSystem));
            obj.transform.SetParent(transform, false);
            var particles = obj.GetComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;
            main.startLifetime = ambient ? 8 : 0.5f;
            main.startSize = ambient ? 0.055f : 0.10f;
            main.startSpeed = ambient ? 0.08f : 0;
            main.gravityModifier = ambient ? 0 : 0.35f;
            main.startColor = ambient ? new Color(0.6f, 1, 0.72f, 0.35f) : Color.white;
            var emission = particles.emission;
            emission.enabled = ambient;
            emission.rateOverTime = ambient ? 2 : 0;
            var shape = particles.shape;
            shape.enabled = ambient;
            if (ambient)
            {
                obj.transform.position = new Vector3(0, 3, -1.4f);
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(8, 9, 0.1f);
            }
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(ambient ? 0 : 1, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            var renderer = obj.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = glow;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Play();
            return particles;
        }

        private void Update()
        {
            if (reduced != GamePreferences.ReducedMotion)
            {
                reduced = GamePreferences.ReducedMotion;
                if (reduced)
                {
                    motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    sparks.Clear();
                    foreach (Pulse p in pulses) { p.active = false; p.transform.gameObject.SetActive(false); }
                    shakeTime = 0;
                }
                else motes.Play();
            }
            if (Time.deltaTime == 0) return;
            ActivePulseCount = 0;
            foreach (Pulse pulse in pulses)
            {
                if (pulse == null || !pulse.active) continue;
                pulse.age += Time.deltaTime;
                float t = Mathf.Clamp01(pulse.age / pulse.life);
                if (t >= 1)
                {
                    pulse.active = false;
                    pulse.transform.gameObject.SetActive(false);
                    continue;
                }
                ActivePulseCount++;
                if (pulse.orb && pulse.target != null)
                {
                    float ease = t * t * (3 - 2 * t);
                    Vector3 destination = pulse.target.position + Vector3.up * 0.76f;
                    destination.z = -2.05f;
                    pulse.transform.position = Vector3.Lerp(pulse.origin, destination, ease) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * pulse.lift);
                }
                float scale = Mathf.Lerp(pulse.size, pulse.endSize, t);
                pulse.transform.localScale = Vector3.one * scale;
                Color color = pulse.color;
                color.a *= Mathf.Pow(1 - t, pulse.orb ? 0.3f : 1.4f);
                pulse.properties.SetColor(Tint, color);
                pulse.renderer.SetPropertyBlock(pulse.properties);
            }
        }

        private void LateUpdate()
        {
            if (view == null) return;
            strokes.Draw(Time.deltaTime, reduced);
            if (reduced) { view.transform.position = cameraRest; return; }
            if (Time.deltaTime <= 0) return;
            shakeTime = Mathf.Max(0, shakeTime - Time.deltaTime);
            float t = 1 - shakeTime / 0.17f;
            // A directional kick and damped return, independent of the global clock phase.
            float amplitude = shake * (1 - t) * (1 - t);
            view.transform.position = cameraRest + new Vector3(Mathf.Sin(t * 12), -0.48f * Mathf.Sin(t * 16), 0) * amplitude;
        }

        public void Shake(float amount)
        { shake = amount * strength; shakeTime = 0.17f; }

        public void Arm(Transform tip) => strokes.Charge(tip);

        public void Slash(Vector3 position, bool surge = false)
        {
            SlashCount++;
            strokes.Swing(position + new Vector3(-0.79f, 0.24f, -2.18f), surge);
        }

        public void Sweep(float progress) => strokes.Sweep(progress);

        public void Impact(Vector3 position, bool victory, bool surge = false)
        {
            ImpactCount++;
            Color color = !victory ? new Color(1, 0.18f, 0.09f) : surge ? Gold : Ice;
            Vector3 front = position + new Vector3(0, 0, -2.18f);
            strokes.Impact(front, !victory);
            if (reduced)
            {
                Spawn(front, glow, quad, 0.16f, 0.63f, 0.52f, color);
                return;
            }
            Burst(front, color, surge ? 18 : 11, surge ? 3.9f : 3);
            Spawn(front, glow, quad, 0.13f, surge ? 1.15f : 0.93f, 0.25f, Ivory);
            Spawn(front, ring, quad, 0.24f, 0.26f, surge ? 2.38f : 1.74f, color);
            Shake(victory ? (surge ? 0.127f : 0.075f) : 0.096f);
        }

        private static readonly Color Ivory = new Color(1, 0.91f, 0.62f, 0.73f);

        public void Landing(Vector3 position, float force = 0.48f)
        {
            if (reduced) return;
            Vector3 front = position + new Vector3(0, 0.025f, -1.55f);
            strokes.Debris(front, force, force > 0.65f ? 10 : 6);
            Burst(front, Ivory, 6, force * 1.75f);
        }

        public void Fracture(Vector3 position)
        {
            if (reduced) return;
            for (int side = -1; side <= 1; side += 2)
                strokes.Debris(position + new Vector3(side * 0.96f, 0.49f, -1.45f), 0.94f, 8);
        }

        public void PowerTransfer(Vector3 origin, Transform hero)
        {
            if (reduced) return;
            for (int i = 0; i < 6; i++)
            {
                Vector3 offset = new Vector3(Mathf.Sin(i * 2.4f) * 0.25f, 0.45f + i * 0.06f, -2.05f);
                Pulse pulse = Spawn(origin + offset, glow, quad, 0.31f + i * 0.033f, 0.35f, 0.21f, i % 2 == 0 ? Gold : Ivory);
                if (pulse != null) { pulse.orb = true; pulse.target = hero; pulse.lift = 0.28f + i * 0.15f; }
            }
        }

        public void Collapse(Vector3 position)
        {
            if (reduced) return;
            strokes.Debris(position + new Vector3(0, 0.34f, -1.85f), 1.32f, 18);
            Burst(position + new Vector3(0, 1.5f, -1), new Color(0.75f, 0.65f, 0.4f, 0.75f), 28, 3.3f);
            Spawn(position + new Vector3(0, 0.5f, -1), ring, quad, 0.45f, 0.5f, 3, Gold);
            Shake(0.10f);
        }

        public void Victory(Vector3 position)
        {
            if (reduced) return;
            Burst(position + new Vector3(0, 2, -1), Gold, 42, 4);
            Spawn(position + new Vector3(0, 0.9f, -1), ring, quad, 0.65f, 0.5f, 3, Ice);
        }

        private void Burst(Vector3 position, Color color, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.399963f;
                float variation = 0.45f + (i * 7 % 11) / 18f;
                var particle = new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) + 0.45f, 0) * (speed * variation),
                    startColor = color,
                    startSize = 0.06f + (i % 4) * 0.025f,
                    startLifetime = 0.28f + (i % 5) * 0.065f
                };
                sparks.Emit(particle, 1);
            }
        }

        private Pulse Spawn(Vector3 position, Material material, Mesh mesh, float life, float size, float endSize, Color color)
        {
            foreach (Pulse pulse in pulses)
            {
                if (pulse.active) continue;
                pulse.active = true; pulse.age = 0; pulse.life = life;
                pulse.origin = position; pulse.size = size; pulse.endSize = endSize;
                pulse.color = color; pulse.orb = false; pulse.target = null;
                pulse.transform.position = position;
                pulse.transform.rotation = view.transform.rotation;
                pulse.transform.localScale = Vector3.one * size;
                pulse.filter.sharedMesh = mesh;
                pulse.renderer.sharedMaterial = material;
                pulse.properties.SetColor(Tint, color);
                pulse.renderer.SetPropertyBlock(pulse.properties);
                pulse.transform.gameObject.SetActive(true);
                return pulse;
            }
            return null; // Cosmetic saturation never allocates or blocks combat.
        }

        private static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "FeedbackQuad" };
            mesh.vertices = new[] { new Vector3(-0.5f,-0.5f,0), new Vector3(0.5f,-0.5f,0), new Vector3(-0.5f,0.5f,0), new Vector3(0.5f,0.5f,0) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0,2,1, 2,3,1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDisable() { if (view != null) view.transform.position = cameraRest; }
        private void OnDestroy()
        {
            if (quad != null) { if (Application.isPlaying) Destroy(quad); else DestroyImmediate(quad); }
            strokes?.Dispose();
        }
    }
}
