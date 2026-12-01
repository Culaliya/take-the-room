using UnityEngine;
using UnityEngine.Rendering;

namespace MoveOut
{
    /// <summary>可搬的物件與靜態家具。物件樞紐在底部中央。</summary>
    public static class Props
    {
        static Item NewItem(Space s, string id, string label, Weight w, Vector3 size, Vector3 pos, float yaw)
        {
            var g = Geo.Node(s.transform, "Item_" + id, pos, Quaternion.Euler(0, yaw, 0));
            var it = g.AddComponent<Item>();
            it.id = id; it.label = label; it.weight = w; it.size = size; it.space = s;
            var col = g.AddComponent<BoxCollider>();
            col.center = new Vector3(0, size.y * 0.5f, 0);
            col.size = size;
            it.col = col;
            g.layer = Geo.LayerItems;
            switch (w)
            {
                case Weight.Heavy: it.pick = "pick_heavy"; it.put = "put_heavy"; it.holdPos = new Vector3(0, -0.62f, 0.62f); break;
                case Weight.Medium: it.pick = "pick_medium"; it.put = "put_medium"; it.holdPos = new Vector3(0.08f, -0.52f, 0.62f); break;
                default: it.pick = "pick_light"; it.put = "put_light"; it.holdPos = new Vector3(0.2f, -0.42f, 0.55f); break;
            }
            World.I.items.Add(it);
            return it;
        }

        public static Item Lamp(Space s, Vector3 pos, float yaw)
        {
            var it = NewItem(s, "lamp", "檯燈", Weight.Light, new Vector3(0.28f, 0.52f, 0.28f), pos, yaw);
            var t = it.transform;
            Geo.Cyl(t, "Base", Vector3.zero, 0.09f, 0.085f, 0.03f, Lib.M("black"), 20);
            Geo.Cyl(t, "Stem", new Vector3(0, 0.03f, 0), 0.011f, 0.011f, 0.33f, Lib.M("brass"), 10);
            var shadeM = Lib.Inst("lampshade");
            Geo.Cyl(t, "Shade", new Vector3(0, 0.32f, 0), 0.14f, 0.075f, 0.18f, shadeM, 24, null, false, true, false);
            Geo.Cyl(t, "Bulb", new Vector3(0, 0.33f, 0), 0.03f, 0.03f, 0.05f, Lib.M("bulb"), 10, null, true, false, false);
            Geo.Box(t, "Switch", new Vector3(0.05f, 0.033f, 0), new Vector3(0.02f, 0.008f, 0.012f), Lib.M("brass"), false);
            it.lamp = Geo.PointLight(t, new Vector3(0, 0.36f, 0), new Color(1f, 0.78f, 0.5f), 0.9f, 2.6f, false);
            it.pick = "pick_light"; it.put = "put_light";
            it.holdPos = new Vector3(0.3f, -0.64f, 0.62f);
            it.segment = 1; it.required = true;
            return it;
        }

        public static Item BookBox(Space s, Vector3 pos, float yaw)
        {
            var size = new Vector3(0.5f, 0.36f, 0.38f);
            var it = NewItem(s, "books", "書箱", Weight.Heavy, size, pos, yaw);
            var t = it.transform;
            OpenCarton(t, size, Lib.M("cardboard_print"), 110, 70);
            // 書（書背朝上）
            float x = -0.22f;
            int k = 0;
            var rnd = new System.Random(5);
            while (x < 0.22f)
            {
                float bw = 0.025f + (float)rnd.NextDouble() * 0.025f;
                float bh = 0.24f + (float)rnd.NextDouble() * 0.09f;
                float bd = 0.15f + (float)rnd.NextDouble() * 0.06f;
                var mesh = Geo.BoxMesh(new Vector3(bw, bd, bh), 1f, new Vector2((k % 8) * 0.125f + 0.03f, (k / 8 % 2) * 0.5f + 0.12f));
                var g = Geo.Node(t, "Book", new Vector3(x + bw * 0.5f, bh * 0.5f + 0.01f, (float)(rnd.NextDouble() - 0.5) * 0.04f), Quaternion.Euler(-90, 0, (float)(rnd.NextDouble() - 0.5) * 6));
                Geo.Show(g, mesh, Lib.M("books"));
                x += bw + 0.003f;
                k++;
            }
            it.segment = 1; it.required = true;
            it.holdPos = new Vector3(0, -0.6f, 0.6f);
            return it;
        }

