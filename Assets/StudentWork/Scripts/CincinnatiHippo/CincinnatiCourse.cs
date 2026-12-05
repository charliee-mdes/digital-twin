// StudentWork: the Cincinnati Hippo course, built in code at Play (nothing is saved). The hippo starts in
// the Queen City Zoo's hippo enclosure, walks out through the broken gate, along a downtown street of
// colourful Italianate rowhouses past a fountain plaza and a chili parlor, and finishes at the
// riverfront promenade, with the river, a blue suspension bridge and the far-shore skyline beyond.
// All names are fictional. The walkable area is a union of rectangles minus the fountain; Clamp keeps
// the hippo inside it and lets it slide along the edges (wired to DigiPhantLocomotion.constrainTravel).
using System.Collections.Generic;
using UnityEngine;

namespace StudentWork
{
    [DisallowMultipleComponent]
    public class CincinnatiCourse : MonoBehaviour
    {
        public const string Gate = "Broken gate", Fountain = "Fountain", ChiliParlor = "Chili parlor", RiverRailing = "River railing";

        [Tooltip("Builds the course in Awake. Off only for tests and tools that call Build themselves.")]
        public bool buildOnAwake = true;
        public int seed = 513;

        public Vector3 StartPosition => transform.TransformPoint(new Vector3(0, 0, -24));
        public Quaternion StartRotation => transform.rotation;
        public IReadOnlyList<Transform> Occluders => occluders;

        // Walkable rectangles for the hippo's centre (course-local x0, z0, x1, z1); they already allow for its body.
        static readonly Rect[] Walkable =
        {
            Rect.MinMaxRect(-10.5f, -33f, 10.5f, -19.5f),  // Hippo enclosure
            Rect.MinMaxRect(-2.5f, -20f, 2.5f, -16.5f),    // Through the gate
            Rect.MinMaxRect(-3.5f, -17f, 3.5f, 20f),       // Main street
            Rect.MinMaxRect(-8.5f, -2f, 8.5f, 10f),        // Fountain plaza
            Rect.MinMaxRect(-20f, 19f, 20f, 24.5f),        // Riverfront promenade
        };
        static readonly Vector2 FountainCentre = new Vector2(0, 4), PoolCentre = new Vector2(-5, -27.5f);
        // Blocked circles: centre and radius (the scenery's radius plus room for the hippo's head).
        static readonly (Vector2 centre, float radius)[] Blocked = { (FountainCentre, 4.6f), (PoolCentre, 5.6f), (new Vector2(5.5f, -21), 1.5f) };
        // Blocked rectangles inside walkable areas: the keeper shed and the crate stack.
        static readonly Rect[] BlockedRects = { Rect.MinMaxRect(4.9f, -33.5f, 11f, -28.4f), Rect.MinMaxRect(6.1f, -24f, 10f, -20.4f) };

        // Palette: bright, saturated, cartoon caper.
        static readonly Color Grass = CourseKit.Hex("6CBF4A"), Dirt = CourseKit.Hex("C9A16B"), Water = CourseKit.Hex("3FA9E0"),
            Asphalt = CourseKit.Hex("4A4D57"), Sidewalk = CourseKit.Hex("D9D2C3"), Brick = CourseKit.Hex("C4664F"),
            Stone = CourseKit.Hex("E3DCCB"), ZooGreen = CourseKit.Hex("2F7D4F"), Iron = CourseKit.Hex("2E3440"),
            White = CourseKit.Hex("FFF8EC"), Glass = CourseKit.Hex("35506E"), Yellow = CourseKit.Hex("FFD23F"),
            Amber = CourseKit.Hex("FF9F1C"), BridgeBlue = CourseKit.Hex("2F6FDB"), Trunk = CourseKit.Hex("7A5230"),
            Leaf = CourseKit.Hex("3E9E3E"), LeafLight = CourseKit.Hex("5DBB4F"), Rock = CourseKit.Hex("8E8A84");
        static readonly Color[] HouseColours =
        {
            CourseKit.Hex("E85D75"), CourseKit.Hex("F2A541"), CourseKit.Hex("4FB0C6"), CourseKit.Hex("8E6CCF"),
            CourseKit.Hex("5BBF7A"), CourseKit.Hex("F25F3A"), CourseKit.Hex("F7CB4D"), CourseKit.Hex("3E7CB1"),
        };
        static readonly Color[] CarColours = { CourseKit.Hex("E63946"), CourseKit.Hex("F4D35E"), CourseKit.Hex("2A9D8F"), CourseKit.Hex("FFFFFF"), CourseKit.Hex("7B2CBF") };

        CourseKit kit;
        Transform root;
        readonly Dictionary<string, Transform> landmarks = new Dictionary<string, Transform>();
        readonly List<Transform> occluders = new List<Transform>();
        readonly List<Renderer> blinkers = new List<Renderer>();
        Transform spray, boat;
        Material amberOn, amberOff;
        uint random;

