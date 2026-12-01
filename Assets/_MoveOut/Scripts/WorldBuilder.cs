using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static MoveOut.RoomKit;

namespace MoveOut
{
    /// <summary>
    /// 關卡配置（單位公尺）。沙發 2.0×0.86：
    /// 衣櫃有底座推不過、側門 0.8 太窄、只有搬運門 2.1 能橫著過；玄關走道 1.84 只能直著過；
    /// 只有空房中央有膠帶圈可以轉。所以必須把空房借到搬運門後面轉身。
    /// </summary>
    public static class WorldBuilder
    {
        static Space NewSpace(World w, string id, string label, int bit, Vector3 min, Vector3 max, Color light, float bright, string amb, string floorKind, Vector3 park)
        {
            var g = new GameObject("Space_" + id);
            g.transform.position = park;
            var s = g.AddComponent<Space>();
            s.id = id; s.label = label; s.layerBit = bit;
            s.interior = new Bounds((min + max) * 0.5f, max - min);
            s.lightColor = light; s.brightness = bright; s.amb = amb; s.floorKind = floorKind; s.parkPos = park;
            w.spaces[id] = s;
            return s;
        }

        static void Notice(Transform wall, string name, Vector3 center, Vector3 normal, float width)
        {
            var ink = Lib.Inst("notice");
            ink.mainTexture = Resources.Load<Texture2D>("Wayfinding/" + name);
            Geo.Quad(wall, "Notice_" + name, center, new Vector2(width, width * 470f / 768f), normal, ink);
        }

        static Dock AddDock(Space s, string id, Vector3 p, bool turn = false)
        {
            var d = new Dock { id = id, space = s, local = p, canTurn = turn };
            s.docks.Add(d);
            return d;
        }

        static void Link(Dock a, Dock b, float width = 99f, float pinch = 0.5f, string why = null)
        {
            a.edges.Add(new DockEdge { to = b, width = width, pinch = pinch, why = why });
            b.edges.Add(new DockEdge { to = a, width = width, pinch = 1 - pinch, why = why });
        }

        public static void Build(World w)
        {
            var pocket = new GameObject("PlatePocket").transform;
            w.pocket = pocket;
            var truck = Truck(w);
            var foyer = Foyer(w);
            var living = Living(w);
            var empty = Empty(w);
            var balcony = Balcony(w);
            w.truck = truck;

            var pl = MakePlate(living, "客廳", "plate_living", pocket);
            var pe = MakePlate(empty, "空房", "plate_empty", pocket);
            var pb = MakePlate(balcony, "陽台", "plate_balcony", pocket);
            var pf = MakePlate(foyer, "玄關", "plate_foyer", pocket);
            w.plates.AddRange(new[] { pl, pe, pb, pf });
            foreach (var p in w.plates) p.gameObject.SetActive(false);

            living.nativeFrame = w.F("D1");
            w.F("D1").nativeRoom = living;

            w.AttachPlate(pf, w.F("EXIT"));
            w.AttachPlate(pl, w.F("FC"));
            w.AttachPlate(pb, w.F("B"));
            w.AttachPlate(pe, w.F("D2"));
            FitMouth(foyer.mouth, w.F("EXIT"));
            FitMouth(living.mouth, w.F("FC"));
            FitMouth(balcony.mouth, w.F("B"));
            FitMouth(empty.mouth, w.F("D2"));

            foreach (var s in w.spaces.Values) ApplySpaceMasks(s);
            foreach (var p in w.plates) if (p.frame) SetRenderMask(p.gameObject, p.frame.space.RenderMask);
            foreach (var b in w.boxes) SetLightMask(b.glow, b.item.space.RenderMask);
            foreach (var it in w.items) if (it.lamp) SetLightMask(it.lamp, it.space.RenderMask);
        }