        /// <summary>半開的紙箱（四片蓋子往外翻）。</summary>
        public static void OpenCarton(Transform t, Vector3 size, Material m, float a1, float a2)
        {
            float th = 0.008f;
            Geo.Box(t, "Bottom", new Vector3(0, th * 0.5f, 0), new Vector3(size.x, th, size.z), m, false);
            Geo.Box(t, "SideF", new Vector3(0, size.y * 0.5f, -size.z * 0.5f), new Vector3(size.x, size.y, th), m, false);
            Geo.Box(t, "SideB", new Vector3(0, size.y * 0.5f, size.z * 0.5f), new Vector3(size.x, size.y, th), m, false);
            Geo.Box(t, "SideL", new Vector3(-size.x * 0.5f, size.y * 0.5f, 0), new Vector3(th, size.y, size.z), m, false);
            Geo.Box(t, "SideR", new Vector3(size.x * 0.5f, size.y * 0.5f, 0), new Vector3(th, size.y, size.z), m, false);
            var plain = Lib.M("cardboard");
            for (int i = 0; i < 4; i++)
            {
                bool longSide = i < 2;
                float s = i % 2 == 0 ? -1 : 1;
                Vector3 hinge = longSide ? new Vector3(0, size.y, s * size.z * 0.5f) : new Vector3(s * size.x * 0.5f, size.y, 0);
                var hg = Geo.Node(t, "Flap", hinge, longSide ? Quaternion.Euler(-s * (i == 0 ? a1 : a2), 0, 0) : Quaternion.Euler(0, 0, s * (i == 2 ? a2 : a1))).transform;
                float fl = longSide ? size.z * 0.5f : size.x * 0.5f;
                if (longSide) Geo.Box(hg, "F", new Vector3(0, 0, -s * fl * 0.5f), new Vector3(size.x, th, fl), plain, false);
                else Geo.Box(hg, "F", new Vector3(-s * fl * 0.5f, 0, 0), new Vector3(fl, th, size.z), plain, false);
            }
            var tape = Lib.M("tape");
            Geo.Box(t, "TapeF", new Vector3(0, size.y - 0.06f, -size.z * 0.5f - 0.005f), new Vector3(0.06f, 0.12f, 0.003f), tape, false);
        }

        public static Item Stool(Space s, Vector3 pos, float yaw)
        {
            var it = NewItem(s, "stool", "椅凳", Weight.Medium, new Vector3(0.38f, 0.46f, 0.38f), pos, yaw);
            var t = it.transform;
            var wood = Lib.M("lightwood");
            Geo.Cyl(t, "Seat", new Vector3(0, 0.42f, 0), 0.18f, 0.18f, 0.04f, wood, 24);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90 + 45;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Geo.Box(t, "Leg", dir * 0.11f + Vector3.up * 0.21f, new Vector3(0.03f, 0.43f, 0.03f), wood, false, 1, Quaternion.Euler(0, a, 0) * Quaternion.Euler(-8, 0, 0));
            }
            Geo.Cyl(t, "Ring", new Vector3(0, 0.15f, 0), 0.115f, 0.115f, 0.015f, wood, 20, null, false, true);
            it.segment = 1; it.required = true;
            it.holdPos = new Vector3(0.12f, -0.74f, 0.66f);
            return it;
        }

        public static Item FoldingChair(Space s, Vector3 pos, float yaw)
        {
            var it = NewItem(s, "chair", "折疊椅", Weight.Medium, new Vector3(0.46f, 0.92f, 0.08f), pos, yaw);
            var t = it.transform;
            var steel = Lib.M("steel");
            Geo.Box(t, "TubeL", new Vector3(-0.21f, 0.46f, 0), new Vector3(0.025f, 0.92f, 0.025f), steel, false);
            Geo.Box(t, "TubeR", new Vector3(0.21f, 0.46f, 0), new Vector3(0.025f, 0.92f, 0.025f), steel, false);
            Geo.Box(t, "Seat", new Vector3(0, 0.5f, 0.02f), new Vector3(0.42f, 0.38f, 0.02f), Lib.M("lightwood"), false);
            Geo.Box(t, "Back", new Vector3(0, 0.82f, -0.01f), new Vector3(0.42f, 0.14f, 0.02f), Lib.M("lightwood"), false);
            Geo.Box(t, "Cross", new Vector3(0, 0.18f, 0.0f), new Vector3(0.42f, 0.02f, 0.02f), steel, false);
            it.segment = 3; it.required = true;
            it.holdPos = new Vector3(0.12f, -0.56f, 0.42f);
            it.holdEuler = new Vector3(78, 0, 0);
            return it;
        }