        void Awake() { if (buildOnAwake) Build(); }
        void OnDestroy() => Clear();

        // Buildings, trees and props that block the chase camera fade out, as the savannah's trees do.
        void Start()
        {
            var locomotion = FindFirstObjectByType<DigiPhant.DigiPhantLocomotion>();
            if (locomotion == null || locomotion.followCamera == null) return;
            var hider = locomotion.followCamera.GetComponent<CameraOcclusionHider>();
            if (hider == null) hider = locomotion.followCamera.gameObject.AddComponent<CameraOcclusionHider>();
            foreach (var root in occluders) hider.AddOccluders(root);
        }

        public Transform Landmark(string name) => landmarks.TryGetValue(name, out var t) ? t : null;

        /// Keeps the hippo's centre inside the walkable area. Blocked moves slide along the edge; a hippo that
        /// starts outside the area (moved by hand) moves freely so it is never stuck.
        public Vector3 Clamp(Vector3 from, Vector3 to)
        {
            if (!IsWalkable(from) || IsWalkable(to)) return to;
            var alongX = new Vector3(to.x, to.y, from.z);
            var alongZ = new Vector3(from.x, to.y, to.z);
            bool x = IsWalkable(alongX), z = IsWalkable(alongZ);
            if (x && z) return Mathf.Abs(to.x - from.x) >= Mathf.Abs(to.z - from.z) ? alongX : alongZ;
            if (x) return alongX;
            if (z) return alongZ;
            return new Vector3(from.x, to.y, from.z);
        }

        public bool IsWalkable(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            var flat = new Vector2(p.x, p.z);
            foreach (var (centre, radius) in Blocked) if ((flat - centre).sqrMagnitude < radius * radius) return false;
            foreach (var r in BlockedRects) if (r.Contains(flat)) return false;
            foreach (var r in Walkable) if (r.Contains(flat)) return true;
            return false;
        }

        public void Clear()
        {
            if (root != null) { if (Application.isPlaying) Destroy(root.gameObject); else DestroyImmediate(root.gameObject); }
            root = null;
            kit?.DestroyAll();
            landmarks.Clear(); occluders.Clear(); blinkers.Clear();
        }

        public Transform Build()
        {
            Clear();
            kit = new CourseKit();
            random = (uint)seed;
            root = kit.Group(transform, "Cincinnati course");
            amberOn = kit.Mat(Amber, .3f, true);
            amberOff = kit.Mat(Amber * .45f, .3f);
            BuildGround();
            BuildZoo();
            BuildStreet();
            BuildPlaza();
            BuildRowhouses();
            BuildRiverfront();
            return root;
        }

        void Update()
        {
            if (root == null) return;
            float t = Time.time;
            bool on = Mathf.Repeat(t, .8f) < .4f;
            foreach (var r in blinkers) if (r) r.sharedMaterial = on ? amberOn : amberOff;
            if (spray) spray.localScale = new Vector3(1, 1 + Mathf.Sin(t * 5) * .12f, 1);
            if (boat) boat.localPosition = new Vector3(-30 + Mathf.PingPong(t * 1.2f, 50), Mathf.Sin(t * 1.5f) * .08f - .15f, 52);
        }

        // ---------------------------------------------------------------- Ground
        void BuildGround()
        {
            var g = kit.Group(root, "Ground");
            kit.Box(g, "Grass", new Vector3(0, -.05f, -66.5f), new Vector3(320, .1f, 187), Grass); // Ends at the river wall (z = 27).
            kit.Box(g, "Enclosure dirt", new Vector3(0, .005f, -26.5f), new Vector3(24, .02f, 17), Dirt);
            kit.Box(g, "Street", new Vector3(0, .01f, 2), new Vector3(12, .02f, 38), Asphalt);
            kit.Box(g, "Sidewalk west", new Vector3(-7, .06f, 2), new Vector3(2, .12f, 38), Sidewalk);
            kit.Box(g, "Sidewalk east", new Vector3(7, .06f, 2), new Vector3(2, .12f, 38), Sidewalk);
            kit.Box(g, "Plaza", new Vector3(0, .02f, 4), new Vector3(24, .04f, 14), Brick); // Just above the street: the hippo walks at y = 0.
            kit.Box(g, "Promenade", new Vector3(0, .02f, 23), new Vector3(52, .04f, 8), Stone);
            var dashes = new CourseKit.Batch();
            for (float z = -15; z < -4; z += 3) kit.AddBox(dashes, new Vector3(0, .025f, z), new Vector3(.25f, .01f, 1.5f));
            for (float z = 12; z < 19; z += 3) kit.AddBox(dashes, new Vector3(0, .025f, z), new Vector3(.25f, .01f, 1.5f));
            kit.Merge(g, "Lane dashes", dashes, Yellow);
            var stripes = new CourseKit.Batch();
            foreach (float z in new[] { -4.2f, 11.6f })
                for (float x = -5; x <= 5; x += 1.25f) kit.AddBox(stripes, new Vector3(x, .03f, z), new Vector3(.7f, .01f, 1.6f));
            kit.Merge(g, "Crosswalks", stripes, White);
        }

