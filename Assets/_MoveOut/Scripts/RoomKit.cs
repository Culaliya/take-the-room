using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MoveOut
{
    /// <summary>房間外殼、門框（門／衣櫃／鐵捲門／磨砂玻璃門／出口）、門口轉接、門牌。</summary>
    public static class RoomKit
    {
        public const float T = 0.12f;

        public class Opening
        {
            public char side;      // N=z1, S=z0, W=x0, E=x1
            public float center;   // 沿牆座標
            public float width, sill, height;
            public bool window;
        }

        // ---------------------------------------------------------------- 遮罩
        public static void SetRenderMask(GameObject g, uint mask)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = mask;
        }

        public static void SetLightMask(Light l, uint mask)
        {
            l.renderingLayerMask = unchecked((int)mask);
            var ad = l.GetComponent<UniversalAdditionalLightData>();
            if (ad == null) ad = l.gameObject.AddComponent<UniversalAdditionalLightData>();
            ad.renderingLayers = mask;
        }

        public static void ApplySpaceMasks(Space s)
        {
            SetRenderMask(s.gameObject, s.RenderMask);
            foreach (var l in s.GetComponentsInChildren<Light>(true))
            {
                if (l.GetComponentInParent<Item>() != null) { SetLightMask(l, s.RenderMask); continue; }
                SetLightMask(l, s.RenderMask);
            }
        }

        // ---------------------------------------------------------------- 外殼
        public static void Shell(Space s, float x0, float x1, float z0, float z1, float H, string floor, string wall, List<Opening> ops, bool hasSouthWall, bool ceiling = true, float floorTile = 1.2f, bool openNorth = false, string ceilMat = "ceiling")
        {
            var root = Geo.Node(s.transform, "Shell").transform;
            float zs = hasSouthWall ? z0 - T : z0;
            // 地板、天花板
            Geo.Box(root, "Floor", new Vector3((x0 + x1) * 0.5f, -0.05f, (zs + z1 + T) * 0.5f), new Vector3(x1 - x0 + 2 * T, 0.1f, z1 + T - zs), Lib.M(floor), true, floorTile);
            if (ceiling)
            {
                var c = Geo.Box(root, "Ceiling", new Vector3((x0 + x1) * 0.5f, H + 0.05f, (zs + z1 + T) * 0.5f), new Vector3(x1 - x0 + 2 * T, 0.1f, z1 + T - zs), Lib.M(ceilMat), true, 1.5f);
                s.ceiling.Add(c.GetComponent<Renderer>());
            }
            // 四面牆
            Wall(s, root, 'W', x0, z0, z1, zs, H, wall, ops);
            Wall(s, root, 'E', x1, z0, z1, zs, H, wall, ops);
            if (!openNorth) Wall(s, root, 'N', z1, x0, x1, 0, H, wall, ops);
            if (hasSouthWall) Wall(s, root, 'S', z0, x0, x1, 0, H, wall, ops);
        }

        /// <summary>沿一面牆切出開口後補牆塊。W/E 牆沿 z，N/S 牆沿 x。牆在室內外側（厚度 T 往外）。</summary>
        static void Wall(Space s, Transform root, char side, float at, float a, float b, float zs, float H, string mat, List<Opening> ops)
        {
            var list = new List<Opening>();
            foreach (var o in ops) if (o.side == side) list.Add(o);
            list.Sort((p, q) => p.center.CompareTo(q.center));
            float start = a, end = b;
            if (side == 'W' || side == 'E') { start = zs; end = b + T; }
            var segs = new List<(float u0, float u1, float y0, float y1)>();
            float cur = start;
            foreach (var o in list)
            {
                float l = o.center - o.width * 0.5f, r = o.center + o.width * 0.5f;
                if (l > cur) segs.Add((cur, l, 0, H));
                if (o.sill > 0.001f) segs.Add((l, r, 0, o.sill));
                if (o.sill + o.height < H - 0.001f) segs.Add((l, r, o.sill + o.height, H));
                cur = r;
            }
            if (end > cur) segs.Add((cur, end, 0, H));
            var m = Lib.M(mat);
            int i = 0;
            foreach (var (u0, u1, y0, y1) in segs)
            {
                float len = u1 - u0, cu = (u0 + u1) * 0.5f, hy = y1 - y0, cy = (y0 + y1) * 0.5f;
                Vector3 c, sz;
                switch (side)
                {
                    case 'W': c = new Vector3(at - T * 0.5f, cy, cu); sz = new Vector3(T, hy, len); break;
                    case 'E': c = new Vector3(at + T * 0.5f, cy, cu); sz = new Vector3(T, hy, len); break;
                    case 'N': c = new Vector3(cu, cy, at + T * 0.5f); sz = new Vector3(len, hy, T); break;
                    default: c = new Vector3(cu, cy, at - T * 0.5f); sz = new Vector3(len, hy, T); break;
                }
                Geo.Box(root, "Wall" + side + (i++), c, sz, m, true, 1.6f);
                // 踢腳板
                if (y0 < 0.01f && (side == 'N' || side == 'S' || (u0 >= a - 0.01f && u1 <= b + 0.01f) || true))
                {
                    float bl0 = Mathf.Max(u0, a), bl1 = Mathf.Min(u1, b);
                    if (bl1 - bl0 > 0.05f)
                    {
                        float bc = (bl0 + bl1) * 0.5f, bl = bl1 - bl0;
                        Vector3 bcp, bsz;
                        switch (side)
                        {
                            case 'W': bcp = new Vector3(at + 0.008f, 0.045f, bc); bsz = new Vector3(0.016f, 0.09f, bl); break;
                            case 'E': bcp = new Vector3(at - 0.008f, 0.045f, bc); bsz = new Vector3(0.016f, 0.09f, bl); break;
                            case 'N': bcp = new Vector3(bc, 0.045f, at - 0.008f); bsz = new Vector3(bl, 0.09f, 0.016f); break;
                            default: bcp = new Vector3(bc, 0.045f, at + 0.008f); bsz = new Vector3(bl, 0.09f, 0.016f); break;
                        }
                        Geo.Box(root, "Base", bcp, bsz, Lib.M("trim"), false);
                    }
                }
            }
        }

        /// <summary>窗：白框、十字窗櫺、過曝的磨砂玻璃（不擋光）、窗台。</summary>
        public static void Window(Space s, char side, float at, float center, float w, float sill, float h, bool curtains = true)
        {
            var root = Geo.Node(s.transform, "Window").transform;
            Vector3 inward, along;
            Vector3 face;
            switch (side)
            {
                case 'W': inward = Vector3.right; along = Vector3.forward; face = new Vector3(at, 0, center); break;
                case 'E': inward = Vector3.left; along = Vector3.forward; face = new Vector3(at, 0, center); break;
                case 'N': inward = Vector3.back; along = Vector3.right; face = new Vector3(center, 0, at); break;
                default: inward = Vector3.forward; along = Vector3.right; face = new Vector3(center, 0, at); break;
            }
            var rot = Quaternion.LookRotation(inward);
            var g = Geo.Node(root, "Win", face, rot).transform; // 本地：x 沿牆、z 朝室內、y 向上
            var trim = Lib.M("trim");
            float fw = 0.05f;
            // 外框
            Geo.Box(g, "L", new Vector3(-w * 0.5f + fw * 0.5f, sill + h * 0.5f, -T * 0.5f), new Vector3(fw, h, T), trim, false);
            Geo.Box(g, "R", new Vector3(w * 0.5f - fw * 0.5f, sill + h * 0.5f, -T * 0.5f), new Vector3(fw, h, T), trim, false);
            Geo.Box(g, "Top", new Vector3(0, sill + h - fw * 0.5f, -T * 0.5f), new Vector3(w, fw, T), trim, false);
            Geo.Box(g, "Bot", new Vector3(0, sill + fw * 0.5f, -T * 0.5f), new Vector3(w, fw, T), trim, false);
            // 窗櫺
            int cols = w > 1.6f ? 3 : 2;
            for (int i = 1; i < cols; i++) Geo.Box(g, "Mull", new Vector3(-w * 0.5f + w * i / cols, sill + h * 0.5f, -T * 0.6f), new Vector3(0.035f, h, 0.04f), trim, false);
            Geo.Box(g, "Tran", new Vector3(0, sill + h * 0.62f, -T * 0.6f), new Vector3(w, 0.035f, 0.04f), trim, false);
            // 過曝玻璃
            var pane = Geo.Quad(g, "Glow", new Vector3(0, sill + h * 0.5f, -T * 0.85f), new Vector2(w - 0.02f, h - 0.02f), Vector3.forward, Lib.M("window_glow"), false);
            pane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 窗台
            Geo.Box(g, "Sill", new Vector3(0, sill - 0.015f, 0.05f), new Vector3(w + 0.12f, 0.03f, 0.14f), trim, true);
            if (curtains)
            {
                var cm = Lib.M("curtain");
                Geo.Quad(g, "CurtL", new Vector3(-w * 0.5f - 0.05f, sill + h * 0.5f + 0.1f, 0.12f), new Vector2(0.5f, h + 0.4f), Vector3.forward, cm, false);
                Geo.Quad(g, "CurtR", new Vector3(w * 0.5f + 0.05f, sill + h * 0.5f + 0.1f, 0.12f), new Vector2(0.5f, h + 0.4f), Vector3.forward, cm, false);
                Geo.Cyl(g, "Rod", new Vector3(-w * 0.5f - 0.35f, sill + h + 0.32f, 0.12f), 0.012f, 0.012f, w + 0.7f, Lib.M("steel"), 8, Quaternion.Euler(0, 0, -90), true);
            }
        }

        // ---------------------------------------------------------------- 門框
        public static Frame MakeFrame(Space s, string id, string label, FrameKind kind, char side, float at, float center, float w, float h, float sill = 0)
        {
            Vector3 outward, pos;
            switch (side)
            {
                case 'W': outward = Vector3.left; pos = new Vector3(at - T, sill, center); break;
                case 'E': outward = Vector3.right; pos = new Vector3(at + T, sill, center); break;
                case 'N': outward = Vector3.forward; pos = new Vector3(center, sill, at + T); break;
                default: outward = Vector3.back; pos = new Vector3(center, sill, at - T); break;
            }
            var g = Geo.Node(s.transform, "Frame_" + id, pos, Quaternion.LookRotation(outward));
            var f = g.AddComponent<Frame>();
            f.id = id; f.label = label; f.kind = kind; f.space = s; f.width = w; f.height = h; f.pose = g.transform; f.depth = T;
            s.frames.Add(f);
            BuildFrameVisual(f, sill);
            return f;
        }

        static GameObject Trigger(Transform parent, string name, Vector3 c, Vector3 size, IKind kind, Frame f = null, Mouth m = null)
        {
            var g = Geo.Node(parent, name, c);
            g.layer = Geo.LayerInteract;
            var bc = g.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
            var it = g.AddComponent<Interactable>();
            it.kind = kind; it.frame = f; it.mouth = m;
            return g;
        }

        static void KeepOut(Transform parent, Vector3 c, Vector3 size)
        {
            var g = Geo.Node(parent, "KeepOut", c);
            g.layer = Geo.LayerKeepOut;
            var bc = g.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
        }

        static void BuildFrameVisual(Frame f, float sill)
        {
            var t = f.pose;
            float w = f.width, h = f.height;
            var trim = Lib.M("trim");
            var front = -T; // A 這側的牆面
            // 門框內襯
            var jambMat = f.kind == FrameKind.Wardrobe ? Lib.M("wardrobe") : f.kind == FrameKind.Shutter ? Lib.M("steel") : trim;
            Geo.Box(t, "JambL", new Vector3(-w * 0.5f - 0.01f, h * 0.5f, -T * 0.5f), new Vector3(0.02f, h, T), jambMat, false);
            Geo.Box(t, "JambR", new Vector3(w * 0.5f + 0.01f, h * 0.5f, -T * 0.5f), new Vector3(0.02f, h, T), jambMat, false);
            Geo.Box(t, "JambT", new Vector3(0, h + 0.01f, -T * 0.5f), new Vector3(w + 0.04f, 0.02f, T), jambMat, false);
            if (sill > 0.001f) Geo.Box(t, "JambB", new Vector3(0, -0.01f, -T * 0.5f), new Vector3(w + 0.04f, 0.02f, T), jambMat, true);
            // 擋路（關門時）
            var bl = Geo.Box(t, "Blocker", new Vector3(0, h * 0.5f, -T * 0.5f), new Vector3(w, h, T), trim, true);
            Object.Destroy(bl.GetComponent<MeshRenderer>());
            Object.Destroy(bl.GetComponent<MeshFilter>());
            f.blocker = bl.GetComponent<Collider>();
            // 門牌掛勾
            float plateY = h + 0.2f;
            float plateZ = front - 0.012f;
            float plateX = 0;
            if (f.kind == FrameKind.Wardrobe) { plateY = h + 0.12f; plateZ = front - 0.115f; }
            if (f.kind == FrameKind.Shutter) { plateY = h + 0.17f; plateZ = front - 0.2f; }
            if (f.kind == FrameKind.Exit) { plateX = w * 0.5f + 0.42f; plateY = 1.45f; }
            var anchor = Geo.Node(t, "PlateAnchor", new Vector3(plateX, plateY, plateZ), Quaternion.Euler(0, 180, 0));
            f.plateAnchor = anchor.transform;
            Geo.Cyl(anchor.transform, "Hook", new Vector3(0, 0.1f, -0.004f), 0.008f, 0.008f, 0.03f, Lib.M("brass"), 8, Quaternion.Euler(90, 0, 0));
            f.fadedMark = Geo.Quad(anchor.transform, "Faded", new Vector3(0, -0.005f, -0.003f), new Vector2(0.36f, 0.18f), Vector3.forward, Lib.M("faded_mark"), false);
            Trigger(anchor.transform, "PlateTrigger", new Vector3(0, 0.0f, 0.05f), new Vector3(0.42f, 0.3f, 0.16f), IKind.Plate, f);
            // 禁放區
            KeepOut(t, new Vector3(0, 1f, front - 0.55f), new Vector3(w + 0.3f, 2f, 1.1f));
            // 漏光、漏聲
            var lightPos = new Vector3(0, Mathf.Min(h * 0.85f, 2.0f), front - 0.15f);
            f.leak = Geo.SpotLight(t, lightPos, (Quaternion.Euler(30, 0, 0) * Vector3.back), Color.white, 0, 5.5f, 115, false);
            f.leak.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -0.55f, -1f));
            var la = Geo.Node(t, "LeakAudio", new Vector3(0, h * 0.5f, front - 0.1f));
            f.leakAudio = la.AddComponent<AudioSource>();
            f.leakAudio.loop = true; f.leakAudio.spatialBlend = 1; f.leakAudio.minDistance = 1.2f; f.leakAudio.maxDistance = 16; f.leakAudio.playOnAwake = false; f.leakAudio.volume = 0; f.leakAudio.dopplerLevel = 0;

            var anim = t.gameObject.AddComponent<DoorAnim>();
            f.door = anim;
            switch (f.kind)
            {
                case FrameKind.Door: DoorLeaf(f, anim, front); f.openSfx = "door_open"; f.closeSfx = "door_close"; f.closedLeak = 0.05f; Casing(f, front, trim); Backing(f, "concrete", 0.3f); break;
                case FrameKind.GlassDoor: GlassLeaves(f, anim); f.openSfx = "glass_open"; f.closeSfx = "glass_close"; f.closedLeak = 0.42f; Casing(f, front, trim); Backing(f, "concrete", 0.3f); break;
                case FrameKind.Wardrobe: Wardrobe(f, anim, sill); f.openSfx = "wardrobe_open"; f.closeSfx = "wardrobe_close"; f.closedLeak = 0.06f; break;
                case FrameKind.Shutter: Shutter(f, anim, front); f.openSfx = "shutter_open"; f.closeSfx = "shutter_close"; f.closedLeak = 0.08f; anim.speed = 0.75f; Backing(f, "concrete", 0.35f); break;
                case FrameKind.Exit: ExitFrame(f, front); f.alwaysOpen = true; f.closedLeak = 1f; break;
            }
            if (f.backing) f.backing.SetActive(false);
        }

        static void Casing(Frame f, float front, Material trim)
        {
            var t = f.pose;
            float w = f.width, h = f.height;
            Geo.Box(t, "CaseL", new Vector3(-w * 0.5f - 0.04f, h * 0.5f + 0.02f, front - 0.01f), new Vector3(0.08f, h + 0.04f, 0.02f), trim, false);
            Geo.Box(t, "CaseR", new Vector3(w * 0.5f + 0.04f, h * 0.5f + 0.02f, front - 0.01f), new Vector3(0.08f, h + 0.04f, 0.02f), trim, false);
            Geo.Box(t, "CaseT", new Vector3(0, h + 0.05f, front - 0.01f), new Vector3(w + 0.16f, 0.08f, 0.02f), trim, false);
        }

        static void DoorLeaf(Frame f, DoorAnim anim, float front)
        {
            var t = f.pose;
            float w = f.width, h = f.height;
            var pivot = Geo.Node(t, "Hinge", new Vector3(-w * 0.5f + 0.005f, 0, -0.035f)).transform;
            var leaf = Geo.Box(pivot, "Leaf", new Vector3((w - 0.01f) * 0.5f, (h - 0.01f) * 0.5f, 0), new Vector3(w - 0.01f, h - 0.01f, 0.04f), Lib.M("door"), false, 1f);
            // 門板凹框
            for (int s = -1; s <= 1; s += 2)
            {
                Geo.Box(pivot, "Panel", new Vector3((w - 0.01f) * 0.5f, h * 0.72f, s * 0.022f), new Vector3(w * 0.62f, h * 0.34f, 0.006f), Lib.M("door"), false);
                Geo.Box(pivot, "Panel", new Vector3((w - 0.01f) * 0.5f, h * 0.28f, s * 0.022f), new Vector3(w * 0.62f, h * 0.34f, 0.006f), Lib.M("door"), false);
                Geo.Cyl(pivot, "Knob", new Vector3(w - 0.09f, 1.0f, s * 0.02f), 0.028f, 0.028f, 0.05f * s, Lib.M("brass"), 12, Quaternion.Euler(90, 0, 0));
            }
            anim.hinges.Add(pivot);
            anim.angles.Add(-98);
            Trigger(pivot, "DoorTrigger", new Vector3((w - 0.01f) * 0.5f, h * 0.5f, 0), new Vector3(w, h, 0.16f), IKind.Door, f);
        }

        static void GlassLeaves(Frame f, DoorAnim anim)
        {
            var t = f.pose;
            float w = f.width, h = f.height;
            float lw = w * 0.5f - 0.005f;
            for (int s = -1; s <= 1; s += 2)
            {
                var pivot = Geo.Node(t, "Hinge", new Vector3(s * (w * 0.5f - 0.005f), 0, -0.035f)).transform;
                float dir = -s;
                var trim = Lib.M("trim");
                Geo.Box(pivot, "Stile1", new Vector3(dir * 0.04f, h * 0.5f, 0), new Vector3(0.08f, h - 0.01f, 0.045f), trim, false);
                Geo.Box(pivot, "Stile2", new Vector3(dir * (lw - 0.04f), h * 0.5f, 0), new Vector3(0.08f, h - 0.01f, 0.045f), trim, false);
                Geo.Box(pivot, "RailT", new Vector3(dir * lw * 0.5f, h - 0.05f, 0), new Vector3(lw, 0.1f, 0.045f), trim, false);
                Geo.Box(pivot, "RailB", new Vector3(dir * lw * 0.5f, 0.12f, 0), new Vector3(lw, 0.24f, 0.045f), trim, false);
                Geo.Box(pivot, "RailM", new Vector3(dir * lw * 0.5f, h * 0.55f, 0), new Vector3(lw, 0.05f, 0.045f), trim, false);
                var gm = Lib.Inst("frosted");
                f.glowMats.Add(gm);
                var p1 = Geo.Box(pivot, "Frost1", new Vector3(dir * lw * 0.5f, (0.24f + h * 0.55f) * 0.5f, 0), new Vector3(lw - 0.15f, h * 0.55f - 0.24f, 0.012f), gm, false, 1, null, false);
                var p2 = Geo.Box(pivot, "Frost2", new Vector3(dir * lw * 0.5f, (h * 0.55f + h - 0.1f) * 0.5f, 0), new Vector3(lw - 0.15f, h * 0.45f - 0.13f, 0.012f), gm, false, 1, null, false);
                Geo.Cyl(pivot, "Handle", new Vector3(dir * (lw - 0.1f), 1.0f, -0.03f), 0.012f, 0.012f, 0.22f, Lib.M("brass"), 8);
                anim.hinges.Add(pivot);
                anim.angles.Add(s < 0 ? -95 : 95);
                Trigger(pivot, "DoorTrigger", new Vector3(dir * lw * 0.5f, h * 0.5f, 0), new Vector3(lw, h, 0.16f), IKind.Door, f);
            }
        }

        static void Wardrobe(Frame f, DoorAnim anim, float sill)
        {
            var t = f.pose;
            float w = f.width, h = f.height;
            var wood = Lib.M("wardrobe");
            float front = -T - 0.1f;
            // 櫃體（往 A 突出 10cm）
            Geo.Box(t, "SideL", new Vector3(-w * 0.5f - 0.07f, (h - sill) * 0.5f + 0.06f, -T - 0.05f), new Vector3(0.14f, h + sill + 0.12f, 0.1f), wood, true);
            Geo.Box(t, "SideR", new Vector3(w * 0.5f + 0.07f, (h - sill) * 0.5f + 0.06f, -T - 0.05f), new Vector3(0.14f, h + sill + 0.12f, 0.1f), wood, true);
            Geo.Box(t, "Plinth", new Vector3(0, -sill * 0.5f, -T - 0.05f), new Vector3(w + 0.28f, sill, 0.1f), wood, true);
            Geo.Box(t, "Crown", new Vector3(0, h + 0.12f, -T - 0.06f), new Vector3(w + 0.36f, 0.24f, 0.12f), wood, false);
            Geo.Box(t, "CrownLip", new Vector3(0, h + 0.25f, -T - 0.08f), new Vector3(w + 0.44f, 0.04f, 0.16f), wood, false);
            Geo.Box(t, "Floor", new Vector3(0, -0.01f, -T * 0.5f - 0.05f), new Vector3(w, 0.02f, T + 0.1f), wood, true);
            float lw = w * 0.5f - 0.004f;
            for (int s = -1; s <= 1; s += 2)
            {
                var pivot = Geo.Node(t, "Hinge", new Vector3(s * (w * 0.5f - 0.002f), 0, front - 0.012f)).transform;
                float dir = -s;
                Geo.Box(pivot, "Leaf", new Vector3(dir * lw * 0.5f, h * 0.5f, 0), new Vector3(lw, h - 0.006f, 0.022f), wood, false);
                Geo.Box(pivot, "PanelU", new Vector3(dir * lw * 0.5f, h * 0.7f, -0.014f), new Vector3(lw * 0.7f, h * 0.42f, 0.006f), wood, false);
                Geo.Box(pivot, "PanelD", new Vector3(dir * lw * 0.5f, h * 0.24f, -0.014f), new Vector3(lw * 0.7f, h * 0.36f, 0.006f), wood, false);
                Geo.Cyl(pivot, "Pull", new Vector3(dir * (lw - 0.06f), h * 0.5f, -0.012f), 0.014f, 0.014f, 0.05f, Lib.M("brass"), 10, Quaternion.Euler(-90, 0, 0));
                anim.hinges.Add(pivot);
                anim.angles.Add(s < 0 ? 100 : -100);
                Trigger(pivot, "DoorTrigger", new Vector3(dir * lw * 0.5f, h * 0.5f, 0), new Vector3(lw, h, 0.14f), IKind.Door, f);
            }
            // 空衣櫃（沒接房間時）
            var bk = Geo.Node(t, "Backing").transform;
            Geo.Box(bk, "Back", new Vector3(0, h * 0.5f, 0.56f), new Vector3(w, h, 0.02f), wood, true);
            Geo.Box(bk, "L", new Vector3(-w * 0.5f, h * 0.5f, 0.28f), new Vector3(0.02f, h, 0.56f), wood, true);
            Geo.Box(bk, "R", new Vector3(w * 0.5f, h * 0.5f, 0.28f), new Vector3(0.02f, h, 0.56f), wood, true);
            Geo.Box(bk, "Bottom", new Vector3(0, -0.01f, 0.28f), new Vector3(w, 0.02f, 0.56f), wood, true);
            Geo.Box(bk, "Top", new Vector3(0, h, 0.28f), new Vector3(w, 0.02f, 0.56f), wood, true);
            Geo.Cyl(bk, "Rail", new Vector3(-w * 0.5f, h - 0.15f, 0.28f), 0.012f, 0.012f, w, Lib.M("steel"), 8, Quaternion.Euler(0, 0, -90));
            for (int i = 0; i < 4; i++)
            {
                float x = -w * 0.3f + i * w * 0.2f;
                var hg = Geo.Node(bk, "Hanger", new Vector3(x, h - 0.27f, 0.28f), Quaternion.Euler(0, 90, 0)).transform;
                Geo.Box(hg, "Bar", Vector3.zero, new Vector3(0.38f, 0.012f, 0.012f), Lib.M("lightwood"), false);
                Geo.Box(hg, "Arm1", new Vector3(-0.1f, 0.05f, 0), new Vector3(0.22f, 0.01f, 0.01f), Lib.M("lightwood"), false, 1, Quaternion.Euler(0, 0, 25));
                Geo.Box(hg, "Arm2", new Vector3(0.1f, 0.05f, 0), new Vector3(0.22f, 0.01f, 0.01f), Lib.M("lightwood"), false, 1, Quaternion.Euler(0, 0, -25));
            }
            f.backing = bk.gameObject;
            f.furnitureOk = false;
            f.furnitureNote = "衣櫃有底座，搬運板推不過去";
        }

        static void Shutter(Frame f, DoorAnim anim, float front)
        {
            var t = f.pose;
            float w = f.width, h = f.height;
            var steel = Lib.M("steel");
            Geo.Box(t, "Housing", new Vector3(0, h + 0.17f, front - 0.12f), new Vector3(w + 0.3f, 0.34f, 0.24f), Lib.M("shutter"), false);
            Geo.Box(t, "GuideL", new Vector3(-w * 0.5f - 0.04f, h * 0.5f, front - 0.04f), new Vector3(0.08f, h, 0.08f), steel, true);
            Geo.Box(t, "GuideR", new Vector3(w * 0.5f + 0.04f, h * 0.5f, front - 0.04f), new Vector3(0.08f, h, 0.08f), steel, true);
            var slide = Geo.Node(t, "Slide", new Vector3(0, h, front - 0.03f)).transform;
            Geo.Box(slide, "Curtain", new Vector3(0, -h * 0.5f, 0), new Vector3(w, h, 0.025f), Lib.M("shutter"), false, 0.6f);
            Geo.Box(slide, "Bar", new Vector3(0, -h + 0.03f, -0.02f), new Vector3(w, 0.06f, 0.03f), steel, false);
            Geo.Box(slide, "Handle", new Vector3(0, -h + 0.25f, -0.04f), new Vector3(0.3f, 0.03f, 0.03f), steel, false);
            anim.slide = slide;
            anim.slideClosed = slide.localPosition;
            anim.slideOpen = slide.localPosition;
            anim.scaleClosed = Vector3.one;
            anim.scaleOpen = new Vector3(1, 0.03f, 1);
            Trigger(slide, "DoorTrigger", new Vector3(0, -h * 0.5f, -0.05f), new Vector3(w, h, 0.12f), IKind.Door, f);
            // 牆上開關
            var btn = Geo.Box(t, "Switch", new Vector3(w * 0.5f + 0.28f, 1.15f, front - 0.025f), new Vector3(0.1f, 0.16f, 0.05f), Lib.M("paint_white"), false);
            Geo.Box(btn.transform, "Up", new Vector3(0, 0.035f, -0.028f), new Vector3(0.05f, 0.035f, 0.01f), Lib.M("black"), false);
            Geo.Box(btn.transform, "Down", new Vector3(0, -0.035f, -0.028f), new Vector3(0.05f, 0.035f, 0.01f), Lib.M("black"), false);
            Trigger(t, "SwitchTrigger", new Vector3(w * 0.5f + 0.28f, 1.15f, front - 0.06f), new Vector3(0.3f, 0.35f, 0.15f), IKind.Door, f);
            // 警示膠帶
            var tape = Lib.M("tape");
            Geo.Box(t, "FloorTape", new Vector3(0, 0.003f, front - 0.25f), new Vector3(w, 0.004f, 0.06f), tape, false);
        }

        static void ExitFrame(Frame f, float front)
        {
            // 公寓外牆：門牌 3F-2、信箱
            var t = f.pose;
            float w = f.width, h = f.height;
            Geo.Box(t, "Threshold", new Vector3(0, 0.01f, -T * 0.5f), new Vector3(w + 0.1f, 0.02f, T + 0.1f), Lib.M("steel"), true);
            var trim = Lib.M("steel");
            Geo.Box(t, "CaseL", new Vector3(-w * 0.5f - 0.035f, h * 0.5f, front - 0.01f), new Vector3(0.07f, h, 0.03f), trim, false);
            Geo.Box(t, "CaseR", new Vector3(w * 0.5f + 0.035f, h * 0.5f, front - 0.01f), new Vector3(0.07f, h, 0.03f), trim, false);
            Geo.Box(t, "CaseT", new Vector3(0, h + 0.035f, front - 0.01f), new Vector3(w + 0.14f, 0.07f, 0.03f), trim, false);
            Geo.Quad(t, "Address", new Vector3(-w * 0.5f - 0.38f, 1.65f, front - 0.015f), new Vector2(0.24f, 0.12f), Vector3.back, Lib.M("address"), false);
            var mb = Geo.Box(t, "Mailbox", new Vector3(-w * 0.5f - 0.38f, 1.25f, front - 0.06f), new Vector3(0.28f, 0.34f, 0.1f), Lib.M("steel"), false);
            Geo.Box(mb.transform, "Slot", new Vector3(0, 0.08f, -0.051f), new Vector3(0.2f, 0.02f, 0.005f), Lib.M("black"), false);
            Geo.Cyl(t, "Bell", new Vector3(w * 0.5f + 0.2f, 1.2f, front - 0.01f), 0.025f, 0.025f, 0.02f, Lib.M("paint_white"), 12, Quaternion.Euler(-90, 0, 0));
            // 拆掉玄關後：一面牆
            var bk = Geo.Node(t, "Backing").transform;
            Geo.Box(bk, "OneWall", new Vector3(0, h * 0.5f, -0.04f), new Vector3(w + 0.02f, h + 0.02f, 0.08f), Lib.M("plaster_ext"), true);
            var tape = Lib.M("tape");
            Geo.Box(bk, "T1", new Vector3(0, h + 0.01f, -0.085f), new Vector3(w, 0.05f, 0.004f), tape, false);
            Geo.Box(bk, "T2", new Vector3(-w * 0.5f, h * 0.5f, -0.085f), new Vector3(0.05f, h, 0.004f), tape, false);
            Geo.Box(bk, "T3", new Vector3(w * 0.5f, h * 0.5f, -0.085f), new Vector3(0.05f, h, 0.004f), tape, false);
            f.backing = bk.gameObject;
        }

        static void Backing(Frame f, string mat, float depth)
        {
            var t = f.pose;
            float w = f.width, h = f.height;
            var bk = Geo.Node(t, "Backing").transform;
            var m = Lib.M(mat);
            Geo.Box(bk, "Back", new Vector3(0, h * 0.5f, depth), new Vector3(w + 0.2f, h + 0.2f, 0.04f), m, true);
            Geo.Box(bk, "L", new Vector3(-w * 0.5f - 0.02f, h * 0.5f, depth * 0.5f), new Vector3(0.04f, h, depth), m, true);
            Geo.Box(bk, "R", new Vector3(w * 0.5f + 0.02f, h * 0.5f, depth * 0.5f), new Vector3(0.04f, h, depth), m, true);
            Geo.Box(bk, "Top", new Vector3(0, h + 0.02f, depth * 0.5f), new Vector3(w, 0.04f, depth), m, true);
            Geo.Box(bk, "Bottom", new Vector3(0, -0.02f, depth * 0.5f), new Vector3(w, 0.04f, depth), m, true);
            var tape = Lib.M("tape");
            Geo.Box(bk, "X1", new Vector3(0, h * 0.5f, depth - 0.025f), new Vector3(w * 1.1f, 0.06f, 0.004f), tape, false, 1, Quaternion.Euler(0, 0, 55));
            Geo.Box(bk, "X2", new Vector3(0, h * 0.5f, depth - 0.025f), new Vector3(w * 1.1f, 0.06f, 0.004f), tape, false, 1, Quaternion.Euler(0, 0, -55));
            f.backing = bk.gameObject;
        }

        public static void SetSealed(Frame f, bool on)
        {
            f.sealedShut = on;
            if (f.sealVisual) f.sealVisual.SetActive(on);
            if (f.fadedMark) f.fadedMark.SetActive(!on && f.plate == null);
        }

        public static void BuildSeal(Frame f)
        {
            var t = f.pose;
            float w = f.width, h = f.height;
            var g = Geo.Node(t, "Seal").transform;
            var tape = Lib.M("tape");
            float z = -T - 0.03f;
            float diag = Mathf.Sqrt(w * w + h * h);
            float ang = Mathf.Atan2(h, w) * Mathf.Rad2Deg;
            Geo.Box(g, "TapeA", new Vector3(0, h * 0.5f, z), new Vector3(diag * 0.95f, 0.07f, 0.004f), tape, false, 1, Quaternion.Euler(0, 0, ang));
            Geo.Box(g, "TapeB", new Vector3(0, h * 0.5f, z - 0.004f), new Vector3(diag * 0.95f, 0.07f, 0.004f), tape, false, 1, Quaternion.Euler(0, 0, -ang));
            Geo.Quad(g, "Notice", new Vector3(0, 1.45f, z - 0.01f), new Vector2(0.42f, 0.32f), Vector3.back, Lib.M("notice"), false);
            f.sealVisual = g.gameObject;
            g.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- 門口轉接
        public static void FitMouth(Mouth m, Frame f)
        {
            FrameKind kind;
            float w, h;
            if (f != null) { kind = f.kind; w = f.width; h = f.height; }
            else if (m.builtKind >= 0) return;
            else { kind = FrameKind.Door; w = 0.85f; h = 2.05f; }
            if (m.builtKind == (int)kind && Mathf.Approximately(m.builtW, w) && Mathf.Approximately(m.builtH, h)) return;
            m.builtKind = (int)kind; m.builtW = w; m.builtH = h;
            var s = m.room;
            if (m.adapterRoot) Object.Destroy(m.adapterRoot.gameObject);
            m.glowMats.Clear();
            var root = Geo.Node(s.mouthPose, "Adapter").transform;
            m.adapterRoot = root;
            var b = s.interior;
            float x0 = b.min.x, x1 = b.max.x, H = b.max.y;
            var wallM = Lib.M("wall");
            var trim = Lib.M("trim");
            const float th = 0.02f;
            // 牆（開口 w×h）
            float l = -w * 0.5f, r = w * 0.5f;
            if (l > x0) Geo.Box(root, "WallL", new Vector3((x0 + l) * 0.5f, H * 0.5f, th * 0.5f), new Vector3(l - x0, H, th), wallM, true, 1.6f);
            if (x1 > r) Geo.Box(root, "WallR", new Vector3((r + x1) * 0.5f, H * 0.5f, th * 0.5f), new Vector3(x1 - r, H, th), wallM, true, 1.6f);
            if (H > h) Geo.Box(root, "WallT", new Vector3(0, (h + H) * 0.5f, th * 0.5f), new Vector3(w, H - h, th), wallM, true, 1.6f);
            Geo.Box(root, "BaseL", new Vector3((x0 + l) * 0.5f, 0.045f, th + 0.008f), new Vector3(Mathf.Max(0.01f, l - x0), 0.09f, 0.016f), trim, false);
            Geo.Box(root, "BaseR", new Vector3((r + x1) * 0.5f, 0.045f, th + 0.008f), new Vector3(Mathf.Max(0.01f, x1 - r), 0.09f, 0.016f), trim, false);
            var caseMat = kind == FrameKind.Wardrobe ? Lib.M("wardrobe") : kind == FrameKind.Shutter || kind == FrameKind.Exit ? Lib.M("steel") : trim;
            Geo.Box(root, "CaseL", new Vector3(l - 0.04f, h * 0.5f + 0.02f, th + 0.01f), new Vector3(0.08f, h + 0.04f, 0.02f), caseMat, false);
            Geo.Box(root, "CaseR", new Vector3(r + 0.04f, h * 0.5f + 0.02f, th + 0.01f), new Vector3(0.08f, h + 0.04f, 0.02f), caseMat, false);
            Geo.Box(root, "CaseT", new Vector3(0, h + 0.05f, th + 0.01f), new Vector3(w + 0.16f, 0.08f, 0.02f), caseMat, false);
            // 關門時的門（從房間裡看的那一面）
            var proxy = Geo.Node(root, "Proxy").transform;
            m.proxyRoot = proxy;
            switch (kind)
            {
                case FrameKind.Wardrobe:
                {
                    var wood = Lib.M("wardrobe");
                    Geo.Box(proxy, "BackL", new Vector3(-w * 0.25f, h * 0.5f, 0.012f), new Vector3(w * 0.5f - 0.004f, h, 0.02f), wood, false);
                    Geo.Box(proxy, "BackR", new Vector3(w * 0.25f, h * 0.5f, 0.012f), new Vector3(w * 0.5f - 0.004f, h, 0.02f), wood, false);
                    Geo.Box(proxy, "Latch", new Vector3(0.05f, h * 0.5f, 0.03f), new Vector3(0.04f, 0.1f, 0.02f), Lib.M("brass"), false);
                    break;
                }
                case FrameKind.Shutter:
                    Geo.Box(proxy, "Slats", new Vector3(0, h * 0.5f, 0.012f), new Vector3(w, h, 0.02f), Lib.M("shutter"), false, 0.6f);
                    break;
                case FrameKind.GlassDoor:
                {
                    var gm = Lib.Inst("frosted");
                    m.glowMats.Add(gm);
                    Geo.Box(proxy, "Frame", new Vector3(0, h * 0.5f, 0.012f), new Vector3(w, h, 0.03f), trim, false);
                    Geo.Box(proxy, "PaneL", new Vector3(-w * 0.25f, h * 0.55f, 0.03f), new Vector3(w * 0.5f - 0.16f, h * 0.7f, 0.01f), gm, false, 1, null, false);
                    Geo.Box(proxy, "PaneR", new Vector3(w * 0.25f, h * 0.55f, 0.03f), new Vector3(w * 0.5f - 0.16f, h * 0.7f, 0.01f), gm, false, 1, null, false);
                    break;
                }
                case FrameKind.Exit:
                    Geo.Box(proxy, "Steel", new Vector3(0, h * 0.5f, 0.012f), new Vector3(w, h, 0.03f), Lib.M("steel"), false);
                    break;
                default:
                    Geo.Box(proxy, "Leaf", new Vector3(0, h * 0.5f, 0.012f), new Vector3(w - 0.01f, h - 0.01f, 0.03f), Lib.M("door"), false);
                    Geo.Box(proxy, "PanelU", new Vector3(0, h * 0.72f, 0.03f), new Vector3(w * 0.62f, h * 0.34f, 0.006f), Lib.M("door"), false);
                    Geo.Box(proxy, "PanelD", new Vector3(0, h * 0.28f, 0.03f), new Vector3(w * 0.62f, h * 0.34f, 0.006f), Lib.M("door"), false);
                    Geo.Cyl(proxy, "Knob", new Vector3(w * 0.5f - 0.09f, 1.0f, 0.03f), 0.028f, 0.028f, 0.05f, Lib.M("brass"), 12, Quaternion.Euler(90, 0, 0));
                    break;
            }
            Trigger(proxy, "MouthTrigger", new Vector3(0, h * 0.5f, 0.06f), new Vector3(w, h, 0.12f), IKind.Mouth, null, m);
            if (kind == FrameKind.Shutter)
            {
                var btn = Geo.Box(root, "Switch", new Vector3(r + 0.28f, 1.15f, th + 0.025f), new Vector3(0.1f, 0.16f, 0.05f), Lib.M("paint_white"), false);
                Geo.Box(btn.transform, "Up", new Vector3(0, 0.035f, 0.028f), new Vector3(0.05f, 0.035f, 0.01f), Lib.M("black"), false);
                Trigger(root, "SwitchTrigger", new Vector3(r + 0.28f, 1.15f, th + 0.06f), new Vector3(0.3f, 0.35f, 0.15f), IKind.Mouth, null, m);
            }
            // 擋路
            var bl = Geo.Box(root, "Blocker", new Vector3(0, h * 0.5f, 0.05f), new Vector3(w, h, 0.1f), trim, true);
            Object.Destroy(bl.GetComponent<MeshRenderer>());
            Object.Destroy(bl.GetComponent<MeshFilter>());
            m.blocker = bl.GetComponent<Collider>();
            KeepOut(root, new Vector3(0, 1f, 0.6f), new Vector3(w + 0.3f, 2f, 1.2f));
            SetRenderMask(root.gameObject, s.RenderMask);
            bool open = World.I != null && f != null && World.I.IsOpenLink(f) && (f.alwaysOpen || f.wantOpen);
            proxy.gameObject.SetActive(!open);
            m.blocker.enabled = !open;
        }

        public static Mouth MakeMouth(Space s)
        {
            var g = Geo.Node(s.transform, "MouthPose");
            s.mouthPose = g.transform;
            var m = g.AddComponent<Mouth>();
            m.room = s;
            s.mouth = m;
            m.leak = Geo.SpotLight(g.transform, new Vector3(0, 1.9f, 0.18f), new Vector3(0, -0.55f, 1f), Color.white, 0, 5.5f, 115, false);
            var la = Geo.Node(g.transform, "LeakAudio", new Vector3(0, 1.1f, 0.15f));
            m.leakAudio = la.AddComponent<AudioSource>();
            m.leakAudio.loop = true; m.leakAudio.spatialBlend = 1; m.leakAudio.minDistance = 1.2f; m.leakAudio.maxDistance = 16; m.leakAudio.playOnAwake = false; m.leakAudio.volume = 0; m.leakAudio.dopplerLevel = 0;
            return m;
        }

        // ---------------------------------------------------------------- 門牌
        public static Plate MakePlate(Space room, string label, string tex, Transform pocket)
        {
            var g = new GameObject("Plate_" + room.id);
            g.transform.SetParent(pocket, false);
            var p = g.AddComponent<Plate>();
            p.room = room; p.label = label;
            room.plate = p;
            var plaque = Geo.Node(g.transform, "Plaque", new Vector3(0, -0.0f, 0.012f)).transform;
            p.plaque = plaque;
            Geo.RBox(plaque, "Board", Vector3.zero, new Vector3(0.3f, 0.132f, 0.018f), 0.008f, Lib.M("lightwood"));
            p.faceMat = Lib.M(tex);
            Geo.Quad(plaque, "Face", new Vector3(0, 0, 0.0095f), new Vector2(0.292f, 0.126f), Vector3.forward, p.faceMat, false);
            // 麻繩與黃銅卡扣
            var tw = Geo.Node(g.transform, "Twine").transform;
            p.twine = tw.gameObject;
            var tm = Lib.M("twine");
            Geo.Box(tw, "L", new Vector3(-0.055f, 0.088f, 0.012f), new Vector3(0.004f, 0.13f, 0.004f), tm, false, 1, Quaternion.Euler(0, 0, -48));
            Geo.Box(tw, "R", new Vector3(0.055f, 0.088f, 0.012f), new Vector3(0.004f, 0.13f, 0.004f), tm, false, 1, Quaternion.Euler(0, 0, 48));
            Geo.Box(tw, "Clip", new Vector3(0, 0.068f, 0.02f), new Vector3(0.05f, 0.022f, 0.01f), Lib.M("brass"), false);
            return p;
        }
    }
}