        // ================================================================ 貨車
        static Space Truck(World w)
        {
            var s = NewSpace(w, "truck", "貨車", 1, new Vector3(-1.1f, 0, 0), new Vector3(1.1f, 2.3f, 4.4f), new Color(0.92f, 0.95f, 1f), 0.6f, "amb_truck", "metal", new Vector3(300, 0, 0));
            var t = s.transform;
            var root = Geo.Node(t, "Shell").transform;
            var metal = Lib.M("metal");
            Geo.Box(root, "Floor", new Vector3(0, -0.05f, 2.2f), new Vector3(2.44f, 0.1f, 4.64f), Lib.M("truckfloor"), true, 1.0f);
            Geo.Box(root, "WallW", new Vector3(-1.16f, 1.15f, 2.2f), new Vector3(0.12f, 2.3f, 4.64f), metal, true, 1f);
            Geo.Box(root, "WallE", new Vector3(1.16f, 1.15f, 2.2f), new Vector3(0.12f, 2.3f, 4.64f), metal, true, 1f);
            Geo.Box(root, "WallN", new Vector3(0, 1.15f, 4.46f), new Vector3(2.44f, 2.3f, 0.12f), metal, true, 1f);
            var roof = Geo.Box(root, "Roof", new Vector3(0, 2.35f, 2.2f), new Vector3(2.44f, 0.1f, 4.64f), metal, true, 1f);
            s.ceiling.Add(roof.GetComponent<Renderer>());
            for (int i = 0; i < 3; i++)
            {
                var q = Geo.Quad(root, "Skylight", new Vector3(0, 2.295f, 1.0f + i * 1.2f), new Vector2(1.7f, 0.9f), Vector3.down, Lib.M("skylight"), false);
                s.ceiling.Add(q.GetComponent<Renderer>());
            }
            // 後方：公寓外牆＋門洞
            var fac = Lib.M("plaster_ext");
            Geo.Box(root, "FacadeL", new Vector3(-0.9f, 1.15f, -0.06f), new Vector3(0.7f, 2.3f, 0.12f), fac, true, 1.4f);
            Geo.Box(root, "FacadeR", new Vector3(0.9f, 1.15f, -0.06f), new Vector3(0.7f, 2.3f, 0.12f), fac, true, 1.4f);
            Geo.Box(root, "FacadeT", new Vector3(0, 2.2f, -0.06f), new Vector3(1.1f, 0.2f, 0.12f), fac, true, 1.4f);
            var steel = Lib.M("steel");
            Geo.Box(root, "PostL", new Vector3(-1.13f, 1.15f, 0.06f), new Vector3(0.08f, 2.3f, 0.12f), steel, true);
            Geo.Box(root, "PostR", new Vector3(1.13f, 1.15f, 0.06f), new Vector3(0.08f, 2.3f, 0.12f), steel, true);
            Geo.Box(root, "RollBox", new Vector3(0, 2.2f, 0.2f), new Vector3(2.2f, 0.2f, 0.24f), Lib.M("shutter"), false);
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 2; k++)
                    Geo.Box(root, "Rail", new Vector3(side * 1.09f, 0.45f + k * 0.8f, 2.2f), new Vector3(0.02f, 0.05f, 4.3f), steel, false);
            // 搬運板（棧板）與搬家毯
            var pallet = Geo.Node(t, "Pallet", new Vector3(0, 0, 3.95f)).transform;
            Geo.Box(pallet, "Top", new Vector3(0, 0.115f, 0), new Vector3(1.1f, 0.03f, 0.8f), Lib.M("lightwood"), true);
            for (int i = -1; i <= 1; i++) Geo.Box(pallet, "Skid", new Vector3(i * 0.48f, 0.05f, 0), new Vector3(0.1f, 0.1f, 0.8f), Lib.M("lightwood"), true);
            Geo.Box(pallet, "Label", new Vector3(0, 0.131f, -0.36f), new Vector3(0.5f, 0.004f, 0.05f), Lib.M("tape"), false);
            for (int i = 0; i < 3; i++)
                Geo.RBox(t, "Blanket", new Vector3(-0.72f, 0.04f + i * 0.08f, 3.0f), new Vector3(0.6f, 0.08f, 0.55f), 0.03f, Lib.M("blanket"), true, Quaternion.Euler(0, i * 7, 0));
            Geo.Box(t, "Strap", new Vector3(0.95f, 1.0f, 2.8f), new Vector3(0.02f, 1.4f, 0.06f), Lib.M("tape"), false);
            Notice(t, "cargo", new Vector3(0, 1.48f, 4.38f), Vector3.back, 1.35f);
            for (int side = -1; side <= 1; side += 2)
                Geo.Box(t, "LoadingBay", new Vector3(side * 0.93f, 0.012f, 2.68f), new Vector3(0.045f, 0.006f, 2.75f), Lib.M("tape"), false);
            // 後捲門（結尾才放下）
            var door = Geo.Node(t, "TruckDoor", new Vector3(0, 2.3f, 0.2f)).transform;
            Geo.Box(door, "Panel", new Vector3(0, -1.15f, 0), new Vector3(2.2f, 2.3f, 0.03f), Lib.M("shutter"), false, 0.6f);
            var anim = door.gameObject.AddComponent<DoorAnim>();
            anim.slide = door; anim.slideClosed = door.localPosition; anim.slideOpen = door.localPosition;
            anim.scaleClosed = Vector3.one; anim.scaleOpen = new Vector3(1, 0.02f, 1);
            anim.Set(1);
            Game.truckDoorAnim = anim;
            // 燈
            Geo.PointLight(t, new Vector3(0, 2.1f, 2.0f), new Color(0.9f, 0.94f, 1f), 1.4f, 7f, false);
            Geo.PointLight(t, new Vector3(0.8f, 1.9f, 3.9f), new Color(1f, 0.8f, 0.55f), 0.5f, 3f, false);
            // 出口
            var exit = MakeFrame(s, "EXIT", "貨車出口", FrameKind.Exit, 'S', 0f, 0f, 1.1f, 2.1f);
            exit.onlyRoom = "foyer";
            var bed = AddDock(s, "bed", new Vector3(0, 0, 2.45f));
            bed.frame = exit; bed.label = "車斗";
            exit.dock = bed;
            w.frames.Add(exit);
            return s;
        }