        public static Item Plant(Space s, Vector3 pos, float yaw)
        {
            var it = NewItem(s, "plant", "盆栽", Weight.Heavy, new Vector3(0.4f, 0.9f, 0.4f), pos, yaw);
            var t = it.transform;
            Geo.Cyl(t, "Pot", Vector3.zero, 0.13f, 0.17f, 0.28f, Lib.M("terracotta"), 20);
            Geo.Cyl(t, "Rim", new Vector3(0, 0.26f, 0), 0.18f, 0.18f, 0.03f, Lib.M("terracotta"), 20);
            Geo.Cyl(t, "Soil", new Vector3(0, 0.27f, 0), 0.16f, 0.16f, 0.01f, Lib.M("soil"), 16);
            var leaf = Lib.M("leaf");
            for (int i = 0; i < 6; i++)
            {
                var q = Geo.Quad(t, "Leaves", new Vector3(0, 0.56f + (i % 2) * 0.08f, 0), new Vector2(0.52f, 0.6f), Quaternion.Euler(0, i * 30, 0) * Vector3.forward, leaf, true);
            }
            Geo.Cyl(t, "Stem", new Vector3(0, 0.27f, 0), 0.012f, 0.008f, 0.35f, Lib.M("soil"), 6);
            it.optional = true; it.segment = 3;
            it.holdPos = new Vector3(0.05f, -0.98f, 0.62f);
            return it;
        }

        public static Item Photo(Space s, Vector3 pos, float yaw)
        {
            var it = NewItem(s, "photo", "照片", Weight.Light, new Vector3(0.2f, 0.25f, 0.1f), pos, yaw);
            var t = it.transform;
            var g = Geo.Node(t, "Frame", new Vector3(0, 0.12f, 0), Quaternion.Euler(-12, 0, 0)).transform;
            Geo.Box(g, "Border", Vector3.zero, new Vector3(0.19f, 0.24f, 0.018f), Lib.M("wardrobe"), false);
            Geo.Quad(g, "Pic", new Vector3(0, 0, -0.0095f), new Vector2(0.15f, 0.2f), Vector3.back, Lib.M("photo"), false);
            Geo.Box(t, "Stand", new Vector3(0, 0.08f, 0.04f), new Vector3(0.03f, 0.16f, 0.01f), Lib.M("wardrobe"), false, 1, Quaternion.Euler(20, 0, 0));
            it.optional = true; it.segment = 1;
            it.holdPos = new Vector3(0.18f, -0.3f, 0.45f);
            it.holdEuler = new Vector3(0, 180, 0);
            return it;
        }

        public static Item Alarm(Space s, Vector3 pos, float yaw)
        {
            var it = NewItem(s, "alarm", "鬧鐘", Weight.Light, new Vector3(0.16f, 0.17f, 0.09f), pos, yaw);
            var t = it.transform;
            var red = Lib.M("alarm_red");
            Geo.Cyl(t, "Body", new Vector3(0, 0.09f, 0.035f), 0.065f, 0.065f, 0.07f, red, 24, Quaternion.Euler(-90, 0, 0));
            Geo.Cyl(t, "Face", new Vector3(0, 0.09f, -0.036f), 0.055f, 0.055f, 0.002f, Lib.M("paint_white"), 24, Quaternion.Euler(-90, 0, 0));
            Geo.Box(t, "HandH", new Vector3(0.012f, 0.1f, -0.039f), new Vector3(0.006f, 0.03f, 0.002f), Lib.M("black"), false, 1, Quaternion.Euler(0, 0, -30));
            Geo.Box(t, "HandM", new Vector3(-0.004f, 0.075f, -0.039f), new Vector3(0.004f, 0.04f, 0.002f), Lib.M("black"), false, 1, Quaternion.Euler(0, 0, 15));
            Geo.Cyl(t, "BellL", new Vector3(-0.035f, 0.15f, 0), 0.028f, 0.012f, 0.028f, Lib.M("brass"), 12, Quaternion.Euler(0, 0, 25));
            Geo.Cyl(t, "BellR", new Vector3(0.035f, 0.15f, 0), 0.028f, 0.012f, 0.028f, Lib.M("brass"), 12, Quaternion.Euler(0, 0, -25));
            Geo.Box(t, "LegL", new Vector3(-0.035f, 0.012f, 0), new Vector3(0.012f, 0.025f, 0.012f), Lib.M("black"), false);
            Geo.Box(t, "LegR", new Vector3(0.035f, 0.012f, 0), new Vector3(0.012f, 0.025f, 0.012f), Lib.M("black"), false);
            it.loop = Sfx.Loop(t, "alarm_loop", 0.5f, 1f, 14f);
            it.optional = true; it.segment = 2;
            it.holdPos = new Vector3(0.18f, -0.3f, 0.45f);
            it.holdEuler = new Vector3(0, 180, 0);
            return it;
        }