        // ---------------------------------------------------------------- Zoo
        void BuildZoo()
        {
            var zoo = kit.Group(root, "Queen City Zoo");
            occluders.Add(zoo);
            // Pool with a rocky rim, to the hippo's left at the start.
            var pool = kit.Group(zoo, "Hippo pool", new Vector3(PoolCentre.x, 0, PoolCentre.y));
            kit.Cylinder(pool, "Water", new Vector3(0, .015f, 0), 3.8f, .02f, Water, .85f);
            kit.Cylinder(pool, "Mud rim", new Vector3(0, .01f, 0), 4.4f, .015f, CourseKit.Hex("8A6A45"));
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2 + Next() * .2f, s = .5f + Next() * .5f;
                kit.Ball(pool, "Rim rock", new Vector3(Mathf.Cos(a) * 4f, s * .2f, Mathf.Sin(a) * 4f), new Vector3(s * 1.3f, s * .7f, s), Rock);
            }
            var pads = new CourseKit.Batch();
            for (int i = 0; i < 7; i++)
            {
                float a = Next() * Mathf.PI * 2, d = Next() * 3f;
                kit.AddBox(pads, new Vector3(Mathf.Cos(a) * d, .03f, Mathf.Sin(a) * d), new Vector3(.6f, .01f, .6f), Next() * 90);
            }
            kit.Merge(pool, "Lily pads", pads, Leaf);

            // Fence round the enclosure, with the gate gap at the north side.
            var fence = new CourseKit.Batch();
            void Run(Vector3 a, Vector3 b)
            {
                float length = Vector3.Distance(a, b);
                int posts = Mathf.Max(1, Mathf.RoundToInt(length / 2));
                for (int i = 0; i <= posts; i++) kit.AddBox(fence, Vector3.Lerp(a, b, i / (float)posts) + Vector3.up * .9f, new Vector3(.22f, 1.8f, .22f));
                foreach (float h in new[] { .6f, 1.5f }) kit.AddRod(fence, a + Vector3.up * h, b + Vector3.up * h, .12f);
            }
            Run(new Vector3(-12, 0, -35), new Vector3(12, 0, -35));
            Run(new Vector3(-12, 0, -35), new Vector3(-12, 0, -18));
            Run(new Vector3(12, 0, -35), new Vector3(12, 0, -18));
            Run(new Vector3(-12, 0, -18), new Vector3(-4.5f, 0, -18));
            Run(new Vector3(4.5f, 0, -18), new Vector3(12, 0, -18));
            kit.Merge(zoo, "Fence", fence, ZooGreen);

            // Sign by the pool.
            var sign = kit.Group(zoo, "Hippo pool sign", new Vector3(-12.2f, 0, -21), -60);
            kit.Box(sign, "Post L", new Vector3(-1.2f, 1, 0), new Vector3(.15f, 2, .15f), Trunk);
            kit.Box(sign, "Post R", new Vector3(1.2f, 1, 0), new Vector3(.15f, 2, .15f), Trunk);
            kit.Box(sign, "Board", new Vector3(0, 2, 0), new Vector3(3.2f, 1.2f, .12f), ZooGreen);
            kit.Label(sign, "HIPPO POOL", new Vector3(0, 2.2f, -.08f), 0, .42f, White);
            kit.Label(sign, "please don't feed the hippo", new Vector3(0, 1.75f, -.08f), 0, .2f, Yellow);

            // Keeper shed, crates and a feed bucket.
            var shed = kit.Group(zoo, "Keeper shed", new Vector3(8, 0, -31), 180);
            kit.Box(shed, "Walls", new Vector3(0, 1.4f, 0), new Vector3(4, 2.8f, 3), CourseKit.Hex("F4E3B5"));
            kit.Box(shed, "Roof", new Vector3(0, 3, 0), new Vector3(4.6f, .4f, 3.6f), CourseKit.Hex("B5453A"));
            kit.Box(shed, "Door", new Vector3(.8f, 1, -1.52f), new Vector3(.9f, 2, .06f), ZooGreen);
            kit.Label(shed, "KEEPERS ONLY", new Vector3(-.7f, 2.2f, -1.56f), 0, .25f, Iron);
            Crate(zoo, new Vector3(7.5f, 0, -22), 15);
            Crate(zoo, new Vector3(8.6f, 0, -22.6f), -10);
            Crate(zoo, new Vector3(8, 1, -22.3f), 40);
            var bucket = kit.Group(zoo, "Feed bucket", new Vector3(5.5f, 0, -21));
            kit.Cylinder(bucket, "Bucket", Vector3.zero, .35f, .55f, CourseKit.Hex("E63946"));
            kit.Ball(bucket, "Cabbage", new Vector3(0, .6f, 0), Vector3.one * .4f, LeafLight);

