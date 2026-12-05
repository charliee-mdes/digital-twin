// StudentWork: small toolkit for building low-poly scenery in code. Every mesh and material it makes
// is tracked so the whole course can be destroyed again (stopping Play, rebuilding, or tests).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StudentWork
{
    public sealed class CourseKit
    {
        readonly List<Object> created = new List<Object>();
        readonly Dictionary<(Color, float, bool), Material> materials = new Dictionary<(Color, float, bool), Material>();
        readonly Shader lit;
        readonly Mesh cube, cylinder, sphere;
        public Mesh CylinderMesh => cylinder;
        public Mesh SphereMesh => sphere;
        readonly Font font;
        Material textMaterial;

        public CourseKit()
        {
            lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Standard");
            cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            // The "New-" meshes are the ones GameObject > 3D Object uses: radius 0.5 (the others are radius 1).
            cylinder = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
            sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        public Material Mat(Color color, float smoothness = .15f, bool glow = false)
        {
            var key = (color, smoothness, glow);
            if (materials.TryGetValue(key, out var existing)) return existing;
            var m = Track(new Material(lit) { name = "Course " + ColorUtility.ToHtmlStringRGB(color), enableInstancing = true });
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (glow) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color * 1.6f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            materials[key] = m;
            return m;
        }

        public Transform Group(Transform parent, string name, Vector3 position = default, float yaw = 0)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            return t;
        }

        public GameObject Shape(Transform parent, string name, Mesh mesh, Vector3 position, Vector3 scale, Material material, Quaternion rotation)
        {
            var t = Group(parent, name, position);
            t.localRotation = rotation;
            t.localScale = scale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return t.gameObject;
        }

        /// Axis-aligned (in the parent's space, then yawed) box given by its centre and full size.
        public GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Color color, float yaw = 0, float smoothness = .15f) =>
            Shape(parent, name, cube, center, size, Mat(color, smoothness), Quaternion.Euler(0, yaw, 0));
        /// Upright cylinder standing on `bottom`.
        public GameObject Cylinder(Transform parent, string name, Vector3 bottom, float radius, float height, Color color, float smoothness = .15f) =>
            Shape(parent, name, cylinder, bottom + Vector3.up * height / 2, new Vector3(radius * 2, height / 2, radius * 2), Mat(color, smoothness), Quaternion.identity);
        public GameObject Ball(Transform parent, string name, Vector3 center, Vector3 size, Color color, bool glow = false) =>
            Shape(parent, name, sphere, center, size, Mat(color, .2f, glow), Quaternion.identity);
        public GameObject Rod(Transform parent, string name, Vector3 a, Vector3 b, float thickness, Color color) =>
            Shape(parent, name, cube, (a + b) / 2, new Vector3(thickness, thickness, Vector3.Distance(a, b)), Mat(color),
                Quaternion.LookRotation(b - a == Vector3.zero ? Vector3.forward : b - a));

        /// Many unit cubes merged into one renderer (windows, stripes, rails), so occlusion hiding treats them as one object.
        public sealed class Batch { public readonly List<CombineInstance> parts = new List<CombineInstance>(); }
        public void AddBox(Batch batch, Vector3 center, Vector3 size, float yaw = 0) =>
            batch.parts.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(center, Quaternion.Euler(0, yaw, 0), size) });
        public void AddRod(Batch batch, Vector3 a, Vector3 b, float thickness) =>
            batch.parts.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS((a + b) / 2,
                Quaternion.LookRotation(b - a == Vector3.zero ? Vector3.forward : b - a), new Vector3(thickness, thickness, Vector3.Distance(a, b))) });
        public GameObject Merge(Transform parent, string name, Batch batch, Color color, bool glow = false, float smoothness = .15f)
        {
            var mesh = Track(new Mesh { name = name });
            if (batch.parts.Count * 24 > 60000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(batch.parts.ToArray(), true, true);
            return Shape(parent, name, mesh, Vector3.zero, Vector3.one, Mat(color, smoothness, glow), Quaternion.identity);
        }

        /// Flat text facing -z of `parent` space after `yaw` (readable by a camera looking along +z).
        public TextMesh Label(Transform parent, string text, Vector3 position, float yaw, float height, Color color)
        {
            var t = Group(parent, "Text " + text, position, yaw);
            var mesh = t.gameObject.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.text = text;
            mesh.fontSize = 96;
            mesh.characterSize = height / 9.6f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontStyle = FontStyle.Bold;
            mesh.color = color;
            t.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial();
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return mesh;
        }

        // Depth-tested font material (the font's own material draws through walls); falls back to it if missing.
        Material TextMaterial()
        {
            if (textMaterial != null) return textMaterial;
            var shader = Shader.Find("StudentWork/Text3D");
            if (shader == null) return textMaterial = font.material;
            textMaterial = Track(new Material(shader) { name = "Course text", mainTexture = font.material.mainTexture });
            Font.textureRebuilt += OnFontRebuilt; // The dynamic font swaps its texture when it adds characters.
            return textMaterial;
        }

        void OnFontRebuilt(Font f) { if (f == font && textMaterial != null) textMaterial.mainTexture = f.material.mainTexture; }

        T Track<T>(T o) where T : Object { created.Add(o); return o; }

        public void DestroyAll()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            foreach (var o in created)
                if (o != null) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
            created.Clear();
            materials.Clear();
            textMaterial = null;
        }
    }
}