        // ================================================================ 玄關
        static Space Foyer(World w)
        {
            var s = NewSpace(w, "foyer", "玄關", 2, new Vector3(-1.15f, 0, 0), new Vector3(1.15f, 2.6f, 7.0f), new Color(1f, 0.84f, 0.66f), 0.45f, "amb_foyer", "wood", new Vector3(600, 0, 0));
            var t = s.transform;
            var m = MakeMouth(s);
            var ops = new List<Opening>
            {
                new() { side = 'W', center = 4.6f, width = 1.4f, sill = 0.22f, height = 1.95f },
                new() { side = 'E', center = 2.4f, width = 0.85f, height = 2.05f },
                new() { side = 'E', center = 5.6f, width = 0.8f, height = 2.05f },
                new() { side = 'N', center = 0f, width = 2.1f, height = 2.15f },
            };
            Shell(s, -1.15f, 1.15f, 0, 7.0f, 2.6f, "floor", "wall", ops, false);
            Geo.Box(t, "TileEntry", new Vector3(0, 0.003f, 0.6f), new Vector3(2.3f, 0.006f, 1.2f), Lib.M("tile"), true, 0.8f);
            var W = MakeFrame(s, "W", "衣櫃", FrameKind.Wardrobe, 'W', -1.15f, 4.6f, 1.4f, 1.95f, 0.22f);
            var S = MakeFrame(s, "S", "搬運門", FrameKind.Shutter, 'N', 7.0f, 0f, 2.1f, 2.15f);
            var D1 = MakeFrame(s, "D1", "原客廳門", FrameKind.Door, 'E', 1.15f, 2.4f, 0.85f, 2.05f);
            var D2 = MakeFrame(s, "D2", "側門", FrameKind.Door, 'E', 1.15f, 5.6f, 0.8f, 2.05f);
            Notice(t, "freight", new Vector3(1.135f, 1.55f, 6.49f), Vector3.left, 0.77f);
            BuildSeal(D1);
            w.frames.AddRange(new[] { W, S, D1, D2 });
            // 停靠點
            var door = AddDock(s, "door", new Vector3(0, 0, 1.45f));
            door.mouthOf = s; door.label = "玄關門口";
            m.dock = door;
            var mid = AddDock(s, "mid", new Vector3(0, 0, 3.6f));
            mid.label = "玄關";
            var sh = AddDock(s, "shutter", new Vector3(0, 0, 5.75f));
            sh.frame = S; sh.label = "搬運門前";
            S.dock = sh;
            Link(door, mid, 1.84f, 0.5f, "玄關走道太窄");
            Link(mid, sh, 1.84f, 0.78f, "玄關被鞋櫃和衣櫃夾窄了");
            // 家具
            Props.ShoeCabinet(t, new Vector3(0.96f, 0, 4.0f), 90, 1.8f);
            Props.CoatRack(t, new Vector3(0.88f, 0, 1.1f));
            Geo.Box(t, "Doormat", new Vector3(0, 0.01f, 0.45f), new Vector3(0.9f, 0.012f, 0.55f), Lib.M("blanket"), false);
            Geo.Cyl(t, "Umbrella", new Vector3(0.88f, 0, 1.6f), 0.1f, 0.1f, 0.45f, Lib.M("steel"), 14, null, true, true);
            var ic = Geo.Box(t, "Intercom", new Vector3(1.13f, 1.45f, 0.75f), new Vector3(0.04f, 0.22f, 0.15f), Lib.M("paint_white"), false);
            Geo.Box(ic.transform, "Screen", new Vector3(-0.021f, 0.04f, 0), new Vector3(0.004f, 0.08f, 0.1f), Lib.M("screen"), false);
            Geo.Box(t, "Switch", new Vector3(-1.14f, 1.2f, 0.6f), new Vector3(0.02f, 0.12f, 0.08f), Lib.M("paint_white"), false);
            for (int i = 0; i < 2; i++)
            {
                Geo.Cyl(t, "Lamp", new Vector3(0, 2.57f, 2.2f + i * 3.0f), 0.16f, 0.16f, 0.03f, Lib.M("bulb"), 20, null, true, false, false);
                Geo.PointLight(t, new Vector3(0, 2.1f, 2.2f + i * 3.0f), new Color(1f, 0.82f, 0.6f), 0.9f, 5.5f, false);
            }
            // 封存盒（房東留下的）
            for (int i = 0; i < 4; i++) Props.Archive(s, i + 1, new Vector3(-0.85f, 0, 1.45f + i * 0.58f), 90 + (i % 2) * 4);
            return s;
        }

