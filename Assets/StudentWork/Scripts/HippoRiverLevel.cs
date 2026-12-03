// StudentWork: after the elephant drinks at the water basin, the savannah course is replaced by a
// level fit for a hippo: the trail becomes a river with mud banks and pools at each end, reeds and
// cattails line the banks, lily pads float on the water, rounded rocks sit in the shallows, grass
// covers greener ground, and leafy trees replace the acacias. A copy of the feeding bush stays on
// dry ground; eating from it switches back to the savannah, and the basin works again.
// With swapToHippo on, the elephant becomes the hippo in the river level and turns back on the savannah
// (see HippoBodySwap; the elephant stays when the hippo model isn't restored). Camera and tracking are never
// touched, and the animal keeps its position.
// Everything is built in code and nothing is saved: stopping Play restores the savannah.
using System.Collections.Generic;
using DigiPhant;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace StudentWork
{
    [DisallowMultipleComponent]
    public class HippoRiverLevel : MonoBehaviour
    {
        [Tooltip("Drink trigger to listen to; found on this object when empty.")]
        public WaterBasinDrink drinkTrigger;
        [Tooltip("Eat trigger used in the river level; found on this object when empty. Keep it disabled: this enables it.")]
        public FeedingBushEat eatTrigger;
        [Tooltip("Savannah course root to replace; found by name when empty.")]
        public Transform savannahCourse;
        [Min(1)] public float riverWidth = 7;
        [Min(0)] public float bankWidth = 1.6f;
        [Tooltip("Seconds to fade out, and again to fade back in, around the swap.")]
        [Min(0)] public float fadeSeconds = .4f;
        [Tooltip("Keeps reeds, rocks and trees this far from the elephant so it is not standing inside them.")]
        [Min(0)] public float clearanceAroundElephant = 3;
        public int seed = 20261128;
        [Tooltip("Swap the elephant for the hippo while the river level is showing (needs the restored hippo model).")]
        public bool swapToHippo = true;
        public bool IsRiver { get; private set; }
        /// True while fading out, swapping the level, or fading back in.
        public bool IsTransitioning => fadeStage != 0;

        // Same route as SavannahCourseGenerator layout 4, in course-local coordinates.
        static readonly Vector3[] Route = {
            new Vector3(0,0,0), new Vector3(0,0,6), new Vector3(-14,0,6),
            new Vector3(-19,0,1), new Vector3(-19,0,-12), new Vector3(-14,0,-17),
            new Vector3(14,0,-17), new Vector3(19,0,-12), new Vector3(19,0,13),
            new Vector3(14,0,18), new Vector3(-16,0,18)
        };
        // The acacia positions from the same layout; trees too close to the river are skipped.
        static readonly Vector2[] TreeSpots = {
            new Vector2(-26,-24), new Vector2(-26,-10), new Vector2(-26,6), new Vector2(-26,24),
            new Vector2(-14,-26), new Vector2(0,-26), new Vector2(14,-26), new Vector2(26,-24),
            new Vector2(26,-8), new Vector2(26,8), new Vector2(26,24), new Vector2(12,26),
            new Vector2(-4,26), new Vector2(-20,26), new Vector2(-10,-5), new Vector2(2,-8),
            new Vector2(9,6), new Vector2(-8,12)
        };
        const float HalfSize = 30;

        float fade;
        int fadeStage; // 0 idle, 1 fading out, 2 fading in
        bool fadeToRiver;
        Transform riverRoot;
        uint random;
        Material template;
        Vector3 elephantLocal;
        readonly List<Object> created = new List<Object>();
        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        HippoBodySwap body;

        void OnEnable()
        {
            if (drinkTrigger == null) drinkTrigger = GetComponent<WaterBasinDrink>();
            if (eatTrigger == null) eatTrigger = GetComponent<FeedingBushEat>();
            if (drinkTrigger != null) drinkTrigger.ActionFinished += OnDrinkFinished;
            if (eatTrigger != null) eatTrigger.ActionFinished += OnEatFinished;
        }
        void OnDisable()
        {
            if (drinkTrigger != null) drinkTrigger.ActionFinished -= OnDrinkFinished;
            if (eatTrigger != null) eatTrigger.ActionFinished -= OnEatFinished;
        }
        void OnDestroy() => DestroyCreated();

        void OnDrinkFinished() { if (!IsRiver) StartFade(true); }
        void OnEatFinished() { if (IsRiver) StartFade(false); }
        void StartFade(bool toRiver)
        {
            if (fadeStage != 0) return;
            fadeToRiver = toRiver;
            fadeStage = 1;
        }

        void Update()
        {
            if (fadeStage == 0) return;
            float step = fadeSeconds <= 0 ? 1 : Time.unscaledDeltaTime / fadeSeconds;
            if (fadeStage == 1)
            {
                fade = Mathf.Min(1, fade + step);
                if (fade >= 1)
                {
                    if (fadeToRiver) BecomeRiver(); else BecomeSavannah();
                    fadeStage = 2;
                }
            }
            else
            {
                fade = Mathf.Max(0, fade - step);
                if (fade <= 0) fadeStage = 0;
            }
        }

        void OnGUI()
        {
            if (fade <= 0) return;
            GUI.depth = -1000; // Above the DigiPhant panel.
            var previous = GUI.color;
            GUI.color = new Color(.82f, .92f, .96f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        [ContextMenu("Become river now")]
        public void BecomeRiver()
        {
            if (IsRiver) return;
            if (savannahCourse == null) savannahCourse = FindCourse();
            var ground = savannahCourse != null ? savannahCourse.Find("Ground") : null;
            var groundRenderer = ground != null ? ground.GetComponent<MeshRenderer>() : null;
            template = groundRenderer != null ? groundRenderer.sharedMaterial : null;
            if (template == null) { Debug.LogWarning("HippoRiverLevel: no Savannah course with a Ground found."); return; }
            random = unchecked((uint)seed);
            var root = riverRoot = new GameObject("Hippo River").transform;
            root.SetPositionAndRotation(savannahCourse.position, savannahCourse.rotation);
            var locomotion = GetComponent<DigiPhantLocomotion>();
            var travel = locomotion != null ? locomotion.travelRoot : null;
            elephantLocal = travel != null ? root.InverseTransformPoint(travel.position) : new Vector3(1e6f, 0, 1e6f);
            var occluders = Build(root, out var bush);
            savannahCourse.gameObject.SetActive(false);
            if (drinkTrigger != null) drinkTrigger.enabled = false; // The basin is gone.
            if (eatTrigger != null && bush != null) { eatTrigger.SetLandmark(bush); eatTrigger.enabled = true; }
            var hider = FindAnyObjectByType<CameraOcclusionHider>();
            if (hider != null) foreach (var group in occluders) hider.AddOccluders(group);
            if (swapToHippo && locomotion != null)
            {
                body ??= new HippoBodySwap(locomotion, eatTrigger);
                body.ToHippo();
            }
            IsRiver = true;
        }

        [ContextMenu("Return to savannah now")]
        public void BecomeSavannah()
        {
            if (!IsRiver) return;
            if (eatTrigger != null) eatTrigger.enabled = false;
            body?.ToElephant();
            if (riverRoot != null) Destroy(riverRoot.gameObject);
            riverRoot = null;
            DestroyCreated();
            if (savannahCourse != null) savannahCourse.gameObject.SetActive(true);
            if (drinkTrigger != null) drinkTrigger.enabled = true;
            IsRiver = false;
        }

        void DestroyCreated()
        {
            foreach (var o in created) if (o != null) Destroy(o);
            created.Clear();
            materials.Clear();
        }

        static Transform FindCourse()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name.StartsWith("Savannah Course")) return go.transform;
            return null;
        }

        // Returns the groups tall enough to block the camera (reeds, rocks, trees).
        List<Transform> Build(Transform root, out Transform bush)
        {
            float riverHalf = riverWidth / 2, bankHalf = riverHalf + bankWidth;
            // The feeding bush comes along, moved back onto dry ground if the river would cover it.
            bush = null;
            Vector3 bushSpot = new Vector3(1e6f, 0, 1e6f);
            foreach (var t in savannahCourse.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("Feeding bush"))
                {
                    bushSpot = ClearOfRiver(savannahCourse.InverseTransformPoint(t.position), bankHalf + 1.3f);
                    bush = Instantiate(t.gameObject, root).transform;
                    bush.name = "Feeding bush";
                    bush.localPosition = bushSpot;
                    bush.localRotation = Quaternion.Inverse(savannahCourse.rotation) * t.rotation;
                    break;
                }
            var ground = Part(root, "Ground", Rings(new[] { -.5f, .5f }, new[] { .7071068f, .7071068f }, 4, 45),
                new Vector3(0, -.01f, 0), new Vector3(HalfSize * 2, .06f, HalfSize * 2), Mat(.36f, .52f, .20f));
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // River: mud ribbon under a water ribbon, with a round pool at each end. Each layer sits
            // .015 above the one below (ground top is .02): closer layers z-fight with the near clip at .05.
            // Pools sit .001 above their ribbon; they share its material, so any overlap fight is invisible.
            Part(root, "Mud banks", Ribbon(bankHalf), new Vector3(0, .035f, 0), Vector3.one, Mat(.40f, .30f, .18f));
            Part(root, "River", Ribbon(riverHalf), new Vector3(0, .05f, 0), Vector3.one, Mat(.14f, .40f, .50f, .7f));
            foreach (var end in new[] { Route[0], Route[Route.Length - 1] })
            {
                Part(root, "Pool bank", Disc(bankHalf + 1.2f), end + new Vector3(0, .036f, 0), Vector3.one, Mat(.40f, .30f, .18f));
                Part(root, "Pool", Disc(riverHalf + 1.2f), end + new Vector3(0, .051f, 0), Vector3.one, Mat(.14f, .40f, .50f, .7f));
            }

            var reeds = Group(root, "Reeds");
            float length = RouteLength();
            var blade = Rings(new[] { 0f, 1f }, new[] { .045f, .012f }, 4);
            var head = Rings(new[] { -.5f, .5f }, new[] { .06f, .06f }, 6);
            for (int side = -1; side <= 1; side += 2)
                for (float d = .8f; d < length; d += 1.7f)
                {
                    if (Next() < .2f) continue;
                    Vector3 p = PointAt(d, side * (riverHalf + bankWidth * .55f + (Next() - .5f) * .8f));
                    if (DistanceToRoute(p) < riverHalf + .2f || NearElephant(p) || Flat(p - bushSpot) < 2.2f) continue;
                    ReedClump(reeds, p, blade, head, Next() < .5f ? Mat(.42f, .55f, .20f) : Mat(.62f, .60f, .30f));
                }

            // Lily pads (some flowering) on the water.
            var pads = new List<CombineInstance>();
            var flowers = new List<CombineInstance>();
            var pad = Rings(new[] { 0f, .02f }, new[] { 1f, 1f }, 7);
            var flower = Rings(new[] { 0f, .12f, .18f }, new[] { .06f, .14f, .03f }, 5);
            for (float d = 1.5f; d < length; d += 2.2f)
            {
                if (Next() < .45f) continue;
                Vector3 p = PointAt(d, (Next() * 2 - 1) * (riverHalf - .8f));
                if (DistanceToRoute(p) > riverHalf - .5f) continue;
                float r = .35f + Next() * .3f;
                pads.Add(Instance(pad, p + Vector3.up * .062f, Quaternion.Euler(0, Next() * 360, 0), new Vector3(r, 1, r)));
                if (Next() < .25f) flowers.Add(Instance(flower, p + Vector3.up * .08f, Quaternion.identity, Vector3.one));
            }
            Part(root, "Lily pads", Combine(pads), Vector3.zero, Vector3.one, Mat(.25f, .55f, .22f));
            if (flowers.Count > 0) Part(root, "Lily flowers", Combine(flowers), Vector3.zero, Vector3.one, Mat(.95f, .62f, .76f));

            // Rounded rocks half-sunk in the shallows and banks.
            var rocks = Group(root, "Rocks");
            var rock = Rings(new[] { -.35f, 0f, .3f, .5f }, new[] { .85f, 1f, .75f, .25f }, 7);
            for (int i = 0, placed = 0; i < 40 && placed < 12; i++)
            {
                Vector3 p = PointAt(Next() * length, (Next() * 2 - 1) * (riverHalf + bankWidth * .5f));
                if (NearElephant(p) || Flat(p - bushSpot) < 2.5f) continue;
                float size = .7f + Next() * .8f;
                var r = Part(rocks, "Rock", rock, p, new Vector3(size, size * (.6f + Next() * .3f), size * (.8f + Next() * .3f)), Mat(.42f, .38f, .34f));
                r.transform.localRotation = Quaternion.Euler(0, Next() * 360, 0);
                placed++;
            }

            // Grass tufts on dry ground, merged into chunks per colour (too short to block the camera).
            var grassBlade = Rings(new[] { 0f, 1f }, new[] { .04f, .008f }, 3);
            var grass = new List<CombineInstance>[2, 16];
            for (int i = 0; i < 900; i++)
            {
                var p = new Vector3((Next() * 2 - 1) * (HalfSize - 1), 0, (Next() * 2 - 1) * (HalfSize - 1));
                if (DistanceToRoute(p) < bankHalf + .2f || PoolDistance(p) < bankHalf + 1.4f) continue;
                int chunk = Mathf.Clamp((int)((p.x + HalfSize) / 15), 0, 3) * 4 + Mathf.Clamp((int)((p.z + HalfSize) / 15), 0, 3);
                int colour = Next() < .5f ? 0 : 1;
                var list = grass[colour, chunk] ??= new List<CombineInstance>();
                for (int b = 0; b < 3; b++)
                    list.Add(Instance(grassBlade, p + new Vector3((Next() - .5f) * .2f, 0, (Next() - .5f) * .2f),
                        Quaternion.Euler((Next() - .5f) * 30, Next() * 360, (Next() - .5f) * 30), new Vector3(1, .25f + Next() * .3f, 1)));
            }
            var meadow = Group(root, "Grass");
            for (int c = 0; c < 2; c++)
                for (int k = 0; k < 16; k++)
                    if (grass[c, k] != null)
                        Part(meadow, "Grass", Combine(grass[c, k]), Vector3.zero, Vector3.one, c == 0 ? Mat(.30f, .50f, .16f) : Mat(.45f, .60f, .22f));

            // Leafy trees in place of the acacias, away from the water.
            var trees = Group(root, "Leafy trees");
            var trunk = Rings(new[] { -.5f, .5f }, new[] { .5f, .5f }, 7);
            var blob = Rings(new[] { -.5f, -.25f, .15f, .5f }, new[] { .3f, .5f, .45f, .15f }, 8);
            foreach (var spot in TreeSpots)
            {
                var p = new Vector3(spot.x, 0, spot.y);
                if (DistanceToRoute(p) < bankHalf + 2.2f || PoolDistance(p) < bankHalf + 3 || NearElephant(p) || Flat(p - bushSpot) < 3.5f) continue;
                var tree = Group(trees, "Tree");
                tree.localPosition = p;
                tree.localRotation = Quaternion.Euler(0, Next() * 360, 0);
                float h = 3.2f + Next() * 1.4f, w = 2.6f + Next() * 1.2f;
                Part(tree, "Trunk", trunk, new Vector3(0, h * .3f, 0), new Vector3(.45f, h * .6f, .45f), Mat(.30f, .21f, .12f));
                for (int b = 0; b < 3; b++)
                    Part(tree, "Canopy", blob, new Vector3((Next() - .5f) * w * .5f, h * .75f + b * .35f, (Next() - .5f) * w * .5f),
                        new Vector3(w, w * .8f, w) * (1 - b * .18f), b % 2 == 0 ? Mat(.20f, .40f, .14f) : Mat(.27f, .48f, .17f));
            }
            var occluders = new List<Transform> { reeds, rocks, trees };
            if (bush != null) occluders.Add(bush);
            return occluders;
        }

        void ReedClump(Transform parent, Vector3 position, Mesh blade, Mesh head, Material bladeMaterial)
        {
            var blades = new List<CombineInstance>();
            var heads = new List<CombineInstance>();
            int count = 5 + (int)(Next() * 4);
            for (int i = 0; i < count; i++)
            {
                var basePoint = new Vector3((Next() - .5f) * .9f, 0, (Next() - .5f) * .9f);
                var tilt = Quaternion.Euler((Next() - .5f) * 24, Next() * 360, (Next() - .5f) * 24);
                float height = 1.1f + Next() * .9f;
                blades.Add(Instance(blade, basePoint, tilt, new Vector3(1, height, 1)));
                if (Next() < .4f) heads.Add(Instance(head, basePoint + tilt * new Vector3(0, height * .8f, 0), tilt, new Vector3(1, .28f, 1)));
            }
            var mesh = Combine(blades);
            var materialsUsed = new List<Material> { bladeMaterial };
            if (heads.Count > 0)
            {
                var parts = new[] { new CombineInstance { mesh = mesh, transform = Matrix4x4.identity },
                                    new CombineInstance { mesh = Combine(heads), transform = Matrix4x4.identity } };
                mesh = Track(new Mesh());
                mesh.CombineMeshes(parts, false, false);
                materialsUsed.Add(Mat(.36f, .22f, .12f));
            }
            var clump = Part(parent, "Reed clump", mesh, position, Vector3.one, bladeMaterial);
            clump.GetComponent<MeshRenderer>().sharedMaterials = materialsUsed.ToArray();
        }

        // ---- Route helpers (course-local, y = 0) ----
        static float RouteLength()
        {
            float total = 0;
            for (int i = 1; i < Route.Length; i++) total += Vector3.Distance(Route[i - 1], Route[i]);
            return total;
        }
        static Vector3 PointAt(float distance, float sideOffset)
        {
            for (int i = 1; i < Route.Length; i++)
            {
                float segment = Vector3.Distance(Route[i - 1], Route[i]);
                if (distance <= segment || i == Route.Length - 1)
                {
                    Vector3 direction = (Route[i] - Route[i - 1]).normalized;
                    return Vector3.Lerp(Route[i - 1], Route[i], Mathf.Clamp01(distance / segment))
                        + Vector3.Cross(Vector3.up, direction) * sideOffset;
                }
                distance -= segment;
            }
            return Route[Route.Length - 1];
        }
        static float DistanceToRoute(Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 1; i < Route.Length; i++)
            {
                Vector3 a = Route[i - 1], ab = Route[i] - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                Vector3 d = p - (a + ab * t); d.y = 0;
                best = Mathf.Min(best, d.magnitude);
            }
            return best;
        }
        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
        // Pushes a point straight away from the route until it is at least minDistance from it.
        static Vector3 ClearOfRiver(Vector3 p, float minDistance)
        {
            for (int pass = 0; pass < 4; pass++) // A push away from one segment can approach another.
            {
                float best = float.MaxValue; Vector3 nearest = p;
                for (int i = 1; i < Route.Length; i++)
                {
                    Vector3 a = Route[i - 1], ab = Route[i] - a;
                    Vector3 q = a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                    float d = Flat(p - q);
                    if (d < best) { best = d; nearest = q; }
                }
                if (best >= minDistance) break;
                Vector3 away = p - nearest; away.y = 0;
                p = nearest + (away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.right) * minDistance + Vector3.up * p.y;
            }
            return p;
        }
        static float PoolDistance(Vector3 p)
        {
            Vector3 a = p - Route[0], b = p - Route[Route.Length - 1];
            a.y = b.y = 0;
            return Mathf.Min(a.magnitude, b.magnitude);
        }
        bool NearElephant(Vector3 p)
        {
            Vector3 d = p - elephantLocal; d.y = 0;
            return d.magnitude < clearanceAroundElephant;
        }

        // ---- Building helpers ----
        float Next() { random = unchecked(random * 1664525u + 1013904223u); return (random >> 8) / 16777216f; }

        Material Mat(float r, float g, float b, float smoothness = 0)
        {
            var color = new Color(r, g, b, smoothness); // Alpha only keys the cache.
            if (materials.TryGetValue(color, out var existing)) return existing;
            var m = Track(new Material(template) { name = "Hippo river " + r + "," + g + "," + b, enableInstancing = true });
            var c = new Color(r, g, b, 1);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            materials[color] = m;
            return m;
        }

        T Track<T>(T o) where T : Object { created.Add(o); return o; }

        static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform;
        }
        GameObject Part(Transform parent, string name, Mesh mesh, Vector3 position, Vector3 scale, Material material)
        {
            var t = Group(parent, name); t.localPosition = position; t.localScale = scale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return t.gameObject;
        }
        static CombineInstance Instance(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale) =>
            new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(position, rotation, scale) };
        Mesh Combine(List<CombineInstance> parts)
        {
            var mesh = Track(new Mesh());
            if (parts.Count * 64 > 60000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(parts.ToArray(), true, true);
            return mesh;
        }

        // Flat-shaded low-poly solid of revolution, in the same style as the Savannah course meshes.
        Mesh Rings(float[] heights, float[] radii, int sides, float offset = 0)
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            Vector3 Point(int ring, int side)
            {
                float a = (side * 360f / sides + offset) * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a) * radii[ring], heights[ring], Mathf.Sin(a) * radii[ring]);
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
            }
            for (int side = 0; side < sides; side++)
            {
                for (int ring = 0; ring < heights.Length - 1; ring++)
                {
                    Tri(Point(ring, side), Point(ring + 1, side), Point(ring + 1, side + 1));
                    Tri(Point(ring, side), Point(ring + 1, side + 1), Point(ring, side + 1));
                }
                Tri(new Vector3(0, heights[0], 0), Point(0, side), Point(0, side + 1));
                int top = heights.Length - 1;
                Tri(new Vector3(0, heights[top], 0), Point(top, side + 1), Point(top, side));
            }
            var mesh = Track(new Mesh());
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        Mesh Disc(float radius) => Rings(new[] { 0f, .001f }, new[] { radius, radius }, 16);

        // Flat strip along the route, mitred at the corners (like the course's path, but any width).
        Mesh Ribbon(float halfWidth)
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            for (int i = 0; i < Route.Length; i++)
            {
                Vector3 incoming = i == 0 ? (Route[1] - Route[0]).normalized : (Route[i] - Route[i - 1]).normalized;
                Vector3 outgoing = i == Route.Length - 1 ? incoming : (Route[i + 1] - Route[i]).normalized;
                Vector3 normal = Vector3.Cross(Vector3.up, outgoing);
                Vector3 miter = (Vector3.Cross(Vector3.up, incoming) + normal).normalized;
                Vector3 offset = miter * (halfWidth / Vector3.Dot(miter, normal));
                vertices.Add(Route[i] - offset); vertices.Add(Route[i] + offset);
                if (i == Route.Length - 1) continue;
                int a = i * 2, b = (i + 1) * 2;
                triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
            }
            var mesh = Track(new Mesh());
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