        public static ArchiveBox Archive(Space s, int n, Vector3 pos, float yaw)
        {
            var size = new Vector3(0.52f, 0.42f, 0.4f);
            var it = NewItem(s, "box" + n, "封存盒", Weight.Medium, size, pos, yaw);
            it.pick = "pick_box"; it.put = "put_box";
            it.holdPos = new Vector3(0, -0.58f, 0.66f);
            var t = it.transform;
            var b = it.gameObject.AddComponent<ArchiveBox>();
            b.item = it; b.number = n;
            it.box = b;
            var card = Lib.M("cardboard");
            float th = 0.01f;
            Geo.Box(t, "Bottom", new Vector3(0, th * 0.5f, 0), new Vector3(size.x, th, size.z), card, false);
            Geo.Box(t, "SideF", new Vector3(0, size.y * 0.5f, -size.z * 0.5f), new Vector3(size.x, size.y, th), card, false);
            Geo.Box(t, "SideB", new Vector3(0, size.y * 0.5f, size.z * 0.5f), new Vector3(size.x, size.y, th), Lib.M("cardboard_print"), false);
            Geo.Box(t, "SideL", new Vector3(-size.x * 0.5f, size.y * 0.5f, 0), new Vector3(th, size.y, size.z), card, false);
            Geo.Box(t, "SideR", new Vector3(size.x * 0.5f, size.y * 0.5f, 0), new Vector3(th, size.y, size.z), card, false);
            Geo.Quad(t, "Label", new Vector3(0, size.y * 0.55f, -size.z * 0.5f - 0.006f), new Vector2(0.4f, 0.25f), Vector3.back, Lib.M("archive_label"), false);
            // 套袋（門牌插這裡）
            var sleeve = Geo.Node(t, "Sleeve", new Vector3(0, size.y * 0.44f, -size.z * 0.5f - 0.02f), Quaternion.Euler(0, 180, 0)).transform;
            var fr = it.gameObject.AddComponent<Frame>();
            fr.id = "BOX" + n; fr.label = "封存盒 " + n; fr.kind = FrameKind.Box; fr.space = s; fr.width = 0.3f; fr.height = 0.15f;
            fr.pose = t; fr.plateAnchor = sleeve; fr.box = b; fr.alwaysOpen = false;
            b.frame = fr;
            var sl = Geo.Quad(sleeve, "Plastic", new Vector3(0, -0.01f, 0.02f), new Vector2(0.34f, 0.16f), Vector3.forward, Lib.M("bubble"), false);
            var trig = Geo.Node(sleeve, "SleeveTrigger", new Vector3(0, 0, 0.04f));
            trig.layer = Geo.LayerInteract;
            var tc = trig.AddComponent<BoxCollider>(); tc.isTrigger = true; tc.size = new Vector3(0.4f, 0.22f, 0.08f);
            var ia = trig.AddComponent<Interactable>(); ia.kind = IKind.BoxSleeve; ia.box = b;
            // 四片蓋
            b.flaps = new Transform[4];
            b.flapAngles = new float[4];
            for (int i = 0; i < 4; i++)
            {
                bool longSide = i < 2;
                float sgn = i % 2 == 0 ? -1 : 1;
                Vector3 hinge = longSide ? new Vector3(0, size.y, sgn * size.z * 0.5f) : new Vector3(sgn * size.x * 0.5f, size.y, 0);
                var hgBase = Geo.Node(t, "FlapBase", hinge, longSide ? Quaternion.identity : Quaternion.Euler(0, 90, 0)).transform;
                var hg = Geo.Node(hgBase, "Flap").transform;
                float fl = longSide ? size.z * 0.5f : size.x * 0.5f;
                float span = longSide ? size.x : size.z;
                Geo.Box(hg, "F", new Vector3(0, 0.004f + (longSide ? 0.004f : 0), -sgn * fl * 0.5f), new Vector3(span, th, fl), card, false);
                b.flaps[i] = hg;
                b.flapAngles[i] = sgn * (longSide ? 115 : 112);
            }
            b.tapeStrip = Geo.Box(t, "SealTape", new Vector3(0, size.y + 0.012f, 0), new Vector3(0.07f, 0.004f, size.z + 0.1f), Lib.M("tape"), false);
            b.tapeStrip.SetActive(false);
            b.glow = Geo.PointLight(t, new Vector3(0, size.y + 0.05f, 0), Color.white, 0, 1.2f, false);
            b.amb = t.gameObject.AddComponent<AudioSource>();
            b.amb.loop = true; b.amb.spatialBlend = 1; b.amb.minDistance = 0.6f; b.amb.maxDistance = 10; b.amb.volume = 0; b.amb.playOnAwake = false; b.amb.dopplerLevel = 0;
            b.alarm = Sfx.Loop(t, "alarm_muffled", 0f, 1f, 9f);
            b.alarm.Stop();
            b.miniAnchor = Geo.Node(t, "Mini", new Vector3(0, 0.02f, 0)).transform;
            World.I.boxes.Add(b);
            World.I.frames.Add(fr);
            return b;
        }