        // ================================================================ 客廳
        static Space Living(World w)
        {
            var s = NewSpace(w, "living", "客廳", 3, new Vector3(-2.6f, 0, 0), new Vector3(2.6f, 2.7f, 5.6f), new Color(1f, 0.9f, 0.76f), 1.0f, "amb_living", "wood", Vector3.zero);
            var t = s.transform;
            var m = MakeMouth(s);
            var ops = new List<Opening>
            {
                new() { side = 'N', center = -1.3f, width = 1.45f, sill = 0.8f, height = 1.55f, window = true },
                new() { side = 'N', center = 1.3f, width = 1.45f, sill = 0.8f, height = 1.55f, window = true },
                new() { side = 'W', center = 1.7f, width = 0.85f, height = 2.05f },
                new() { side = 'E', center = 3.6f, width = 1.4f, height = 2.1f },
            };
            Shell(s, -2.6f, 2.6f, 0, 5.6f, 2.7f, "floor", "wall", ops, false);
            Window(s, 'N', 5.6f, -1.3f, 1.45f, 0.8f, 1.55f);
            Window(s, 'N', 5.6f, 1.3f, 1.45f, 0.8f, 1.55f);
            var FC = MakeFrame(s, "FC", "儲物間門", FrameKind.Door, 'W', -2.6f, 1.7f, 0.85f, 2.05f);
            var B = MakeFrame(s, "B", "陽台門", FrameKind.GlassDoor, 'E', 2.6f, 3.6f, 1.4f, 2.1f);
            w.frames.AddRange(new[] { FC, B });
            // 儲物間（沒接房間時）裡的拖把和水桶
            if (FC.backing)
            {
                var bk = FC.backing.transform;
                Geo.Cyl(bk, "Mop", new Vector3(-0.25f, 0, 0.18f), 0.012f, 0.012f, 1.3f, Lib.M("lightwood"), 6, Quaternion.Euler(0, 0, -8));
                Geo.Cyl(bk, "Bucket", new Vector3(0.18f, 0, 0.15f), 0.13f, 0.15f, 0.26f, Lib.M("alarm_red"), 16, null, true, true);
            }
            var door = AddDock(s, "door", new Vector3(0, 0, 1.45f)); door.mouthOf = s; door.label = "客廳門口";
            m.dock = door;
            var center = AddDock(s, "center", new Vector3(0, 0, 2.9f)); center.label = "客廳中間";
            var sofaD = AddDock(s, "sofa", new Vector3(0, 0, 4.85f)); sofaD.label = "窗邊";
            Link(door, center);
            Link(center, sofaD);
            Props.Sofa(s, sofaD);
            Props.SideTable(t, new Vector3(-1.45f, 0, 4.85f));
            Props.Lamp(s, new Vector3(-1.45f, 0.545f, 4.85f), 20);
            Props.BookBox(s, new Vector3(0.78f, 0, 1.12f), 14);
            Props.Bubble(t, new Vector3(1.4f, 0, 0.75f));
            Props.Stool(s, new Vector3(2.05f, 0, 1.85f), 10);
            Props.TvCabinet(t, new Vector3(-2.38f, 0, 3.7f), -90);
            Props.Photo(s, new Vector3(-2.36f, 0.51f, 3.25f), -90);
            Props.CoffeeTable(t, new Vector3(1.6f, 0, 2.95f), 90);
            Props.Rug(t, new Vector3(0, 0, 3.0f), new Vector2(2.7f, 1.9f));
            Props.Shelf(t, new Vector3(-2.42f, 0, 5.1f), -90, 6);
            Props.Carton(t, new Vector3(2.1f, 0, 5.05f), new Vector3(0.55f, 0.45f, 0.45f), 8);
            Props.Carton(t, new Vector3(2.08f, 0.45f, 5.07f), new Vector3(0.42f, 0.32f, 0.36f), -6);
            Props.Carton(t, new Vector3(1.45f, 0, 5.22f), new Vector3(0.45f, 0.4f, 0.4f), 20);
            Notice(t, "handover", new Vector3(-2.58f, 1.40f, 2.78f), Vector3.right, 0.78f);
            Props.WallClock(t, new Vector3(-2.585f, 2.0f, 3.7f), Vector3.right);
            // 光：北窗外的太陽（窗櫺影子落在地上）
            Game.RegisterSun(Geo.SpotLight(t, new Vector3(-0.8f, 4.6f, 9.2f), (new Vector3(0.3f, 0, 3.2f) - new Vector3(-0.8f, 4.6f, 9.2f)).normalized, new Color(1f, 0.86f, 0.68f), 22f, 16f, 62f, true, 30f));
            Geo.PointLight(t, new Vector3(0, 1.6f, 2.6f), new Color(1f, 0.9f, 0.78f), 1.0f, 7.5f, false);
            return s;
        }

