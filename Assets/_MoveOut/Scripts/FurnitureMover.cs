using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MoveOut
{
    /// <summary>
    /// 搬運板：沙發只能在停靠點之間推拉，只有膠帶圈能轉 90°。
    /// 過門用門框寬高檢查截面，同空間的邊用走道寬度；擋路的小物件先 BoxCast。
    /// 碰到不合尺寸就推到碰撞點停住、彈回，不會卡進牆。
    /// </summary>
    public class FurnitureMover : MonoBehaviour
    {
        public Player p;
        public Furniture f;
        readonly List<GameObject> arrows = new();
        GameObject warnRing;
        float cool;
        public int inputFrame = -1;
        AudioSource roll;
        bool releaseRequested;
        public bool Available => Story.I != null && Story.I.segment >= 2;
        public const string Waiting = "這件排在第二趟，先照搬運單搬小件";

        public struct Move
        {
            public Dock to;
            public float width, height, pinch;
            public Frame door;
            public string why;
            public bool blockedNoRoom;
        }

        public List<Move> Moves(Dock d)
        {
            var w = World.I;
            var list = new List<Move>();
            foreach (var e in d.edges) list.Add(new Move { to = e.to, width = e.width, height = e.height, pinch = e.pinch, why = e.why });
            if (d.frame != null)
            {
                var r = w.RoomBehind(d.frame);
                if (r != null && r.mouth && r.mouth.dock != null)
                    list.Add(new Move { to = r.mouth.dock, width = d.frame.width, height = d.frame.height, door = d.frame, pinch = 0.5f });
                else if (r != null)
                    list.Add(new Move { to = null, door = d.frame, blockedNoRoom = true, why = r.label + "太淺了，沙發推不進去" });
                else
                    list.Add(new Move { to = null, door = d.frame, blockedNoRoom = true, why = d.frame.label + "後面沒有接房間" });
            }
            if (d.mouthOf != null)
            {
                var fr = w.FrameOfMouth(d.mouthOf);
                if (fr != null && fr.kind != FrameKind.Box && fr.dock != null)
                    list.Add(new Move { to = fr.dock, width = fr.width, height = fr.height, door = fr, pinch = 0.5f });
            }
            return list;
        }

        public void Grab(Furniture fu)
        {
            if (!Available) { Hud.I?.Toast(Waiting); return; }
            if (fu.moving || p.held) return;
            releaseRequested = false;
            f = fu;
            p.grabbing = true;
            inputFrame = Time.frameCount;
            Sfx.At("dolly_turn", f.transform.position, 0.4f, 1.4f);
            ShowArrows();
            Story.I?.Notify("grab", f.id, null);
        }

        public void Release()
        {
            if (f != null && f.moving) { releaseRequested = true; return; }
            releaseRequested = false;
            p.grabbing = false;
            f = null;
            inputFrame = Time.frameCount;
            HideArrows();
        }

        void Update()
        {
            cool -= Time.deltaTime;
            if (!p.grabbing || f == null || p.frozen || Game.I.paused) return;
            if (Time.frameCount == inputFrame) return;
            if (InputX.interact) { Release(); return; }
            if (f.moving) return;
            if (releaseRequested) { Release(); return; }
            if (InputX.rotate) { TryTurn(); return; }
            if (InputX.secondary)
            {
                if (NextDock() is Dock next && TryMoveTo(next)) return;
                Hud.I?.Toast(Game.I.story.SofaInstruction());
                return;
            }
            var mv = InputX.move;
            if (mv.magnitude > 0.5f && cool <= 0)
            {
                var dir = Quaternion.Euler(0, p.yaw, 0) * new Vector3(mv.x, 0, mv.y);
                TryMove(dir.normalized);
            }
        }

        public bool TryMove(Vector3 dirWorld)
        {
            if (f == null || f.moving) return false;
            var d = f.dock;
            Move best = default;
            float bestDot = 0.55f;
            bool found = false;
            foreach (var m in Moves(d))
            {
                Vector3 dir;
                if (m.to != null && m.to.space.gameObject.activeInHierarchy) dir = m.to.World - d.World;
                else if (m.door != null) dir = DoorPoint(d, m.door) - d.World;
                else continue;
                dir.y = 0;
                float dot = Vector3.Dot(dir.normalized, dirWorld);
                if (dot > bestDot) { bestDot = dot; best = m; found = true; }
            }
            if (!found)
            {
                cool = 0.5f;
                Hud.I?.Toast("這個方向沒有停靠點");
                StartCoroutine(Bump(dirWorld, 0.08f, null));
                return false;
            }
            StartCoroutine(DoMove(best));
            return true;
        }

        public void TryTurn()
        {
            if (f != null && !f.moving) StartCoroutine(Turn());
        }

        public bool TryMoveTo(Dock target)
        {
            if (f == null || f.moving) return false;
            foreach (var m in Moves(f.dock))
                if (m.to == target || (target == null && m.blockedNoRoom))
                {
                    StartCoroutine(DoMove(m));
                    return true;
                }
            return false;
        }

        // An inactive host is parked far from the room. Use the doorway on this side.
        static Vector3 DoorPoint(Dock dock, Frame frame) =>
            dock.mouthOf != null ? dock.mouthOf.mouthPose.position : frame.pose.position;

        public bool Lengthwise => Mathf.Abs(Vector3.Dot(World.I.sofa.transform.right, World.I.sofa.space.transform.forward)) > 0.7f;

        public Dock NextDock()
        {
            var sofa = World.I.sofa;
            var dock = sofa.dock;
            var w = World.I;
            var shutter = w.F("S");
            switch (dock.space.id)
            {
                case "living":
                    if (dock.id == "sofa") return dock.space.Dock("center");
                    if (dock.id == "center") return dock.space.Dock("door");
                    return w.FrameOfMouth(dock.space) == shutter ? shutter.dock : null;
                case "empty":
                    if (dock.canTurn) return Lengthwise ? dock.space.Dock("door") : null;
                    return Lengthwise ? shutter.dock : dock.space.Dock("center");
                case "foyer":
                    if (dock.id == "shutter" && !Lengthwise)
                        return w.RoomBehind(shutter) == w.S("empty") ? w.S("empty").mouth.dock : null;
                    if (!Lengthwise) return dock.space.Dock("shutter");
                    if (dock.id == "shutter") return dock.space.Dock("mid");
                    if (dock.id == "mid") return dock.space.Dock("door");
                    return w.truck.Dock("bed");
                default: return null;
            }
        }

        float CrossWidth(Vector3 dir)
        {
            var longAxis = f.transform.right;
            float a = Mathf.Abs(Vector3.Dot(longAxis, dir));
            return a > 0.7f ? f.depth : f.length;
        }

        float AlongExtent(Vector3 dir)
        {
            var longAxis = f.transform.right;
            float a = Mathf.Abs(Vector3.Dot(longAxis, dir));
            return (a > 0.7f ? f.length : f.depth) * 0.5f;
        }

        IEnumerator DoMove(Move m)
        {
            f.moving = true;
            var w = World.I;
            cool = 0.3f;
            var from = f.dock.World;
            if (m.door != null)
            {
                if (m.blockedNoRoom || m.to == null)
                {
                    Hud.I?.Toast(m.why ?? (m.door.label + "後面沒有接房間"));
                    yield return Bump((DoorPoint(f.dock, m.door) - from).normalized, Vector3.Distance(from, DoorPoint(f.dock, m.door)) - AlongExtent(DoorPoint(f.dock, m.door) - from) - 0.03f, null);
                    yield break;
                }
                if (!m.door.furnitureOk)
                {
                    var dd = DoorPoint(f.dock, m.door) - from; dd.y = 0;
                    Hud.I?.Toast(m.door.furnitureNote ?? (m.door.label + "推不過去"));
                    Story.I?.Notify("bump", f.id, m.door.id);
                    yield return Bump(dd.normalized, dd.magnitude - AlongExtent(dd) - 0.03f, null);
                    yield break;
                }
                if (!m.door.alwaysOpen && !m.door.wantOpen)
                {
                    if (!w.Open(m.door, out var why)) { f.moving = false; Hud.I?.Toast(why); yield break; }
                    yield return new WaitForSeconds(0.45f);
                }
            }
            var to = m.to.World;
            var dir = to - from; dir.y = 0;
            float dist = dir.magnitude;
            dir /= Mathf.Max(dist, 1e-4f);
            float cross = CrossWidth(dir);
            if (cross > m.width - 0.03f || f.height > m.height)
            {
                float stopAt;
                if (m.door != null) stopAt = Vector3.Dot(DoorPoint(f.dock, m.door) - from, dir) - AlongExtent(dir) - 0.02f;
                else stopAt = dist * m.pinch - AlongExtent(dir) - 0.02f;
                string side = cross > f.depth + 0.01f ? "橫著" : "直著";
                string msg = m.door != null
                    ? f.label + side + "過不去：" + cross.ToString("0.0") + " m ＞ " + m.door.label + " " + m.width.ToString("0.0") + " m"
                    : (m.why ?? "走道太窄") + "：" + f.label + side + " " + cross.ToString("0.0") + " m ＞ " + m.width.ToString("0.0") + " m";
                Hud.I?.Toast(msg);
                yield return Bump(dir, stopAt, null);
                Story.I?.Notify("bump", f.id, m.door != null ? m.door.id : "pinch");
                yield break;
            }
            // 擋路的小東西
            f.col.enabled = false;
            var half = new Vector3(f.length * 0.5f, f.height * 0.5f, f.depth * 0.5f) * 0.92f;
            if (Physics.BoxCast(from + Vector3.up * (f.height * 0.5f + 0.05f), half, dir, out var hit, f.transform.rotation, dist, 1 << Geo.LayerItems, QueryTriggerInteraction.Ignore))
            {
                f.col.enabled = true;
                var it = hit.collider.GetComponentInParent<Item>();
                Hud.I?.Toast("有東西擋著：" + (it ? it.label : "雜物"));
                yield return Bump(dir, hit.distance - 0.02f, null);
                yield break;
            }
            f.col.enabled = true;

            Undo.Push("推" + f.label);
            HideArrows();
            f.col.enabled = false;
            // 玩家走到推的那一側
            float ext = AlongExtent(dir) + 0.5f;
            var behind = from - dir * ext;
            var front = from + dir * ext;
            Vector3? stand = Free(behind) ? behind : Free(front) ? front : (Vector3?)null;
            p.cc.enabled = false;
            var pStart = p.transform.position;
            Vector3 offset = Vector3.zero;
            if (stand.HasValue)
            {
                var target = new Vector3(stand.Value.x, from.y, stand.Value.z);
                for (float t = 0; t < 1; t += Time.deltaTime / 0.25f)
                {
                    p.transform.position = Vector3.Lerp(pStart, target, t * t * (3 - 2 * t));
                    yield return null;
                }
                p.transform.position = target;
                offset = target - from;
            }
            roll = Sfx.Loop(f.transform, "dolly_loop", 0.55f);
            float dur = Mathf.Max(0.6f, dist / 0.9f);
            var startPos = f.transform.position;
            var endPos = startPos + (to - from);
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                float e = t * t * (3 - 2 * t);
                f.transform.position = Vector3.Lerp(startPos, endPos, e);
                if (stand.HasValue) p.transform.position = f.transform.position - (startPos - from) + offset;
                if (roll) roll.pitch = 0.8f + 0.4f * Mathf.Sin(t * Mathf.PI);
                yield return null;
            }
            f.transform.position = endPos;
            if (stand.HasValue) p.transform.position = endPos - (startPos - from) + offset;
            if (roll) Destroy(roll);
            Sfx.At("dolly_bump", f.transform.position, 0.25f, 1.3f);
            f.dock = m.to;
            f.transform.SetParent(m.to.space.transform, true);
            RoomKit.SetRenderMask(f.gameObject, m.to.space.RenderMask);
            f.col.enabled = true;
            p.cc.enabled = true;
            f.moving = false;
            Physics.SyncTransforms();
            ShowArrows();
            Story.I?.Notify("sofa", m.to.space.id, m.to.id);
        }

        bool Free(Vector3 at)
        {
            return !Physics.CheckCapsule(at + Vector3.up * 0.35f, at + Vector3.up * 1.45f, 0.24f, (1 << Geo.LayerDefault) | (1 << Geo.LayerItems), QueryTriggerInteraction.Ignore);
        }

        IEnumerator Bump(Vector3 dir, float stopAt, string msg)
        {
            f.moving = true;
            HideArrows();
            World.I.bumps++;
            var start = f.transform.position;
            stopAt = Mathf.Max(0.04f, stopAt);
            var peak = start + dir * stopAt;
            float dur = Mathf.Max(0.18f, stopAt / 1.4f);
            var rollS = Sfx.Loop(f.transform, "dolly_loop", 0.4f);
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                f.transform.position = Vector3.Lerp(start, peak, t * t);
                yield return null;
            }
            if (rollS) Destroy(rollS);
            Sfx.At("dolly_bump", peak, 1f);
            p.Shake(0.9f);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.12f)
            {
                f.transform.position = peak + Random.insideUnitSphere * 0.015f * (1 - t);
                yield return null;
            }
            for (float t = 0; t < 1; t += Time.deltaTime / 0.45f)
            {
                f.transform.position = Vector3.Lerp(peak, start, t * (2 - t));
                yield return null;
            }
            f.transform.position = start;
            f.moving = false;
            cool = 0.25f;
            ShowArrows();
        }

        IEnumerator Turn()
        {
            var d = f.dock;
            float r = Mathf.Sqrt(f.length * f.length + f.depth * f.depth) * 0.5f;
            if (!d.canTurn)
            {
                Hud.I?.Toast("這裡沒有轉身空間——找地上有膠帶圈的空地");
                Sfx.Ui("ui_error", 0.6f);
                ShowWarnRing(d.World, r);
                Story.I?.Notify("noturn", d.id, null);
                yield break;
            }
            f.col.enabled = false;
            var blockers = Physics.OverlapSphere(d.World + Vector3.up * 0.4f, r, 1 << Geo.LayerItems, QueryTriggerInteraction.Ignore);
            f.col.enabled = true;
            if (blockers.Length > 0)
            {
                var it = blockers[0].GetComponentInParent<Item>();
                Hud.I?.Toast("膠帶圈裡有東西擋著：" + (it ? it.label : "雜物"));
                ShowWarnRing(d.World, r);
                yield break;
            }
            Undo.Push("轉" + f.label);
            f.moving = true;
            HideArrows();
            f.col.enabled = false;
            // 玩家退到圈外
            p.cc.enabled = false;
            var c = d.World;
            var away = p.transform.position - c; away.y = 0;
            if (away.sqrMagnitude < 0.01f) away = -p.transform.forward;
            var target = c + away.normalized * (r + 0.45f);
            target.y = p.transform.position.y;
            var ps = p.transform.position;
            if (Vector3.Distance(ps, c) < r + 0.4f)
                for (float t = 0; t < 1; t += Time.deltaTime / 0.3f)
                {
                    p.transform.position = Vector3.Lerp(ps, target, t);
                    yield return null;
                }
            Sfx.At("dolly_turn", c, 1f);
            var q0 = f.transform.rotation;
            var q1 = q0 * Quaternion.Euler(0, 90, 0);
            for (float t = 0; t < 1; t += Time.deltaTime / 1.1f)
            {
                f.transform.rotation = Quaternion.Slerp(q0, q1, t * t * (3 - 2 * t));
                yield return null;
            }
            f.transform.rotation = q1;
            f.turnedIn = true;
            f.turnedWhere = d.space.label;
            f.col.enabled = true;
            p.cc.enabled = true;
            f.moving = false;
            Physics.SyncTransforms();
            ShowArrows();
            Story.I?.Notify("turned", d.space.id, null);
        }

        void ShowWarnRing(Vector3 c, float r)
        {
            if (warnRing) Destroy(warnRing);
            warnRing = Geo.Node(null, "WarnRing", c + Vector3.up * 0.02f);
            Geo.Show(warnRing, Geo.RingMesh(r - 0.05f, r + 0.05f, 64), Lib.M("ring_red"), false);
            Destroy(warnRing, 1.8f);
        }

        void ShowArrows()
        {
            HideArrows();
            if (f == null || !p.grabbing) return;
            var d = f.dock;
            foreach (var m in Moves(d))
            {
                Vector3 target;
                if (m.to != null && m.to.space.gameObject.activeInHierarchy) target = m.to.World;
                else if (m.door != null) target = DoorPoint(d, m.door);
                else continue;
                var dir = target - d.World; dir.y = 0;
                if (dir.sqrMagnitude < 0.01f) continue;
                dir.Normalize();
                var pos = d.World + dir * (AlongExtent(dir) + 0.35f) + Vector3.up * 0.015f;
                var a = Geo.Node(null, "Arrow", pos, Quaternion.LookRotation(dir));
                var q = Geo.Node(a.transform, "q", Vector3.zero, Quaternion.LookRotation(Vector3.up, Vector3.forward));
                Geo.Show(q, Geo.QuadMesh(0.42f, 0.42f), Lib.M(m.blockedNoRoom ? "ring_red" : "arrow"), false);
                arrows.Add(a);
            }
            if (d.canTurn)
            {
                var ring = Geo.Node(null, "TurnHint", d.World + Vector3.up * 0.012f);
                float r = Mathf.Sqrt(f.length * f.length + f.depth * f.depth) * 0.5f;
                Geo.Show(ring, Geo.RingMesh(r - 0.03f, r + 0.03f, 64), Lib.M("arrow"), false);
                arrows.Add(ring);
            }
        }

        void HideArrows()
        {
            foreach (var a in arrows) if (a) Destroy(a);
            arrows.Clear();
        }
    }
}
