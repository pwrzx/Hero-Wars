using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerTrials
{
    // One reusable draw for the painted cutting edge, impact rays and stone chips.
    // The strike is driven by the attack pose. Its tail and debris decay on scaled time.
    internal sealed class CombatStrokes
    {
        private readonly Mesh mesh;
        private readonly Material ink;
        private readonly MeshRenderer renderer;
        private readonly List<Vector3> positions = new List<Vector3>(768);
        private readonly List<Color> colors = new List<Color>(768);
        private readonly List<int> indices = new List<int>(1536);
        private static readonly Color Ivory = new Color(1, 0.98f, 0.8f);
        private static readonly Color Amber = new Color(1, 0.43f, 0.035f);
        private static readonly Color Cyan = new Color(0.09f, 0.76f, 1);
        private static readonly Color Red = new Color(1, 0.092f, 0.044f);
        private static readonly Color Slate = new Color(0.08f, 0.105f, 0.165f);
        private Vector3 origin, hit;
        private bool surge, blocked, swinging;
        private float progress, after = 1, impactAge = 1;
        private Transform charge;
        private int nextChip;

        private struct Chip
        {
            public Vector3 start, velocity;
            public float elapsed, life, size, roll;
            public Color color;
        }

        private readonly Chip[] chips = new Chip[40];

        public CombatStrokes(Transform parent, Material source)
        {
            var obj = new GameObject("Combat brushwork", typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Combat brushwork" };
            mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            ink = new Material(source) { name = "Painted edges", renderQueue = 3022 };
            ink.SetFloat("_Shape", 3);
            renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(ink);
        }

        public void Charge(Transform tip) => charge = tip;

        public void Swing(Vector3 center, bool powered)
        {
            surge = powered;
            origin = center;
            swinging = true;
            progress = 0;
            after = 0;
            charge = null;
        }

        public void Sweep(float t) => progress = t;

        public void Impact(Vector3 position, bool parried)
        {
            swinging = false;
            blocked = parried;
            impactAge = 0;
            hit = position;
        }

        public void Debris(Vector3 center, float force, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float speed = 0.4f + (i * 7 % 13) * 0.061f;
                chips[nextChip] = new Chip
                {
                    start = center + Vector3.right * (side * speed * 0.28f),
                    velocity = new Vector3(side * (2.8f - speed) * force, speed * 3.6f * force, 0),
                    life = 0.24f + speed * force * 0.18f,
                    size = (0.036f + (i % 4) * 0.016f) * force,
                    roll = side * (7 + i % 6),
                    color = i % 3 == 0 ? new Color(0.58f, 0.42f, 0.22f) : Slate
                };
                nextChip = (nextChip + 1) % chips.Length;
            }
        }

        public void Draw(float delta, bool reduced)
        {
            positions.Clear(); colors.Clear(); indices.Clear();
            if (!swinging) after += delta;
            impactAge += delta;
            if (!reduced)
            {
                if (charge != null)
                {
                    Vector3 tip = charge.position;
                    tip.z = -2.3f;
                    Star(tip, 0.16f + 0.035f * Mathf.Sin(Time.time * 13), Amber);
                }
                if (after < 0.175f) DrawCut();
                if (impactAge < 0.285f) DrawHit();
            }
            for (int i = 0; i < chips.Length; i++)
            {
                ref Chip chip = ref chips[i];
                if (chip.elapsed >= chip.life) continue;
                chip.elapsed += delta;
                if (reduced) { chip.elapsed = chip.life; continue; }
                float t = Mathf.Clamp01(chip.elapsed / chip.life);
                Vector3 p = chip.start + chip.velocity * chip.elapsed + Vector3.down * (8 * chip.elapsed * chip.elapsed);
                Vector3 axis = Direction(chip.roll * chip.elapsed) * (chip.size * (1 - t * t));
                Diamond(p, axis, 0.64f, chip.color);
            }
            renderer.enabled = positions.Count > 0;
            if (!renderer.enabled) return;
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        private static Vector3 Direction(float radians) => new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0);

        private void DrawCut()
        {
            float fade = Mathf.Clamp01(after / 0.175f);
            float front = Mathf.Lerp(0, 0.76f, progress) + 0.24f * Mathf.Min(1, fade * 2.6f);
            float back = Mathf.Max(0, front - 0.61f * (1 - fade));
            if (front <= back) return;
            Color edge = surge ? Amber : Cyan;
            edge.a = 0.92f * (1 - fade);
            Color light = Ivory;
            light.a = 1 - fade;
            Ribbon(back, front, 1, surge ? 0.21f : 0.14f, edge);
            Ribbon(back, front, 1.025f, 0.061f, light);
            Ribbon(back, front, 1.19f, 0.016f, edge);
            if (surge) Ribbon(back, front, 0.76f, 0.039f, light);
        }

        private void Ribbon(float start, float end, float radius, float width, Color color)
        {
            // A skewed ellipse follows the weapon from the raised hand down through the guard.
            for (int i = 0; i <= 24; i++)
            {
                float u = i / 24f;
                float angle = Mathf.Lerp(2.09f, -0.49f, Mathf.Lerp(start, end, u));
                Vector3 n = Direction(angle);
                Vector3 p = origin + new Vector3(n.x * 0.94f - n.y * 0.28f, n.y * 0.83f, 0) * radius;
                Vector3 half = n * (width * Mathf.Sin(u * Mathf.PI) * (0.35f + 0.65f * u));
                int k = positions.Count;
                Vertex(p - half, color); Vertex(p + half, color);
                if (i != 0) Quad(k - 2, k - 1, k + 1, k);
            }
        }

        private void DrawHit()
        {
            float t = impactAge / 0.285f;
            float flight = 1 - (1 - t) * (1 - t);
            Color edge = blocked ? Red : surge ? Amber : Cyan;
            float size = surge ? 1.21f : 0.96f;
            int rays = surge ? 14 : 10;
            for (int i = 0; i < rays; i++)
            {
                Vector3 d = Direction(i * (2 * Mathf.PI / rays) + 0.28f);
                d.y *= 0.76f;
                float reach = (0.53f + (7 * i % 9) * 0.073f) * size;
                Vector3 p = hit + d * (reach * (0.13f + flight)) - Vector3.up * (0.35f * t * t);
                Color color = i % 3 == 0 ? Ivory : edge;
                color.a = 1 - t * t;
                Vector3 axis = d * (reach * (0.32f - 0.30f * flight));
                Diamond(p, axis, 0.18f + 0.35f * t, color);
                if (i % 3 == 1) Star(p + d * 0.16f, 0.101f * (1 - t), edge);
            }
            if (t < 0.55f) Star(hit, size * 0.43f * (1 - t / 0.55f), edge);
        }

        private void Star(Vector3 p, float scale, Color color)
        {
            Vector3 a = new Vector3(0.84f, 0.49f, 0) * scale;
            Vector3 b = new Vector3(-a.y, a.x, 0) * 0.84f;
            Diamond(p, a, 0.24f, color); Diamond(p, b, 0.26f, color);
            Diamond(p, a * 0.88f, 0.125f, Ivory); Diamond(p, b * 0.91f, 0.14f, Ivory);
        }

        private void Diamond(Vector3 p, Vector3 axis, float width, Color color)
        {
            Vector3 side = new Vector3(-axis.y, axis.x, 0) * width;
            int k = positions.Count;
            Vertex(p - axis, color); Vertex(p + side, color);
            Vertex(p + axis, color); Vertex(p - side, color);
            Quad(k, k + 1, k + 2, k + 3);
        }

        private void Vertex(Vector3 p, Color c) { positions.Add(p); colors.Add(c); }
        private void Quad(int a, int b, int c, int d)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }
    }
}