            Tree(zoo, new Vector3(-14, 0, -33), 1.2f);
            Tree(zoo, new Vector3(14, 0, -27), 1f);
            // Zoo grounds beyond the fence: hedges and trees.
            for (float x = -30; x <= 30; x += 6) Tree(zoo, new Vector3(x + (Next() - .5f) * 2, 0, -40 - Next() * 4), .9f + Next() * .5f);
            for (float z = -36; z <= -20; z += 6) { Tree(zoo, new Vector3(-17 - Next() * 3, 0, z), 1); Tree(zoo, new Vector3(17 + Next() * 3, 0, z), 1); }

            // The broken gate: brick pillars, an arch with the zoo's name, one gate leaf hanging, one flattened.
            var gate = kit.Group(zoo, Gate, new Vector3(0, 0, -18));
            landmarks[Gate] = gate;
            foreach (float x in new[] { -4.5f, 4.5f })
            {
                kit.Box(gate, "Pillar", new Vector3(x, 2.6f, 0), new Vector3(1, 5.2f, 1), Brick);
                kit.Box(gate, "Cap", new Vector3(x, 5.3f, 0), new Vector3(1.3f, .3f, 1.3f), White);
                kit.Ball(gate, "Lamp", new Vector3(x, 5.75f, 0), Vector3.one * .55f, Yellow, true);
            }
            kit.Box(gate, "Arch", new Vector3(0, 6.3f, 0), new Vector3(10.4f, 1.4f, .5f), ZooGreen);
            kit.Label(gate, "QUEEN CITY ZOO", new Vector3(0, 6.3f, -.28f), 0, .9f, Yellow);
            kit.Label(gate, "QUEEN CITY ZOO", new Vector3(0, 6.3f, .28f), 180, .9f, Yellow);
            var hanging = new CourseKit.Batch();
            GateLeaf(hanging, Matrix4x4.TRS(new Vector3(-4, 0, 0), Quaternion.Euler(0, -100, 8), Vector3.one));
            kit.Merge(gate, "Hanging gate", hanging, Iron);
            var flat = new CourseKit.Batch();
            GateLeaf(flat, Matrix4x4.TRS(new Vector3(4.6f, .12f, 2.5f), Quaternion.Euler(-88, 20, 0), Vector3.one));
            kit.Merge(gate, "Flattened gate", flat, Iron);
            // "Animal loose" barrier just outside, with a blinking amber light.
            var barrier = kit.Group(root, "Animal loose barrier", new Vector3(5.4f, 0, -13.5f), -20);
            occluders.Add(barrier);
            foreach (float x in new[] { -1, 1f }) kit.Box(barrier, "Leg", new Vector3(x, .5f, 0), new Vector3(.12f, 1, .5f), Iron);
            kit.Box(barrier, "Board", new Vector3(0, 1.05f, 0), new Vector3(2.6f, .5f, .1f), CourseKit.Hex("FF7F11"));
            kit.Label(barrier, "ANIMAL LOOSE!", new Vector3(0, 1.05f, -.07f), 0, .3f, Iron);
            blinkers.Add(kit.Ball(barrier, "Amber light", new Vector3(-1, 1.45f, 0), Vector3.one * .3f, Amber, true).GetComponent<Renderer>());
            blinkers.Add(kit.Ball(barrier, "Amber light", new Vector3(1, 1.45f, 0), Vector3.one * .3f, Amber, true).GetComponent<Renderer>());
            Crate(root, new Vector3(-4.6f, 0, -15), 25);
        }

        void GateLeaf(CourseKit.Batch batch, Matrix4x4 m)
        {
            // A 3.8-wide, 3-high bar gate whose hinge edge is at local x = 0, opening towards +x.
            void Bar(Vector3 a, Vector3 b) => kit.AddRod(batch, m.MultiplyPoint3x4(a), m.MultiplyPoint3x4(b), .09f);
            for (float x = .2f; x < 3.8f; x += .4f) Bar(new Vector3(x, .1f, 0), new Vector3(x, 3, 0));
            Bar(new Vector3(0, .3f, 0), new Vector3(3.8f, .3f, 0));
            Bar(new Vector3(0, 2.8f, 0), new Vector3(3.8f, 2.8f, 0));
        }

        void Crate(Transform parent, Vector3 position, float yaw)
        {
            var c = kit.Group(parent, "Crate", position, yaw);
            kit.Box(c, "Box", new Vector3(0, .5f, 0), Vector3.one, CourseKit.Hex("C8924F"));
            var slats = new CourseKit.Batch();
            foreach (float y in new[] { .15f, .85f }) kit.AddBox(slats, new Vector3(0, y, 0), new Vector3(1.04f, .12f, 1.04f));
            kit.Merge(c, "Slats", slats, CourseKit.Hex("8C5A2B"));
        }

