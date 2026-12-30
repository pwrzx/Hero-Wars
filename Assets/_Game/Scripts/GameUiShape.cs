using UnityEngine;

namespace TowerTrials
{
    // Small, resolution-independent UI geometry, authored here rather than using text glyphs as icons.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GameUiShape : UnityEngine.UI.Image
    {
        public enum Shape { Plate, Restart, Forward, Pause, Artwork, Pennon, Crown, Shade, Blades, Lock }
        [SerializeField] private Shape shape;
        [SerializeField] private float corner = 8;

        public void Configure(Shape value, Color tint, float cornerSize = 8)
        {
            shape = value;
            color = tint;
            corner = cornerSize;
            SetVerticesDirty();
        }

        public void SetArtwork(Sprite artwork, bool sliced, float pixelScale = 1)
        {
            sprite = artwork;
            type = sliced ? Type.Sliced : Type.Simple;
            preserveAspect = !sliced;
            pixelsPerUnitMultiplier = pixelScale;
            Configure(Shape.Artwork, Color.white);
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            if (shape == Shape.Artwork)
            {
                base.OnPopulateMesh(mesh);
                return;
            }
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (shape == Shape.Shade)
            {
                // Frame the portrait without darkening the painted light behind the hero.
                void Row(float t, float opacity)
                {
                    var v = UnityEngine.UIVertex.simpleVert;
                    v.color = new Color(color.r, color.g, color.b, opacity);
                    v.position = new Vector2(rect.xMin, Mathf.Lerp(rect.yMin, rect.yMax, t));
                    mesh.AddVert(v);
                    v.position.x = rect.xMax;
                    mesh.AddVert(v);
                    int i = mesh.currentVertCount - 4;
                    if (i < 0) return;
                    mesh.AddTriangle(i, i + 2, i + 1);
                    mesh.AddTriangle(i + 1, i + 2, i + 3);
                }
                Row(0, 0.95f); Row(0.31f, 0.68f); Row(0.49f, 0.04f);
                Row(0.66f, 0.09f); Row(0.83f, 0.68f); Row(1, 0.98f);
                return;
            }
            if (shape == Shape.Pennon)
            {
                AddVertex(mesh, new Vector2(rect.xMin, rect.yMin));
                AddVertex(mesh, new Vector2(rect.xMax, rect.yMin));
                AddVertex(mesh, new Vector2(rect.xMax - corner, rect.center.y));
                AddVertex(mesh, new Vector2(rect.xMax, rect.yMax));
                AddVertex(mesh, new Vector2(rect.xMin, rect.yMax));
                mesh.AddTriangle(0, 1, 2); mesh.AddTriangle(0, 2, 4); mesh.AddTriangle(2, 3, 4);
                return;
            }
            if (shape == Shape.Plate)
            {
                float cut = Mathf.Min(corner, Mathf.Min(rect.width, rect.height) * 0.25f);
                AddVertex(mesh, rect.center);
                AddVertex(mesh, new Vector2(rect.xMin + cut, rect.yMin));
                AddVertex(mesh, new Vector2(rect.xMax - cut, rect.yMin));
                AddVertex(mesh, new Vector2(rect.xMax, rect.yMin + cut));
                AddVertex(mesh, new Vector2(rect.xMax, rect.yMax - cut));
                AddVertex(mesh, new Vector2(rect.xMax - cut, rect.yMax));
                AddVertex(mesh, new Vector2(rect.xMin + cut, rect.yMax));
                AddVertex(mesh, new Vector2(rect.xMin, rect.yMax - cut));
                AddVertex(mesh, new Vector2(rect.xMin, rect.yMin + cut));
                for (int i = 1; i <= 8; i++) mesh.AddTriangle(0, i, i == 8 ? 1 : i + 1);
                return;
            }

            float size = Mathf.Min(rect.width, rect.height);
            float stroke = size * 0.075f;
            Vector2 center = rect.center;
            if (shape == Shape.Blades)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 Point(float x, float y) => center + new Vector2(x * side, y) * size;
                    Segment(mesh, Point(-0.37f, -0.37f), Point(0.29f, 0.29f), size * 0.105f);
                    Segment(mesh, Point(-0.36f, -0.08f), Point(-0.08f, -0.36f), size * 0.09f);
                    int i = mesh.currentVertCount;
                    AddVertex(mesh, Point(0.22f, 0.31f));
                    AddVertex(mesh, Point(0.42f, 0.42f));
                    AddVertex(mesh, Point(0.31f, 0.22f));
                    mesh.AddTriangle(i, i + 1, i + 2);
                }
                return;
            }
            if (shape == Shape.Lock)
            {
                Segment(mesh, center + new Vector2(-0.33f, -0.12f) * size,
                    center + new Vector2(0.33f, -0.12f) * size, size * 0.46f);
                for (int step = 0; step < 10; step++)
                    Segment(mesh, center + (Vector2.up * 0.1f + Circle(step * 18) * 0.22f) * size,
                        center + (Vector2.up * 0.1f + Circle((step + 1) * 18) * 0.22f) * size, stroke * 1.6f);
                return;
            }
            if (shape == Shape.Crown)
            {
                Vector2 Point(float x, float y) => center + new Vector2(x, y) * size;
                AddVertex(mesh, Point(-0.34f, -0.19f));
                AddVertex(mesh, Point(-0.48f, 0.29f));
                AddVertex(mesh, Point(-0.19f, 0.08f));
                AddVertex(mesh, Point(0, 0.43f));
                AddVertex(mesh, Point(0.19f, 0.08f));
                AddVertex(mesh, Point(0.48f, 0.29f));
                AddVertex(mesh, Point(0.34f, -0.19f));
                mesh.AddTriangle(0, 1, 2); mesh.AddTriangle(2, 3, 4); mesh.AddTriangle(4, 5, 6);
                mesh.AddTriangle(0, 2, 4); mesh.AddTriangle(0, 4, 6);
                Segment(mesh, Point(-0.33f, -0.32f), Point(0.33f, -0.32f), size * 0.11f);
                return;
            }
            if (shape == Shape.Pause)
            {
                Segment(mesh, center + new Vector2(-size * 0.18f, -size * 0.3f), center + new Vector2(-size * 0.18f, size * 0.3f), stroke * 1.6f);
                Segment(mesh, center + new Vector2(size * 0.18f, -size * 0.3f), center + new Vector2(size * 0.18f, size * 0.3f), stroke * 1.6f);
                return;
            }
            if (shape == Shape.Restart)
            {
                const int steps = 28;
                float radius = size * 0.33f;
                for (int i = 0; i < steps; i++)
                    Segment(mesh, center + Circle(55 + i * 270f / steps) * radius,
                        center + Circle(55 + (i + 1) * 270f / steps) * radius, stroke);
                Vector2 tip = center + Circle(325) * radius;
                Vector2 tangent = Circle(325 + 90);
                Vector2 normal = new Vector2(-tangent.y, tangent.x);
                Segment(mesh, tip, tip - tangent * size * 0.23f + normal * size * 0.17f, stroke);
                Segment(mesh, tip, tip - tangent * size * 0.23f - normal * size * 0.17f, stroke);
            }
            else
            {
                Vector2 tip = center + new Vector2(size * 0.3f, 0);
                Segment(mesh, center - new Vector2(size * 0.3f, 0), tip, stroke);
                Segment(mesh, tip, center + new Vector2(size * 0.05f, size * 0.25f), stroke);
                Segment(mesh, tip, center + new Vector2(size * 0.05f, -size * 0.25f), stroke);
            }
        }

        private static Vector2 Circle(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        private void AddVertex(UnityEngine.UI.VertexHelper mesh, Vector2 position)
        {
            var vertex = UnityEngine.UIVertex.simpleVert;
            vertex.position = position;
            vertex.color = color;
            mesh.AddVert(vertex);
        }

        private void Segment(UnityEngine.UI.VertexHelper mesh, Vector2 a, Vector2 b, float width)
        {
            Vector2 direction = (b - a).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x) * (width * 0.5f);
            int index = mesh.currentVertCount;
            AddVertex(mesh, a - normal);
            AddVertex(mesh, a + normal);
            AddVertex(mesh, b + normal);
            AddVertex(mesh, b - normal);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