        // ================================================================ 空房
        static Space Empty(World w)
        {
            var s = NewSpace(w, "empty", "空房", 4, new Vector3(-2.5f, 0, 0), new Vector3(2.5f, 2.7f, 5.0f), new Color(1f, 0.96f, 0.9f), 1.25f, "amb_empty", "wood", new Vector3(900, 0, 0));
            var t = s.transform;
            var m = MakeMouth(s);
            var ops = new List<Opening>
            {
                new() { side = 'N', center = 0f, width = 2.3f, sill = 0.75f, height = 1.6f, window = true },
                new() { side = 'W', center = 3.0f, width = 1.4f, sill = 0.85f, height = 1.5f, window = true },
            };
            Shell(s, -2.5f, 2.5f, 0, 5.0f, 2.7f, "floor", "wall", ops, false);
            Window(s, 'N', 5.0f, 0f, 2.3f, 0.75f, 1.6f, false);
            Window(s, 'W', -2.5f, 3.0f, 1.4f, 0.85f, 1.5f, false);
            var door = AddDock(s, "door", new Vector3(0, 0, 1.45f)); door.mouthOf = s; door.label = "空房門口";
            m.dock = door;
            var c = AddDock(s, "center", new Vector3(0, 0, 2.9f), true); c.label = "膠帶圈";
            Link(door, c);
            Geo.Quad(t, "TurnCircle", new Vector3(0, 0.004f, 2.9f), new Vector2(2.7f, 2.7f), Vector3.up, Lib.M("circle_tape"), false);
            // 家具留下的痕跡
            Geo.Quad(t, "BedMark", new Vector3(1.4f, 0.003f, 3.7f), new Vector2(1.5f, 2.0f), Vector3.up, Lib.M("faded_mark"), false);
            Geo.Quad(t, "DeskMark", new Vector3(-1.9f, 0.003f, 3.0f), new Vector2(0.6f, 1.2f), Vector3.up, Lib.M("faded_mark"), false);
            Geo.Quad(t, "FrameMark", new Vector3(2.488f, 1.55f, 2.4f), new Vector2(0.5f, 0.38f), Vector3.left, Lib.M("faded_mark"), false);
            Geo.Cyl(t, "Nail", new Vector3(2.5f, 1.78f, 2.4f), 0.004f, 0.004f, 0.02f, Lib.M("steel"), 6, Quaternion.Euler(0, 0, 90));
            Geo.Box(t, "Scuff", new Vector3(-0.6f, 0.002f, 4.4f), new Vector3(0.8f, 0.002f, 0.04f), Lib.M("black"), false, 1, Quaternion.Euler(0, 12, 0));
            Props.Alarm(s, new Vector3(2.05f, 0, 4.55f), 200);
            Game.RegisterSun(Geo.SpotLight(t, new Vector3(1.2f, 4.8f, 8.2f), (new Vector3(-0.4f, 0, 2.8f) - new Vector3(1.2f, 4.8f, 8.2f)).normalized, new Color(1f, 0.95f, 0.86f), 24f, 16f, 64f, true, 34f));
            Game.RegisterSun(Geo.SpotLight(t, new Vector3(-6f, 3.6f, 3.2f), (new Vector3(-0.5f, 0, 3.0f) - new Vector3(-6f, 3.6f, 3.2f)).normalized, new Color(1f, 0.93f, 0.82f), 9f, 12f, 40f, false));
            Geo.PointLight(t, new Vector3(0, 1.6f, 2.5f), new Color(1f, 0.95f, 0.9f), 1.1f, 7.5f, false);
            return s;
        }