        void Tree(Transform parent, Vector3 position, float size)
        {
            var t = kit.Group(parent, "Tree", position, Next() * 360);
            kit.Cylinder(t, "Trunk", Vector3.zero, .22f * size, 2.4f * size, Trunk);
            kit.Ball(t, "Canopy", new Vector3(0, 3.1f * size, 0), new Vector3(2.8f, 2.4f, 2.8f) * size, Leaf);
            kit.Ball(t, "Canopy top", new Vector3(.3f * size, 4f * size, .2f * size), new Vector3(1.8f, 1.6f, 1.8f) * size, LeafLight);
        }

        // ---------------------------------------------------------------- Street furniture
        void BuildStreet()
        {
            var street = kit.Group(root, "Street furniture");
            occluders.Add(street);
            for (float z = -14; z <= 18; z += 8)
                foreach (float x in new[] { -7.4f, 7.4f })
                {
                    if (z > -3 && z < 11) continue; // The plaza has its own lamps.
                    LampPost(street, new Vector3(x, .12f, z));
                }
            int car = 0;
            foreach (var spot in new[] { new Vector3(-5.1f, 0, -10), new Vector3(5.1f, 0, -6.5f), new Vector3(-5.1f, 0, 15) })
                Car(street, spot, CarColours[car++ % CarColours.Length]);
            var sign = kit.Group(street, "Street sign", new Vector3(-7.2f, .12f, -3.6f));
            kit.Cylinder(sign, "Pole", Vector3.zero, .05f, 3, Iron);
            kit.Box(sign, "Blade", new Vector3(0, 2.8f, 0), new Vector3(.06f, .35f, 1.6f), ZooGreen);
            kit.Label(sign, "VINE ST", new Vector3(.05f, 2.8f, 0), -90, .22f, White);
            kit.Label(sign, "VINE ST", new Vector3(-.05f, 2.8f, 0), 90, .22f, White);
        }

        void LampPost(Transform parent, Vector3 position)
        {
            var l = kit.Group(parent, "Lamp post", position);
            kit.Cylinder(l, "Pole", Vector3.zero, .08f, 3.6f, Iron);
            kit.Ball(l, "Lamp", new Vector3(0, 3.75f, 0), new Vector3(.45f, .55f, .45f), CourseKit.Hex("FFE9A8"), true);
        }

        void Car(Transform parent, Vector3 position, Color colour)
        {
            var c = kit.Group(parent, "Parked car", position);
            kit.Box(c, "Body", new Vector3(0, .65f, 0), new Vector3(1.8f, .7f, 4), colour, 0, .6f);
            kit.Box(c, "Cabin", new Vector3(0, 1.25f, -.2f), new Vector3(1.6f, .6f, 2.1f), colour, 0, .6f);
            kit.Box(c, "Windows", new Vector3(0, 1.27f, -.2f), new Vector3(1.64f, .4f, 1.9f), Glass, 0, .9f);
            foreach (float x in new[] { -.85f, .85f })
                foreach (float z in new[] { -1.3f, 1.3f })
                    kit.Shape(c, "Wheel", kit.CylinderMesh, new Vector3(x, .35f, z),
                        new Vector3(.7f, .12f, .7f), kit.Mat(Iron), Quaternion.Euler(0, 0, 90));
            kit.Ball(c, "Headlight", new Vector3(-.55f, .7f, 2.0f), Vector3.one * .22f, White, true);
            kit.Ball(c, "Headlight", new Vector3(.55f, .7f, 2.0f), Vector3.one * .22f, White, true);
        }

