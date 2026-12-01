using System.Collections.Generic;
using UnityEngine;

namespace MoveOut
{
    /// <summary>復原上一步：每次重要操作前存整個世界的快照（門牌、物件、沙發、玩家、封條）。劇情進度不倒退。</summary>
    public static class Undo
    {
        class ItemS { public Item it; public bool held; public string space; public Vector3 pos; public Quaternion rot; }

        class Snap
        {
            public string label;
            public readonly Dictionary<Plate, string> plates = new();
            public readonly List<ItemS> items = new();
            public string sofaDock;
            public Quaternion sofaRot;
            public bool sofaTurned;
            public string playerSpace;
            public Vector3 playerPos;
            public float playerYaw, playerPitch;
            public bool d1Sealed;
            public int selected;
        }

        static readonly List<Snap> stack = new();
        public static bool restoring;
        public static int Count => stack.Count;
        public static string Peek => stack.Count > 0 ? stack[stack.Count - 1].label : null;

        public static void Clear() => stack.Clear();

        public static void Push(string label)
        {
            if (restoring) return;
            var w = World.I;
            if (w == null || w.player == null) return;
            var s = new Snap { label = label };
            foreach (var p in w.plates) s.plates[p] = p.frame ? p.frame.id : null;
            foreach (var it in w.items)
            {
                var st = new ItemS { it = it, held = it.held };
                if (!it.held && it.space != null)
                {
                    st.space = it.space.id;
                    st.pos = it.transform.localPosition;
                    st.rot = it.transform.localRotation;
                    var fly = it.GetComponent<Fly>();
                    if (fly) Object.Destroy(fly);
                }
                s.items.Add(st);
            }
            if (w.sofa)
            {
                s.sofaDock = w.sofa.dock.space.id + "/" + w.sofa.dock.id;
                s.sofaRot = Quaternion.Inverse(w.sofa.dock.space.transform.rotation) * w.sofa.transform.rotation;
                s.sofaTurned = w.sofa.turnedIn;
            }
            s.playerSpace = w.cur.id;
            s.playerPos = w.cur.transform.InverseTransformPoint(w.player.transform.position);
            s.playerYaw = w.player.yaw - w.cur.transform.eulerAngles.y;
            s.playerPitch = w.player.pitch;
            var d1 = w.F("D1");
            s.d1Sealed = d1 != null && d1.sealedShut;
            s.selected = w.selected;
            stack.Add(s);
            if (stack.Count > 60) stack.RemoveAt(0);
        }

        public static bool Pop()
        {
            if (stack.Count == 0) return false;
            var w = World.I;
            if (w.sofa != null && w.sofa.moving) return false;
            var s = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            restoring = true;
            try
            {
                Game.I.mover.Release();
                Game.I.ClosePeek(true);
                w.CloseAllNow();
                foreach (var b in w.boxes) { b.wantOpen = false; b.open01 = 0; for (int i = 0; i < b.flaps.Length; i++) b.flaps[i].localRotation = Quaternion.identity; }
                // 封條
                var d1 = w.F("D1");
                if (d1 != null) RoomKit.SetSealed(d1, s.d1Sealed);
                // 門牌
                foreach (var p in w.plates) w.DetachPlate(p);
                foreach (var kv in s.plates)
                {
                    if (kv.Value == null) continue;
                    var f = w.F(kv.Value);
                    if (f != null) w.AttachPlate(kv.Key, f);
                }
                foreach (var f in w.frames) if (f.fadedMark) f.fadedMark.SetActive(f.plate == null && !f.sealedShut);
                foreach (var sp in w.spaces.Values)
                    if (sp.mouth)
                    {
                        var fr = w.FrameOfMouth(sp);
                        RoomKit.FitMouth(sp.mouth, fr != null && fr.kind != FrameKind.Box ? fr : null);
                        w.SetMouthOpen(sp.mouth, false);
                    }
                // 物件
                if (w.player.held) w.player.Release(w.player.held);
                foreach (var st in s.items)
                {
                    var fly = st.it.GetComponent<Fly>();
                    if (fly) Object.Destroy(fly);
                    if (st.held)
                    {
                        st.it.held = true;
                        st.it.space = null;
                        w.player.Hold(st.it, true);
                    }
                    else
                    {
                        var sp = w.S(st.space);
                        w.PutItem(st.it, sp, sp.transform.TransformPoint(st.pos), sp.transform.rotation * st.rot);
                    }
                }
                // 沙發
                if (w.sofa && s.sofaDock != null)
                {
                    var parts = s.sofaDock.Split('/');
                    var sp = w.S(parts[0]);
                    var d = sp.Dock(parts[1]);
                    w.sofa.dock = d;
                    w.sofa.transform.SetParent(sp.transform, false);
                    w.sofa.transform.localPosition = d.local;
                    w.sofa.transform.localRotation = s.sofaRot;
                    w.sofa.turnedIn = s.sofaTurned;
                    RoomKit.SetRenderMask(w.sofa.gameObject, sp.RenderMask);
                }
                // 玩家
                var ps = w.S(s.playerSpace);
                w.cur = ps;
                ps.gameObject.SetActive(true);
                w.player.SetPose(ps.transform.TransformPoint(s.playerPos), ps.transform.eulerAngles.y + s.playerYaw, s.playerPitch);
                w.selected = s.selected;
                w.Refresh();
                w.undoCount++;
                Sfx.Ui("ui_undo", 0.8f);
                Hud.I?.Toast("已復原：" + s.label);
                Story.I?.Notify("undo", s.label, null);
            }
            finally { restoring = false; }
            return true;
        }
    }
}
