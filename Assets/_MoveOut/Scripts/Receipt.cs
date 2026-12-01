using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MoveOut
{
    /// <summary>交屋點交單：每一行都從實際狀態算出來；左邊畫玩家最後的配置圖（房間重疊也照畫）。</summary>
    public static class Receipt
    {
        public class MapRect
        {
            public string label, note;
            public Vector2 center, size;
            public float angle;
            public Color color;
            public bool packed;
        }

        public class MapMark { public string label; public Vector2 pos; }

        public class Data
        {
            public string body, sign;
            public readonly List<MapRect> rects = new();
            public readonly List<MapMark> marks = new();
            public readonly List<(string label, Color c)> boxes = new();
            public string pocketNote;
        }

        static readonly string[] Num = { "零", "一", "兩", "三", "四", "五", "六" };

        static string Where(Frame f)
        {
            switch (f.id)
            {
                case "W": return "衣櫃深處";
                case "S": return "搬運門後面";
                case "D2": return "側門後面";
                case "D1": return "原客廳門後面";
                case "FC": return "儲物間裡";
                case "B": return "陽台門外";
                case "EXIT": return "貨車出口";
            }
            return f.label + "後面";
        }

        public static Color RoomColor(string id)
        {
            switch (id)
            {
                case "truck": return new Color(0.62f, 0.66f, 0.72f);
                case "foyer": return new Color(0.85f, 0.7f, 0.5f);
                case "living": return new Color(0.98f, 0.62f, 0.3f);
                case "empty": return new Color(0.55f, 0.75f, 0.95f);
                case "balcony": return new Color(0.7f, 0.9f, 0.45f);
            }
            return Color.white;
        }

        public static Data Build(World w)
        {
            var d = new Data();
            var sb = new StringBuilder();
            sb.Append("退租地址：長巷路 21 號 3F-2\n");
            sb.Append("點交日期：" + DateTime.Now.ToString("yyyy/MM/dd HH:mm") + "\n");
            sb.Append("────────────────────\n");
            // 已搬運
            var moved = new List<string>();
            if (w.sofa != null && w.sofa.dock.space == w.truck) moved.Add("沙發");
            foreach (var id in new[] { "lamp", "books", "stool", "chair", "plant", "photo", "alarm" })
            {
                var it = w.It(id);
                if (it != null && !it.held && it.space != null && w.IsDelivered(it.space)) moved.Add(it.label);
            }
            var rooms = w.spaces.Values.Where(s => s.IsRoom).ToList();
            var deliveredRooms = rooms.Where(s => w.IsDelivered(s)).ToList();
            if (deliveredRooms.Count > 0) moved.Add(Num[Mathf.Min(deliveredRooms.Count, Num.Length - 1)] + "個房間");
            sb.Append("已搬運：" + string.Join("、", moved) + "\n");
            // 原地址剩餘
            var left = new List<string>();
            bool foyerGone = w.IsDelivered(w.S("foyer"));
            left.Add(foyerGone ? "一面牆" : "玄關一間");
            foreach (var r in rooms.Where(s => !w.IsDelivered(s) && s.id != "foyer"))
                left.Add(r.plate.frame == null ? r.label + "（門牌在你口袋裡）" : r.label);
            sb.Append("原地址剩餘：" + string.Join("、", left) + "\n");
            sb.Append("────────────────────\n附註：\n");
            // 附註
            var notes = new List<string>();
            foreach (var r in rooms)
            {
                if (r.id == "foyer") continue;
                var f = r.plate.frame;
                if (f == null) continue;
                if (f.kind == FrameKind.Box) { notes.Add(r.label + "收在 " + f.box.number + " 號封存盒"); continue; }
                bool viaFoyer = w.IsInside(f.space, w.S("foyer")) && foyerGone;
                string host = f.space.id == "foyer" ? "" : f.space.label + "的";
                notes.Add(r.label + "目前位於" + host + Where(f) + (viaFoyer ? "（已隨玄關封箱）" : ""));
            }
            var alarm = w.It("alarm");
            if (alarm != null)
            {
                string where;
                if (alarm.held) where = "你手上";
                else if (alarm.space == w.truck) where = "貨車車斗";
                else if (w.IsDelivered(alarm.space)) where = alarm.space.label + "（隨箱上車）";
                else where = alarm.space.label + "（沒帶走）";
                notes.Add("鬧鐘仍在響，位置：" + where);
            }
            if (w.sofa != null && w.sofa.turnedIn) notes.Add("沙發在" + w.sofa.turnedWhere + "轉過身");
            if (w.hangHistory.TryGetValue("living", out var lh) && lh.Count >= 2) notes.Add("客廳搬家 " + lh.Count + " 次：" + string.Join("→", lh.Take(5)) + (lh.Count > 5 ? "→…" : ""));
            var plant = w.It("plant");
            if (plant != null && !w.IsDelivered(plant.space)) notes.Add("盆栽留在" + (plant.space ? plant.space.label : "原處"));
            if (w.bumps >= 4) notes.Add("沙發撞門 " + w.bumps + " 次，門框無損");
            if (w.undoCount > 0) notes.Add("反悔 " + w.undoCount + " 次（搬家很正常）");
            foreach (var n in notes.Take(7)) sb.Append("・" + n + "\n");
            sb.Append("────────────────────\n");
            float t = Time.time - w.startTime;
            sb.Append("搬家用時：" + Mathf.FloorToInt(t / 60) + " 分 " + Mathf.FloorToInt(t % 60).ToString("00") + " 秒　　換牌 " + w.plateMoves + " 次\n");
            d.body = sb.ToString();
            d.sign = "房東簽收：＿＿＿＿＿（未到場）\n搬家公司：小周　✓";
            Debug.Log("MO_RECEIPT\n" + d.body);
            Layout(w, d);
            return d;
        }

        static Matrix4x4 RT(Transform t) => Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
        static Matrix4x4 Rel(Space s, Transform t) => RT(s.transform).inverse * RT(t);

        static void Layout(World w, Data d)
        {
            var mats = new Dictionary<Space, Matrix4x4>();
            mats[w.truck] = Matrix4x4.identity;
            var foyer = w.S("foyer");
            var exit = w.F("EXIT");
            mats[foyer] = Rel(w.truck, exit.pose) * Rel(foyer, foyer.mouthPose).inverse;
            var q = new Queue<Space>();
            q.Enqueue(foyer);
            while (q.Count > 0)
            {
                var s = q.Dequeue();
                foreach (var f in s.frames)
                {
                    if (f.kind == FrameKind.Exit) continue;
                    var r = w.RoomBehind(f);
                    if (r == null || r == s || mats.ContainsKey(r)) continue;
                    mats[r] = mats[s] * Rel(s, f.pose) * Rel(r, r.mouthPose).inverse;
                    q.Enqueue(r);
                    var fp = mats[s].MultiplyPoint3x4(Rel(s, f.pose).GetPosition());
                    d.marks.Add(new MapMark { label = f.label, pos = Flat(fp) });
                }
            }
            foreach (var kv in mats)
            {
                var s = kv.Key;
                var m = kv.Value;
                var b = s.interior;
                // 俯視、轉 180°（貨車在下、公寓在上，左右不鏡像）
                var p0 = Flat(m.MultiplyPoint3x4(new Vector3(b.min.x, 0, b.min.z)));
                var p1 = Flat(m.MultiplyPoint3x4(new Vector3(b.max.x, 0, b.min.z)));
                var p2 = Flat(m.MultiplyPoint3x4(new Vector3(b.min.x, 0, b.max.z)));
                var ux = p1 - p0;
                d.rects.Add(new MapRect
                {
                    label = s.label,
                    center = p0 + (p1 - p0) * 0.5f + (p2 - p0) * 0.5f,
                    size = new Vector2(ux.magnitude, (p2 - p0).magnitude),
                    angle = Mathf.Atan2(ux.y, ux.x) * Mathf.Rad2Deg,
                    color = RoomColor(s.id),
                    packed = s != w.truck && w.IsDelivered(s),
                });
            }
            foreach (var b in w.boxes)
                if (b.Packed != null && b.item.space == w.truck) d.boxes.Add((b.Packed.label, RoomColor(b.Packed.id)));
            var pocket = w.Pocket.Select(p => p.label).ToList();
            if (pocket.Count > 0) d.pocketNote = "口袋裡還有：" + string.Join("、", pocket);
        }

        static Vector2 Flat(Vector3 p) => new Vector2(-p.x, -p.z);

        public static void DrawMap(Hud hud, RectTransform area, Data d)
        {
            if (d.rects.Count == 0) return;
            float minX = 1e9f, maxX = -1e9f, minY = 1e9f, maxY = -1e9f;
            foreach (var r in d.rects)
            {
                var rot = Quaternion.Euler(0, 0, r.angle);
                for (int k = 0; k < 4; k++)
                {
                    var corner = new Vector2((k & 1) == 0 ? -0.5f : 0.5f, (k & 2) == 0 ? -0.5f : 0.5f);
                    var p = r.center + (Vector2)(rot * Vector2.Scale(corner, r.size));
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                }
            }
            var span = new Vector2(maxX - minX, maxY - minY);
            var avail = area.sizeDelta - new Vector2(60, 90);
            float k2 = Mathf.Min(avail.x / Mathf.Max(span.x, 1), avail.y / Mathf.Max(span.y, 1));
            var mid = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            foreach (var r in d.rects.OrderBy(r => r.label == "貨車" ? 0 : 1))
            {
                var img = Hud.Img(area, "R_" + r.label, new Color(r.color.r, r.color.g, r.color.b, r.packed ? 0.22f : 0.32f));
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = (r.center - mid) * k2 + new Vector2(0, 20);
                rt.sizeDelta = r.size * k2;
                rt.localRotation = Quaternion.Euler(0, 0, r.angle);
                var ol = img.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(r.color.r, r.color.g, r.color.b, 0.95f);
                ol.effectDistance = new Vector2(2.5f, 2.5f);
                bool truck = r.label == "貨車";
                var t = hud.MapLabel(area, r.label + (r.packed && !truck ? "\n<size=18>（已封箱）</size>" : ""), 30, new Color(1, 0.97f, 0.9f));
                t.rectTransform.anchoredPosition = rt.anchoredPosition + (truck ? new Vector2(0, Mathf.Max(rt.sizeDelta.x, rt.sizeDelta.y) * 0.36f) : Vector2.zero);
                t.rectTransform.sizeDelta = new Vector2(200, 80);
            }
            foreach (var m in d.marks)
            {
                var t = hud.MapLabel(area, "→" + m.label, 18, new Color(1, 1, 1, 0.65f));
                t.rectTransform.anchoredPosition = (m.pos - mid) * k2 + new Vector2(0, 20);
                t.rectTransform.sizeDelta = new Vector2(160, 30);
            }
            // 車斗裡的箱子
            var truckRect = d.rects.FirstOrDefault(r => r.label == "貨車");
            if (truckRect != null)
            {
                var basePos = (truckRect.center - mid) * k2 + new Vector2(0, 20);
                for (int i = 0; i < d.boxes.Count; i++)
                {
                    var (label, c) = d.boxes[i];
                    var b = Hud.Img(area, "Box", new Color(0.72f, 0.55f, 0.36f, 0.95f));
                    b.rectTransform.anchorMin = b.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    b.rectTransform.anchoredPosition = basePos + new Vector2((i % 2 - 0.5f) * 70, -20 - (i / 2) * 56);
                    b.rectTransform.sizeDelta = new Vector2(62, 46);
                    var t = hud.MapLabel(b.transform, label, 18, new Color(0.15f, 0.1f, 0.05f));
                    t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                    t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
                }
            }
            if (d.pocketNote != null)
            {
                var t = hud.MapLabel(area, d.pocketNote, 24, new Color(1, 0.85f, 0.6f));
                t.rectTransform.anchoredPosition = new Vector2(0, -area.sizeDelta.y * 0.5f + 20);
                t.rectTransform.sizeDelta = new Vector2(700, 40);
            }
        }
    }
}