        // ---------------------------------------------------------------- Plaza and fountain
        void BuildPlaza()
        {
            var plaza = kit.Group(root, "Plaza");
            var fountain = kit.Group(plaza, Fountain, new Vector3(FountainCentre.x, .04f, FountainCentre.y));
            landmarks[Fountain] = fountain;
            kit.Cylinder(fountain, "Basin wall", Vector3.zero, 2.6f, .7f, Stone);
            kit.Cylinder(fountain, "Basin water", new Vector3(0, .02f, 0), 2.35f, .66f, Water, .9f);
            kit.Cylinder(fountain, "Column", Vector3.zero, .35f, 1.7f, Stone);
            kit.Cylinder(fountain, "Middle bowl", new Vector3(0, 1.5f, 0), 1.25f, .25f, Stone);
            kit.Cylinder(fountain, "Middle water", new Vector3(0, 1.52f, 0), 1.1f, .25f, Water, .9f);
            kit.Cylinder(fountain, "Top column", new Vector3(0, 1.7f, 0), .2f, .9f, Stone);
            kit.Cylinder(fountain, "Top bowl", new Vector3(0, 2.5f, 0), .6f, .2f, Stone);
            spray = kit.Group(fountain, "Spray", new Vector3(0, 2.6f, 0));
            kit.Ball(spray, "Jet", new Vector3(0, .6f, 0), new Vector3(.35f, 1.3f, .35f), CourseKit.Hex("BFE9FF"));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2;
                kit.Ball(spray, "Drop", new Vector3(Mathf.Cos(a) * .7f, .15f, Mathf.Sin(a) * .7f), new Vector3(.18f, .5f, .18f), CourseKit.Hex("BFE9FF"));
            }
            var props = kit.Group(plaza, "Plaza props");
            occluders.Add(props);
            foreach (var p in new[] { new Vector3(-9.5f, .04f, -1), new Vector3(9.5f, .04f, -1), new Vector3(-9.5f, .04f, 9), new Vector3(9.5f, .04f, 9) })
                LampPost(props, p);
            foreach (var (p, yaw) in new[] { (new Vector3(-9.6f, .04f, 4), 90f), (new Vector3(9.6f, .04f, 4), -90f) })
            {
                var bench = kit.Group(props, "Bench", p, yaw);
                kit.Box(bench, "Seat", new Vector3(0, .45f, 0), new Vector3(2.2f, .12f, .6f), CourseKit.Hex("9C6B3C"));
                kit.Box(bench, "Back", new Vector3(0, .8f, .28f), new Vector3(2.2f, .5f, .08f), CourseKit.Hex("9C6B3C"));
                kit.Box(bench, "Legs", new Vector3(0, .22f, 0), new Vector3(2, .44f, .5f), Iron);
            }
            foreach (var p in new[] { new Vector3(-10.5f, .04f, 1.5f), new Vector3(10.5f, .04f, 6.5f), new Vector3(-10.5f, .04f, 6.5f), new Vector3(10.5f, .04f, 1.5f) })
            {
                var planter = kit.Group(props, "Planter", p);
                kit.Box(planter, "Box", new Vector3(0, .35f, 0), new Vector3(1.2f, .7f, 1.2f), Brick);
                kit.Ball(planter, "Flowers", new Vector3(0, .85f, 0), new Vector3(1.1f, .6f, 1.1f), HouseColours[(int)(Next() * HouseColours.Length)]);
            }
        }

        // ---------------------------------------------------------------- Rowhouses (Over-the-Rhine nod)
        void BuildRowhouses()
        {
            var houses = kit.Group(root, "Rowhouses");
            occluders.Add(houses);
            int colour = 0;
            Color Next() => HouseColours[colour++ % HouseColours.Length];
            // South block, both sides of the street: facades on x = ±8, facing the street.
            string[] southWest = { "BOOKS", null, "FLOWERS" }, southEast = { null, "ICE CREAM", "BAKERY" };
            for (int i = 0; i < 3; i++)
            {
                float z = -14.5f + i * 4.2f;
                Rowhouse(houses, new Vector3(-8, 0, z), 90, 4.2f, 3 + i % 2, Next(), southWest[i]);
                Rowhouse(houses, new Vector3(8, 0, z), -90, 4.2f, 2 + (i + 1) % 2 + 1, Next(), southEast[i]);
            }
            // Plaza flanks: facades on x = ±12.
            for (int i = 0; i < 3; i++)
            {
                float z = -1 + i * 4.6f;
                Rowhouse(houses, new Vector3(-12, 0, z + 2.3f), 90, 4.6f, 3, Next(), i == 1 ? "CAFE" : null);
                Rowhouse(houses, new Vector3(12, 0, z + 2.3f), -90, 4.6f, 4 - i % 2, Next(), i == 0 ? "RECORDS" : null);
            }
            // North block: chili parlor on the east corner, a theatre-ish corner to the west.
            Rowhouse(houses, new Vector3(-8, 0, 14.75f), 90, 6.5f, 4, Next(), "MUSIC HALL");
            Rowhouse(houses, new Vector3(8, 0, 14.75f), -90, 6.5f, 3, CourseKit.Hex("F2C14E"), "CHILI PARLOR");
            ChiliPatio();
            // Riverfront flanks, facing the river.
            for (int i = 0; i < 4; i++)
            {
                Rowhouse(houses, new Vector3(-24 + i * 4, 0, 17.6f), 0, 4, 3 + i % 2, Next(), null);
                Rowhouse(houses, new Vector3(12 + i * 4, 0, 17.6f), 0, 4, 2 + (i + 1) % 2 + 1, Next(), i == 2 ? "BOAT TOURS" : null);
            }
        }

        // One rowhouse. Local frame: the facade is on z = 0 and +z points out of it (towards the street);
        // the building extends to -z. `yaw` turns local +z to face the street (90 = +x, -90 = -x, 0 = +z).
        void Rowhouse(Transform parent, Vector3 facadeCentre, float yaw, float width, int storeys, Color colour, string shop)
        {
            var h = kit.Group(parent, shop != null ? "Rowhouse " + shop : "Rowhouse", facadeCentre, yaw);
            const float storey = 2.6f, depth = 8;
            float height = storey * storeys + .6f;
            kit.Box(h, "Body", new Vector3(0, height / 2, -depth / 2), new Vector3(width - .1f, height, depth), colour);
            var trim = new CourseKit.Batch();
            kit.AddBox(trim, new Vector3(0, height + .15f, -.1f), new Vector3(width + .2f, .35f, .6f));      // Cornice
            kit.AddBox(trim, new Vector3(0, storey + .05f, -.02f), new Vector3(width - .1f, .18f, .12f));   // Storefront band
            var windows = new CourseKit.Batch();
            for (int s = 1; s < storeys; s++)
                for (int w = 0; w < 3; w++)
                {
                    float x = (w - 1) * width * .3f, y = s * storey + 1.25f;
                    kit.AddBox(windows, new Vector3(x, y, .02f), new Vector3(.75f, 1.35f, .1f));
                    kit.AddBox(trim, new Vector3(x, y + .78f, .05f), new Vector3(.95f, .18f, .16f));       // Lintel (Italianate hood)
                    kit.AddBox(trim, new Vector3(x, y - .72f, .05f), new Vector3(.9f, .1f, .16f));         // Sill
                }
            if (shop != null)
            {
                kit.AddBox(windows, new Vector3(-width * .17f, 1.15f, .02f), new Vector3(width * .45f, 1.6f, .1f));
                kit.Box(h, "Door", new Vector3(width * .3f, 1.05f, .04f), new Vector3(.9f, 2.1f, .1f), Iron);
                kit.Box(h, "Awning", new Vector3(0, 2.25f, .55f), new Vector3(width - .3f, .12f, 1.1f), colour * .75f + Color.white * .1f);
                kit.Box(h, "Sign board", new Vector3(0, 2.75f, .07f), new Vector3(width - .6f, .5f, .08f), White);
                kit.Label(h, shop, new Vector3(0, 2.75f, .13f), 180, Mathf.Min(.38f, (width - .8f) / (shop.Length * .55f)), Iron);
            }
            else
            {
                kit.AddBox(windows, new Vector3(-width * .2f, 1.2f, .02f), new Vector3(.8f, 1.3f, .1f));
                kit.AddBox(windows, new Vector3(width * .2f, 1.2f, .02f), new Vector3(.8f, 1.3f, .1f));
                kit.Box(h, "Door", new Vector3(0, 1.05f, .04f), new Vector3(.8f, 2.1f, .1f), CourseKit.Hex("6B3E26"));
                kit.Box(h, "Stoop", new Vector3(0, .1f, .45f), new Vector3(1.2f, .2f, .8f), Stone);
            }
            kit.Merge(h, "Trim", trim, White);
            kit.Merge(h, "Windows", windows, Glass, false, .85f);
        }

        void ChiliPatio()
        {
            var patio = kit.Group(root, ChiliParlor, new Vector3(6.9f, .12f, 14.5f));
            landmarks[ChiliParlor] = patio;
            occluders.Add(patio); // The umbrellas sit where the chase camera passes on the way to the river.
            var board = kit.Group(patio, "Sandwich board", new Vector3(-.55f, 0, -2.3f), 90);
            kit.Box(board, "Board", new Vector3(0, .55f, 0), new Vector3(.9f, 1.1f, .08f), Iron);
            kit.Label(board, "3-WAY", new Vector3(0, .75f, -.05f), 0, .22f, Yellow);
            kit.Label(board, "TODAY", new Vector3(0, .45f, -.05f), 0, .16f, White);
            for (int i = 0; i < 2; i++)
            {
                var table = kit.Group(patio, "Table", new Vector3(0, 0, -.4f + i * 2.1f));
                kit.Cylinder(table, "Leg", Vector3.zero, .05f, .75f, Iron);
                kit.Cylinder(table, "Top", new Vector3(0, .75f, 0), .45f, .05f, White);
                kit.Cylinder(table, "Umbrella pole", Vector3.zero, .03f, 2.2f, Iron);
                kit.Shape(table, "Umbrella", kit.SphereMesh, new Vector3(0, 2.2f, 0),
                    new Vector3(1.8f, .45f, 1.8f), kit.Mat(i == 0 ? CourseKit.Hex("E63946") : Yellow), Quaternion.identity);
                var bowl = kit.Group(table, "Chili bowl", new Vector3(0, .8f, 0));
                kit.Cylinder(bowl, "Bowl", Vector3.zero, .04f, .07f, White);
                kit.Ball(bowl, "Cheese", new Vector3(0, .08f, 0), new Vector3(.24f, .08f, .24f), CourseKit.Hex("FFB627"));
            }
        }

        // ---------------------------------------------------------------- Riverfront
        void BuildRiverfront()
        {
            var front = kit.Group(root, "Riverfront");
            var railing = kit.Group(front, RiverRailing, new Vector3(0, .04f, 27));
            landmarks[RiverRailing] = railing;
            var rails = new CourseKit.Batch();
            for (float x = -26; x <= 26; x += 2) kit.AddBox(rails, new Vector3(x, .55f, 0), new Vector3(.12f, 1.1f, .12f));
            foreach (float y in new[] { .5f, 1.05f }) kit.AddBox(rails, new Vector3(0, y, 0), new Vector3(52, .08f, .08f));
            kit.Merge(railing, "Railing", rails, Iron);
            kit.Box(front, "River wall", new Vector3(0, -.5f, 27.4f), new Vector3(52, 1.2f, .8f), Stone);
            kit.Box(front, "River", new Vector3(0, -.35f, 75), new Vector3(400, .1f, 95), CourseKit.Hex("2B7BC0"), 0, .7f);
            kit.Box(front, "Far bank", new Vector3(0, -.1f, 135), new Vector3(400, .4f, 30), Grass);
            var welcome = kit.Group(front, "Riverfront sign", new Vector3(-12, .04f, 25.8f));
            kit.Box(welcome, "Board", new Vector3(0, 1.3f, 0), new Vector3(4, .9f, .1f), BridgeBlue);
            kit.Box(welcome, "Post", new Vector3(0, .45f, 0), new Vector3(.15f, .9f, .15f), Iron);
            kit.Label(welcome, "RIVERFRONT", new Vector3(0, 1.3f, -.07f), 0, .45f, White);

            Bridge(front, 38);
            // Far-shore skyline: simple blocks with lit windows.
            var skyline = kit.Group(front, "Skyline");
            float x0 = -90;
            while (x0 < 90)
            {
                float w = 6 + Next() * 8, hgt = 10 + Next() * 32;
                var colour = Color.Lerp(CourseKit.Hex("9DB4C0"), CourseKit.Hex("C2B8D9"), Next());
                kit.Box(skyline, "Tower", new Vector3(x0 + w / 2, hgt / 2, 140 + Next() * 12), new Vector3(w, hgt, 8), colour);
                x0 += w + 1 + Next() * 3;
            }
            // A paddle boat drifting along the river.
            boat = kit.Group(front, "Paddle boat", new Vector3(-30, -.15f, 52));
            kit.Box(boat, "Hull", new Vector3(0, .4f, 0), new Vector3(9, .8f, 3), White);
            kit.Box(boat, "Deck", new Vector3(0, 1.3f, 0), new Vector3(6.5f, 1, 2.6f), CourseKit.Hex("E63946"));
            kit.Box(boat, "Upper deck", new Vector3(-.5f, 2.2f, 0), new Vector3(4, .8f, 2.4f), White);
            kit.Cylinder(boat, "Stack L", new Vector3(1.6f, 2.6f, -.6f), .22f, 2, Iron);
            kit.Cylinder(boat, "Stack R", new Vector3(1.6f, 2.6f, .6f), .22f, 2, Iron);
            kit.Shape(boat, "Paddle wheel", kit.CylinderMesh, new Vector3(-5, .9f, 0),
                new Vector3(2, .9f, 2), kit.Mat(CourseKit.Hex("E63946")), Quaternion.Euler(90, 0, 0));
        }

        void Bridge(Transform parent, float x)
        {
            var bridge = kit.Group(parent, "Suspension bridge", new Vector3(x, 0, 0));
            const float zStart = 26, zEnd = 125, deck = 6;
            float[] towers = { 45, 106 };
            kit.Box(bridge, "Deck", new Vector3(0, deck, (zStart + zEnd) / 2), new Vector3(5, .6f, zEnd - zStart), CourseKit.Hex("5D6470"));
            var cables = new CourseKit.Batch();
            foreach (float z in towers)
            {
                foreach (float side in new[] { -2.6f, 2.6f })
                    kit.AddBox(cables, new Vector3(side, 12, z), new Vector3(1, 24, 1.4f));
                kit.AddBox(cables, new Vector3(0, 22, z), new Vector3(6.2f, 1.2f, 1.4f));
                kit.AddBox(cables, new Vector3(0, 15, z), new Vector3(6.2f, .8f, 1.2f));
            }
            foreach (float side in new[] { -2.6f, 2.6f })
            {
                // Main span sags between the towers; side spans run down to the deck ends.
                Vector3 Main(float t) => new Vector3(side, deck + 1 + Mathf.Pow(2 * t - 1, 2) * 15, Mathf.Lerp(towers[0], towers[1], t));
                for (int i = 0; i < 24; i++)
                {
                    Vector3 a = Main(i / 24f), b = Main((i + 1) / 24f);
                    kit.AddRod(cables, a, b, .22f);
                    kit.AddRod(cables, a, new Vector3(a.x, deck, a.z), .06f);
                }
                kit.AddRod(cables, new Vector3(side, deck + 16, towers[0]), new Vector3(side, deck + .5f, zStart + 2), .22f);
                kit.AddRod(cables, new Vector3(side, deck + 16, towers[1]), new Vector3(side, deck + .5f, zEnd - 2), .22f);
            }
            kit.Merge(bridge, "Towers and cables", cables, BridgeBlue);
            foreach (float z in towers) kit.Box(bridge, "Pier", new Vector3(0, 1, z), new Vector3(8, 3, 4), Stone);
        }

        float Next() { random = unchecked(random * 1664525u + 1013904223u); return (random >> 8) / 16777216f; }
    }
}