        public static Furniture Sofa(Space s, Dock d)
        {
            var g = Geo.Node(s.transform, "Sofa", d.local, Quaternion.identity);
            var f = g.AddComponent<Furniture>();
            f.id = "sofa"; f.label = "沙發"; f.dock = d;
            var t = g.transform;
            float L = f.length, D = f.depth;
            // 搬運板
            Geo.Box(t, "Dolly", new Vector3(0, 0.085f, 0), new Vector3(L - 0.1f, 0.03f, D - 0.1f), Lib.M("lightwood"), false);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j += 2)
                {
                    Geo.Cyl(t, "Caster", new Vector3(i * (L * 0.5f - 0.15f), 0, j * (D * 0.5f - 0.12f)), 0.035f, 0.035f, 0.07f, Lib.M("rubber"), 10);
                }
            var fab = Lib.M("fabric");
            var fab2 = Lib.M("fabric_dark");
            Geo.RBox(t, "Base", new Vector3(0, 0.25f, 0), new Vector3(L, 0.24f, D), 0.04f, fab);
            Geo.RBox(t, "SeatL", new Vector3(-0.42f, 0.42f, -0.06f), new Vector3(0.8f, 0.14f, 0.62f), 0.05f, fab2, false, null, 4);
            Geo.RBox(t, "SeatR", new Vector3(0.42f, 0.42f, -0.06f), new Vector3(0.8f, 0.14f, 0.62f), 0.05f, fab2, false, null, 4);
            Geo.RBox(t, "Back", new Vector3(0, 0.6f, D * 0.5f - 0.11f), new Vector3(L - 0.04f, 0.5f, 0.22f), 0.06f, fab, false, Quaternion.Euler(-6, 0, 0), 4);
            Geo.RBox(t, "ArmL", new Vector3(-L * 0.5f + 0.09f, 0.48f, 0), new Vector3(0.18f, 0.3f, D), 0.06f, fab);
            Geo.RBox(t, "ArmR", new Vector3(L * 0.5f - 0.09f, 0.48f, 0), new Vector3(0.18f, 0.3f, D), 0.06f, fab);
            var tape = Lib.M("tape");
            for (int i = -1; i <= 1; i += 2)
            {
                Geo.Box(t, "Strap", new Vector3(i * 0.55f, 0.497f, -0.06f), new Vector3(0.07f, 0.012f, 0.62f), tape, false);
                Geo.Box(t, "StrapB", new Vector3(i * 0.55f, 0.55f, D * 0.5f + 0.005f), new Vector3(0.07f, 0.5f, 0.012f), tape, false);
            }
            var col = g.AddComponent<BoxCollider>();
            col.center = new Vector3(0, f.height * 0.5f, 0);
            col.size = new Vector3(L, f.height, D);
            f.col = col;
            var trig = Geo.Node(t, "SofaTrigger", new Vector3(0, f.height * 0.5f, 0));
            trig.layer = Geo.LayerInteract;
            var tc = trig.AddComponent<BoxCollider>(); tc.isTrigger = true; tc.size = new Vector3(L + 0.06f, f.height + 0.06f, D + 0.06f);
            var ia = trig.AddComponent<Interactable>(); ia.kind = IKind.Sofa; ia.furniture = f;
            World.I.sofa = f;
            return f;
        }

        // ---------------------------------------------------------------- 靜態家具
        public static void TvCabinet(Transform p, Vector3 pos, float yaw)
        {
            var g = Geo.Node(p, "TvCabinet", pos, Quaternion.Euler(0, yaw, 0)).transform;
            var w = Lib.M("lightwood");
            Geo.Box(g, "Body", new Vector3(0, 0.27f, 0), new Vector3(1.6f, 0.42f, 0.42f), w, true);
            Geo.Box(g, "Top", new Vector3(0, 0.495f, 0), new Vector3(1.64f, 0.03f, 0.45f), w, true);
            for (int i = 0; i < 4; i++) Geo.Box(g, "Leg", new Vector3(-0.72f + i * 0.48f, 0.03f, 0), new Vector3(0.04f, 0.06f, 0.3f), Lib.M("black"), false);
            Geo.Box(g, "Door1", new Vector3(-0.4f, 0.27f, -0.212f), new Vector3(0.78f, 0.38f, 0.01f), Lib.M("paint_white"), false);
            Geo.Box(g, "Door2", new Vector3(0.4f, 0.27f, -0.212f), new Vector3(0.78f, 0.38f, 0.01f), Lib.M("paint_white"), false);
        }

        public static void CoffeeTable(Transform p, Vector3 pos, float yaw)
        {
            var g = Geo.Node(p, "CoffeeTable", pos, Quaternion.Euler(0, yaw, 0)).transform;
            var w = Lib.M("lightwood");
            Geo.Box(g, "Top", new Vector3(0, 0.4f, 0), new Vector3(0.9f, 0.04f, 0.5f), w, true);
            for (int i = 0; i < 4; i++) Geo.Box(g, "Leg", new Vector3((i % 2 == 0 ? -1 : 1) * 0.4f, 0.19f, (i < 2 ? -1 : 1) * 0.2f), new Vector3(0.04f, 0.38f, 0.04f), w, true);
            Geo.Box(g, "Mug", new Vector3(0.2f, 0.47f, 0.05f), new Vector3(0.08f, 0.1f, 0.08f), Lib.M("paint_white"), false);
        }

        public static void SideTable(Transform p, Vector3 pos)
        {
            var g = Geo.Node(p, "SideTable", pos).transform;
            var w = Lib.M("lightwood");
            Geo.Box(g, "Top", new Vector3(0, 0.53f, 0), new Vector3(0.46f, 0.03f, 0.46f), w, true);
            Geo.Box(g, "Shelf", new Vector3(0, 0.2f, 0), new Vector3(0.42f, 0.02f, 0.42f), w, false);
            for (int i = 0; i < 4; i++) Geo.Box(g, "Leg", new Vector3((i % 2 == 0 ? -1 : 1) * 0.2f, 0.26f, (i < 2 ? -1 : 1) * 0.2f), new Vector3(0.035f, 0.52f, 0.035f), w, true);
        }

        public static void Shelf(Transform p, Vector3 pos, float yaw, int books)
        {
            var g = Geo.Node(p, "Shelf", pos, Quaternion.Euler(0, yaw, 0)).transform;
            var w = Lib.M("lightwood");
            Geo.Box(g, "SideL", new Vector3(-0.44f, 0.9f, 0), new Vector3(0.03f, 1.8f, 0.32f), w, true);
            Geo.Box(g, "SideR", new Vector3(0.44f, 0.9f, 0), new Vector3(0.03f, 1.8f, 0.32f), w, true);
            Geo.Box(g, "Back", new Vector3(0, 0.9f, 0.15f), new Vector3(0.9f, 1.8f, 0.01f), w, true);
            for (int i = 0; i < 5; i++) Geo.Box(g, "Board", new Vector3(0, 0.02f + i * 0.44f, 0), new Vector3(0.86f, 0.025f, 0.3f), w, true);
            var rnd = new System.Random(11);
            for (int k = 0; k < books; k++)
            {
                float bw = 0.03f + (float)rnd.NextDouble() * 0.02f, bh = 0.2f + (float)rnd.NextDouble() * 0.08f;
                var mesh = Geo.BoxMesh(new Vector3(bw, bh, 0.2f), 1f, new Vector2((k % 8) * 0.125f + 0.03f, (k / 8 % 2) * 0.5f + 0.15f));
                var b = Geo.Node(g, "Book", new Vector3(-0.38f + k * 0.045f, 0.47f + bh * 0.5f, 0), Quaternion.Euler(0, 0, k == books - 1 ? 12 : 0));
                Geo.Show(b, mesh, Lib.M("books"));
            }
        }

        public static void Carton(Transform p, Vector3 pos, Vector3 size, float yaw, bool taped = true)
        {
            var g = Geo.Box(p, "Carton", pos + Vector3.up * size.y * 0.5f, size, Lib.M("cardboard_print"), true, 0.6f, Quaternion.Euler(0, yaw, 0));
            if (taped) Geo.Box(g.transform, "Tape", new Vector3(0, size.y * 0.5f + 0.002f, 0), new Vector3(0.06f, 0.004f, size.z + 0.002f), Lib.M("tape"), false);
            if (taped) Geo.Box(g.transform, "TapeF", new Vector3(0, size.y * 0.35f, -size.z * 0.5f - 0.002f), new Vector3(0.06f, size.y * 0.3f, 0.004f), Lib.M("tape"), false);
        }

        public static void Bubble(Transform p, Vector3 pos)
        {
            var g = Geo.Node(p, "Bubble", pos).transform;
            var m = Lib.M("bubble");
            for (int i = 0; i < 4; i++)
            {
                var q = Geo.Quad(g, "Sheet", new Vector3(i * 0.05f - 0.08f, 0.05f + i * 0.03f, i * 0.04f), new Vector2(0.55f, 0.4f), Quaternion.Euler(70 - i * 25, i * 40, i * 15) * Vector3.up, m, false);
            }
        }

        public static void WallClock(Transform p, Vector3 pos, Vector3 normal)
        {
            var g = Geo.Node(p, "Clock", pos, Quaternion.LookRotation(normal)).transform;
            Geo.Cyl(g, "Rim", Vector3.zero, 0.16f, 0.16f, 0.035f, Lib.M("black"), 28, Quaternion.Euler(90, 0, 0));
            Geo.Cyl(g, "Face", new Vector3(0, 0, 0.036f), 0.145f, 0.145f, 0.002f, Lib.M("paint_white"), 28, Quaternion.Euler(90, 0, 0));
            Geo.Box(g, "H", new Vector3(0.02f, 0.03f, 0.042f), new Vector3(0.01f, 0.08f, 0.003f), Lib.M("black"), false, 1, Quaternion.Euler(0, 0, -40));
            Geo.Box(g, "M", new Vector3(-0.02f, 0.045f, 0.044f), new Vector3(0.007f, 0.11f, 0.003f), Lib.M("black"), false, 1, Quaternion.Euler(0, 0, 25));
        }

        public static void Rug(Transform p, Vector3 pos, Vector2 size)
        {
            var g = Geo.Box(p, "Rug", pos + Vector3.up * 0.004f, new Vector3(size.x, 0.008f, size.y), Lib.M("rug"), false, 2.2f);
            g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        public static void ShoeCabinet(Transform p, Vector3 pos, float yaw, float len)
        {
            var g = Geo.Node(p, "ShoeCabinet", pos, Quaternion.Euler(0, yaw, 0)).transform;
            Geo.Box(g, "Body", new Vector3(0, 0.5f, 0), new Vector3(len, 1.0f, 0.38f), Lib.M("paint_white"), true);
            Geo.Box(g, "Top", new Vector3(0, 1.015f, 0), new Vector3(len + 0.02f, 0.03f, 0.4f), Lib.M("lightwood"), true);
            for (int i = 0; i < 3; i++) Geo.Box(g, "Door", new Vector3(-len * 0.5f + len / 6 + i * len / 3, 0.5f, -0.192f), new Vector3(len / 3 - 0.01f, 0.95f, 0.01f), Lib.M("paint_white"), false);
            Geo.Box(g, "Key", new Vector3(len * 0.3f, 1.04f, 0), new Vector3(0.12f, 0.02f, 0.08f), Lib.M("lightwood"), false);
            Geo.Box(g, "Shoe1", new Vector3(-len * 0.25f, 1.07f, -0.04f), new Vector3(0.1f, 0.08f, 0.26f), Lib.M("paint_white"), false);
            Geo.Box(g, "Shoe2", new Vector3(-len * 0.25f + 0.12f, 1.07f, -0.02f), new Vector3(0.1f, 0.08f, 0.26f), Lib.M("paint_white"), false);
        }

        public static void CoatRack(Transform p, Vector3 pos)
        {
            var g = Geo.Node(p, "CoatRack", pos).transform;
            Geo.Cyl(g, "Base", Vector3.zero, 0.2f, 0.2f, 0.03f, Lib.M("black"), 20);
            Geo.Cyl(g, "Pole", new Vector3(0, 0.03f, 0), 0.018f, 0.018f, 1.7f, Lib.M("lightwood"), 10);
            for (int i = 0; i < 4; i++) Geo.Box(g, "Peg", Quaternion.Euler(0, i * 90, 0) * new Vector3(0, 1.62f, 0.08f), new Vector3(0.02f, 0.02f, 0.16f), Lib.M("lightwood"), false, 1, Quaternion.Euler(-30, i * 90, 0));
            Geo.RBox(g, "Coat", new Vector3(0, 1.2f, 0.1f), new Vector3(0.42f, 0.8f, 0.14f), 0.06f, Lib.M("fabric_dark"));
            var col = g.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.9f, 0.05f);
            col.size = new Vector3(0.42f, 1.8f, 0.42f);
        }

        public static void LaundryRack(Transform p, Vector3 pos, float yaw)
        {
            var g = Geo.Node(p, "LaundryRack", pos, Quaternion.Euler(0, yaw, 0)).transform;
            var steel = Lib.M("steel");
            for (int s = -1; s <= 1; s += 2)
            {
                Geo.Box(g, "LegA", new Vector3(s * 0.45f, 0.55f, -0.15f), new Vector3(0.02f, 1.12f, 0.02f), steel, false, 1, Quaternion.Euler(-12, 0, 0));
                Geo.Box(g, "LegB", new Vector3(s * 0.45f, 0.55f, 0.15f), new Vector3(0.02f, 1.12f, 0.02f), steel, false, 1, Quaternion.Euler(12, 0, 0));
            }
            for (int i = 0; i < 3; i++) Geo.Cyl(g, "Bar", new Vector3(-0.45f, 1.08f - i * 0.02f, -0.04f + i * 0.04f), 0.008f, 0.008f, 0.9f, steel, 6, Quaternion.Euler(0, 0, -90));
            Geo.Box(g, "Towel", new Vector3(-0.15f, 0.9f, 0), new Vector3(0.35f, 0.36f, 0.02f), Lib.M("towel"), false);
            Geo.Box(g, "Shirt", new Vector3(0.22f, 0.88f, 0.03f), new Vector3(0.32f, 0.4f, 0.02f), Lib.M("paint_white"), false);
            var col = g.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.55f, 0); col.size = new Vector3(0.95f, 1.1f, 0.4f);
        }

        public static void WindChime(Transform p, Vector3 pos)
        {
            var g = Geo.Node(p, "Chime", pos).transform;
            Geo.Cyl(g, "Top", Vector3.zero, 0.07f, 0.07f, 0.015f, Lib.M("lightwood"), 16);
            for (int i = 0; i < 5; i++)
            {
                var d = Quaternion.Euler(0, i * 72, 0) * Vector3.forward * 0.05f;
                Geo.Cyl(g, "Tube", d + Vector3.down * (0.12f + i * 0.025f), 0.007f, 0.007f, 0.1f + i * 0.025f, Lib.M("steel"), 8);
            }
            Geo.Box(g, "String", new Vector3(0, 0.15f, 0), new Vector3(0.003f, 0.3f, 0.003f), Lib.M("twine"), false);
        }

        public static void AcUnit(Transform p, Vector3 pos, float yaw)
        {
            var g = Geo.Node(p, "AC", pos, Quaternion.Euler(0, yaw, 0)).transform;
            Geo.Box(g, "Body", new Vector3(0, 0.3f, 0), new Vector3(0.78f, 0.56f, 0.3f), Lib.M("paint_white"), true);
            Geo.Cyl(g, "Grille", new Vector3(-0.12f, 0.3f, -0.15f), 0.2f, 0.2f, 0.01f, Lib.M("black"), 24, Quaternion.Euler(-90, 0, 0));
            Geo.Box(g, "Feet", new Vector3(0, 0.0f, 0), new Vector3(0.7f, 0.04f, 0.34f), Lib.M("steel"), false);
        }
    }
}