        // ================================================================ 陽台
        static Space Balcony(World w)
        {
            var s = NewSpace(w, "balcony", "陽台", 5, new Vector3(-1.9f, 0, 0), new Vector3(1.9f, 2.55f, 1.9f), new Color(1f, 0.9f, 0.72f), 1.7f, "amb_balcony", "tile", new Vector3(1200, 0, 0));
            var t = s.transform;
            var m = MakeMouth(s);
            Shell(s, -1.9f, 1.9f, 0, 1.9f, 2.55f, "balcony_tile", "plaster_ext", new List<Opening>(), false, true, 0.8f, true);
            // 女兒牆＋欄杆
            var fac = Lib.M("plaster_ext");
            Geo.Box(t, "Parapet", new Vector3(0, 0.3f, 1.96f), new Vector3(3.8f + 2 * T, 0.6f, T), fac, true, 1.4f);
            Geo.Box(t, "Ledge", new Vector3(0, 0.615f, 1.96f), new Vector3(3.8f + 2 * T, 0.03f, 0.2f), Lib.M("concrete"), true);
            var steel = Lib.M("steel");
            Geo.Box(t, "TopRail", new Vector3(0, 1.1f, 1.96f), new Vector3(3.8f, 0.04f, 0.05f), steel, true);
            for (int i = 0; i < 19; i++) Geo.Box(t, "Bar", new Vector3(-1.8f + i * 0.2f, 0.86f, 1.96f), new Vector3(0.018f, 0.48f, 0.018f), steel, false);
            Geo.Box(t, "RailCol", new Vector3(0, 1.1f, 1.96f), new Vector3(3.8f, 0.5f, 0.1f), steel, true).GetComponent<MeshRenderer>().enabled = false;
            Geo.Box(t, "Pot1", new Vector3(-0.6f, 0.68f, 1.98f), new Vector3(0.14f, 0.1f, 0.12f), Lib.M("terracotta"), false);
            Geo.Box(t, "Pot2", new Vector3(-0.35f, 0.68f, 1.98f), new Vector3(0.12f, 0.09f, 0.11f), Lib.M("terracotta"), false);
            Geo.Quad(t, "Herb", new Vector3(-0.6f, 0.82f, 1.98f), new Vector2(0.22f, 0.2f), Vector3.back, Lib.M("leaf"), false);
            // 遠景
            var sky = Geo.Quad(t, "Skyline", new Vector3(0, 1.5f, 1.9f + 6f), new Vector2(18f, 9f), Vector3.back, Lib.M("skyline"), false);
            Geo.Quad(t, "Street", new Vector3(0, -9f, 1.9f + 3f), new Vector2(18f, 6f), Vector3.up, Lib.M("concrete"), false);
            var door = AddDock(s, "door", new Vector3(0, 0, 0.9f)); door.mouthOf = s; door.label = "陽台";
            m.dock = null;
            Props.FoldingChair(s, new Vector3(1.8f, 0, 0.55f), 90);
            Props.Plant(s, new Vector3(-1.45f, 0, 1.45f), 30);
            Props.LaundryRack(t, new Vector3(-0.15f, 0, 1.28f), 0);
            Props.AcUnit(t, new Vector3(1.72f, 0, 1.4f), 90);
            Props.WindChime(t, new Vector3(0.6f, 2.4f, 1.75f));
            Geo.SpotLight(t, new Vector3(2.0f, 7.5f, 6.8f), (new Vector3(-0.3f, 0, 0.8f) - new Vector3(2.0f, 7.5f, 6.8f)).normalized, new Color(1f, 0.86f, 0.64f), 30f, 18f, 42f, true, 26f);
            Geo.PointLight(t, new Vector3(0, 1.5f, 0.9f), new Color(0.9f, 0.93f, 1f), 1.4f, 5.5f, false);
            return s;
        }
    }
}
