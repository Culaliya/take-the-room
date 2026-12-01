using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MoveOut
{
    /// <summary>
    /// 門牌拓撲與空間啟用。
    /// 規則：掛牌的門框 → 牌上那間房；房間的門口 → 掛著它門牌的門框。
    /// 開門時把門後的空間實體搬到門框外側（房間都是凸盒、門框都在外牆，不會穿插）；
    /// 門關上以後，玩家所在以外的空間全部停用。自我迴圈用 MirrorRoom 即時鏡像。
    /// </summary>
    public class World : MonoBehaviour
    {
        public static World I;

        public readonly Dictionary<string, Space> spaces = new();
        public readonly List<Frame> frames = new();
        public readonly List<Plate> plates = new();
        public readonly List<Item> items = new();
        public readonly List<ArchiveBox> boxes = new();
        public Furniture sofa;
        public Space truck;
        public Player player;
        public Space cur;
        public Frame openFrame;
        public Transform pocket;
        public int selected;
        public HashSet<Space> active = new();

        // 統計（點交單用）
        public int plateMoves, undoCount, bumps;
        public readonly Dictionary<string, List<string>> hangHistory = new();
        public float startTime;

        readonly List<MirrorRoom> mirrors = new();
        AudioSource ambA, ambB;
        float ambBlend = 1f;
        Space ambSpace;

        public Space S(string id) => spaces.TryGetValue(id, out var s) ? s : null;
        public Item It(string id) => items.FirstOrDefault(i => i.id == id);
        public Frame F(string id) => frames.FirstOrDefault(f => f.id == id);
        public Plate P(string roomId) => plates.FirstOrDefault(p => p.room.id == roomId);

        void Awake() { I = this; }

        // ---------------------------------------------------------------- 拓撲
        public Space RoomBehind(Frame f)
        {
            if (f == null || f.kind == FrameKind.Box) return null;
            if (f.plate != null) return f.plate.room;
            if (f.nativeRoom != null && !f.sealedShut && f.nativeRoom.plate.frame == null) return f.nativeRoom;
            return null;
        }

        /// <summary>房間的門口接到哪個門框（可能是封存盒）。</summary>
        public Frame FrameOfMouth(Space r)
        {
            if (r == null || r.mouth == null) return null;
            if (r.plate.frame != null) return r.plate.frame;
            var n = r.nativeFrame;
            if (n != null && !n.sealedShut && n.plate == null) return n;
            return null;
        }

        public bool IsOpenLink(Frame f) => f != null && f.kind != FrameKind.Box && (f.alwaysOpen || f == openFrame);

        /// <summary>這個空間現在被收在哪裡（往上找到根）：回傳路徑，例如 陽台 → 客廳 → 玄關 → 貨車。</summary>
        public List<(Space space, Frame via)> Chain(Space s)
        {
            var list = new List<(Space, Frame)>();
            var guard = 0;
            while (s != null && guard++ < 10)
            {
                var f = FrameOfMouth(s);
                list.Add((s, f));
                if (f == null) break;
                s = f.kind == FrameKind.Box ? f.box.item.space : f.space;
            }
            return list;
        }

        /// <summary>a 是否在 r 裡面（含 r 本身）：沿著掛牌關係往上找。</summary>
        public bool IsInside(Space a, Space r)
        {
            foreach (var (s, _) in Chain(a)) if (s == r) return true;
            return false;
        }

        /// <summary>真的上車了：本身就在貨車，或沿著掛牌關係經過封存盒、最後到貨車。接在出口上的玄關不算。</summary>
        public bool IsDelivered(Space s)
        {
            if (s == null) return false;
            if (s == truck) return true;
            var ch = Chain(s);
            return ch.Any(c => c.space == truck) && ch.Any(c => c.via != null && c.via.kind == FrameKind.Box);
        }

        // ---------------------------------------------------------------- 擺放與啟用
        public void Refresh()
        {
            var placed = new HashSet<Space> { cur };
            var q = new Queue<Space>();
            q.Enqueue(cur);
            (Frame f, Space r) loop = (null, null);
            while (q.Count > 0)
            {
                var s = q.Dequeue();
                foreach (var f in s.frames)
                {
                    if (!IsOpenLink(f)) continue;
                    var r = RoomBehind(f);
                    if (r == null) continue;
                    if (r == s) { loop = (f, r); continue; }
                    if (placed.Add(r)) { PlaceRoomBehind(r, f); q.Enqueue(r); }
                }
                if (s.mouth != null)
                {
                    var f = FrameOfMouth(s);
                    if (f != null && IsOpenLink(f))
                    {
                        var a = f.space;
                        if (a == s) loop = (f, s);
                        else if (placed.Add(a)) { PlaceFrameSpace(a, f, s); q.Enqueue(a); }
                    }
                }
            }
            foreach (var sp in spaces.Values)
            {
                bool on = placed.Contains(sp);
                if (!on && sp.gameObject.activeSelf) sp.transform.position = sp.parkPos;
                if (sp.gameObject.activeSelf != on) sp.gameObject.SetActive(on);
            }
            active = placed;
            // 永遠開著的門框（貨車出口）：沒接房間就是一面牆
            foreach (var f in frames)
            {
                if (!f.alwaysOpen) continue;
                var r = RoomBehind(f);
                if (f.backing) f.backing.SetActive(r == null);
                if (f.blocker) f.blocker.enabled = r == null;
                if (r != null && r.mouth) SetMouthOpen(r.mouth, true);
            }
            UpdateMirrors(loop.f, loop.r);
            Physics.SyncTransforms();
        }

        static Matrix4x4 RT(Transform t) => Matrix4x4.TRS(t.position, t.rotation, Vector3.one);

        public static Matrix4x4 RoomBehindMatrix(Space r, Frame f)
        {
            var mouthRel = RT(r.transform).inverse * RT(r.mouthPose);
            return RT(f.pose) * mouthRel.inverse;
        }

        public static Matrix4x4 FrameSpaceMatrix(Space a, Frame f, Space r)
        {
            var fRel = RT(a.transform).inverse * RT(f.pose);
            return RT(r.mouthPose) * fRel.inverse;
        }

        static void Apply(Transform t, Matrix4x4 m)
        {
            t.SetPositionAndRotation(m.GetPosition(), m.rotation);
        }

        void PlaceRoomBehind(Space r, Frame f) => Apply(r.transform, RoomBehindMatrix(r, f));
        void PlaceFrameSpace(Space a, Frame f, Space r) => Apply(a.transform, FrameSpaceMatrix(a, f, r));

        void UpdateMirrors(Frame f, Space r)
        {
            bool need = f != null && r != null;
            if (!need)
            {
                foreach (var m in mirrors) if (m) Destroy(m.gameObject);
                mirrors.Clear();
                return;
            }
            if (mirrors.Count == 2 && mirrors[0].src == r) { foreach (var m in mirrors) m.Reposition(); return; }
            foreach (var m in mirrors) if (m) Destroy(m.gameObject);
            mirrors.Clear();
            mirrors.Add(MirrorRoom.Create(r, f, true));
            mirrors.Add(MirrorRoom.Create(r, f, false));
        }

        // ---------------------------------------------------------------- 每幀
        void Update()
        {
            if (player == null || cur == null) return;
            TrackPlayer();
            AnimateDoors();
            if (Application.platform == RuntimePlatform.WebGLPlayer && Game.I.onTitle) return;
            UpdateLeaks();
            UpdateAmbience();
        }

        void TrackPlayer()
        {
            var p = player.Center;
            if (cur.Contains(p)) return;
            foreach (var s in active)
                if (s != cur && s.Contains(p))
                {
                    var old = cur;
                    cur = s;
                    Story.I?.Notify("space", s.id, old.id);
                    return;
                }
            foreach (var m in mirrors)
                if (m && m.Contains(p))
                {
                    m.Teleport(player);
                    Story.I?.Notify("loop", m.src.id, null);
                    return;
                }
        }

        void AnimateDoors()
        {
            foreach (var f in frames)
            {
                if (f.kind == FrameKind.Box || f.alwaysOpen) continue;
                float target = f.wantOpen ? 1 : 0;
                if (Mathf.Approximately(f.open01, target)) continue;
                float sp = f.door ? f.door.speed : 1.8f;
                f.open01 = Mathf.MoveTowards(f.open01, target, Time.deltaTime * sp);
                if (f.door) f.door.Set(f.open01);
                bool passable = f.wantOpen && f.open01 > 0.35f;
                if (f.blocker) f.blocker.enabled = !passable;
                var r = RoomBehind(f);
                if (r != null && r.mouth && r.mouth.blocker && f == openFrame) r.mouth.blocker.enabled = !passable;
                if (!f.wantOpen && f.open01 <= 0f && openFrame == f)
                {
                    openFrame = null;
                    if (r != null && r.mouth) SetMouthOpen(r.mouth, false);
                    if (f.backing) f.backing.SetActive(false);
                    Refresh();
                    Story.I?.Notify("closed", f.id, null);
                }
            }
            foreach (var b in boxes)
            {
                float target = b.wantOpen ? 1 : 0;
                if (Mathf.Approximately(b.open01, target)) continue;
                b.open01 = Mathf.MoveTowards(b.open01, target, Time.deltaTime * 2.2f);
                float e = b.open01 * b.open01 * (3 - 2 * b.open01);
                for (int i = 0; i < b.flaps.Length; i++) b.flaps[i].localRotation = Quaternion.Euler(b.flapAngles[i] * e, 0, 0);
                b.tapeStrip.SetActive(b.Packed != null && b.open01 < 0.05f);
            }
        }

        public void SetMouthOpen(Mouth m, bool open)
        {
            if (m.proxyRoot) m.proxyRoot.gameObject.SetActive(!open);
            if (m.blocker) m.blocker.enabled = !open;
        }

        // ---------------------------------------------------------------- 門
        public bool DoorwayBusy(Frame f)
        {
            if (sofa != null && sofa.moving) return true;
            if (NearDoorway(f.pose, f.width, player.Center)) return true;
            var r = RoomBehind(f);
            if (r != null && r.mouth && r == f.space && NearDoorway(r.mouthPose, f.width, player.Center)) return true;
            return false;
        }

        static bool NearDoorway(Transform pose, float w, Vector3 p)
        {
            var l = pose.InverseTransformPoint(p);
            return Mathf.Abs(l.x) < w * 0.5f + 0.3f && l.z > -0.55f && l.z < 0.55f && l.y > -0.5f && l.y < 2.5f;
        }

        public bool Open(Frame f, out string why)
        {
            why = null;
            if (f.alwaysOpen) return true;
            if (f.sealedShut)
            {
                why = f.id == "D1" ? "原房門已經收回了，打不開" : "這扇門封起來了";
                Sfx.At("door_locked", f.WorldCenter);
                return false;
            }
            if (f.wantOpen) return true;
            if (openFrame != null && openFrame != f)
            {
                if (DoorwayBusy(openFrame))
                {
                    why = "另一扇「" + openFrame.label + "」還開著，門口有東西";
                    return false;
                }
                // 前一扇門先關（立刻生效，連帶停用它後面的空間）
                var prev = openFrame;
                prev.wantOpen = false;
                prev.open01 = 0;
                if (prev.door) prev.door.Set(0);
                if (prev.blocker) prev.blocker.enabled = true;
                var pr = RoomBehind(prev);
                if (pr != null && pr.mouth) SetMouthOpen(pr.mouth, false);
                if (prev.backing) prev.backing.SetActive(false);
                Sfx.At(prev.closeSfx, prev.WorldCenter, 0.7f);
                openFrame = null;
                Refresh();
            }
            openFrame = f;
            f.wantOpen = true;
            var r = RoomBehind(f);
            if (r == null && f.backing) f.backing.SetActive(true);
            if (r != null && r.mouth)
            {
                RoomKit.FitMouth(r.mouth, f);
                SetMouthOpen(r.mouth, true);
            }
            Refresh();
            Sfx.At(f.openSfx, f.WorldCenter);
            Story.I?.Notify("opened", f.id, r != null ? r.id : null);
            return true;
        }

        public bool Close(Frame f, out string why)
        {
            why = null;
            if (f.alwaysOpen || !f.wantOpen) return true;
            if (DoorwayBusy(f)) { why = "門口有人／有東西，關不上"; return false; }
            f.wantOpen = false;
            Sfx.At(f.closeSfx, f.WorldCenter);
            return true;
        }

        /// <summary>從房間裡面開門口：等於開它接著的那個門框。</summary>
        public bool OpenMouth(Space r, out string why)
        {
            why = null;
            var f = FrameOfMouth(r);
            if (f == null)
            {
                why = "門後面沒有接任何地方";
                Sfx.At("door_locked", r.mouthPose.position + Vector3.up);
                return false;
            }
            if (f.kind == FrameKind.Box) { why = "這間房被收在箱子裡"; return false; }
            return Open(f, out why);
        }

        public void CloseAllNow()
        {
            if (openFrame == null) return;
            var f = openFrame;
            f.wantOpen = false; f.open01 = 0;
            if (f.door) f.door.Set(0);
            if (f.blocker) f.blocker.enabled = true;
            var r = RoomBehind(f);
            if (r != null && r.mouth) SetMouthOpen(r.mouth, false);
            if (f.backing) f.backing.SetActive(false);
            openFrame = null;
        }

        // ---------------------------------------------------------------- 門牌
        public List<Plate> Pocket => plates.Where(p => p.frame == null).ToList();

        public Plate SelectedPlate
        {
            get
            {
                var pk = Pocket;
                if (pk.Count == 0) return null;
                selected = Mathf.Clamp(selected, 0, pk.Count - 1);
                return pk[selected];
            }
        }

        public void CyclePlate()
        {
            var n = Pocket.Count;
            if (n <= 1) return;
            selected = (selected + 1) % n;
            Sfx.Ui("ui_tick");
        }

        public bool CanTake(Frame f, out string why)
        {
            why = null;
            if (f.plate == null) { why = "這裡沒有門牌"; return false; }
            if (player.held != null) { why = "要空手才拆得下來（先放下" + player.held.label + "）"; return false; }
            if (f.kind != FrameKind.Box && (f.wantOpen || f.open01 > 0.001f)) { why = "門開著拆不下來，先把門關上"; return false; }
            if (f.kind == FrameKind.Exit && Story.I != null && !Story.I.FoyerUnlocked) { why = "東西還沒搬完，玄關先別拆"; return false; }
            if (player.grabbing) { why = "先放開搬運板"; return false; }
            return true;
        }

        public bool TakePlate(Frame f, out string why)
        {
            if (!CanTake(f, out why)) return false;
            Undo.Push("拆下門牌「" + f.plate.label + "」");
            var p = f.plate;
            DetachPlate(p);
            selected = Pocket.IndexOf(p);
            plateMoves++;
            Sfx.At(f.kind == FrameKind.Box ? "tape_peel" : "plate_unclip", f.plateAnchor.position);
            if (f.kind == FrameKind.Box)
            {
                f.box.tapeStrip.SetActive(false);
                Sfx.At("room_unpack", f.plateAnchor.position, 0.7f);
            }
            if (f.fadedMark) f.fadedMark.SetActive(true);
            Refresh();
            Story.I?.Notify(f.kind == FrameKind.Box ? "unpacked" : "took", f.id, p.room.id);
            return true;
        }

        public bool CanHang(Frame f, Plate p, out string why)
        {
            why = null;
            if (p == null) { why = "門牌夾裡沒有門牌"; return false; }
            if (p.frame != null) { why = "「" + p.label + "」還掛在" + p.frame.label + "上"; return false; }
            if (f.plate != null) { why = "這裡已經掛了「" + f.plate.label + "」"; return false; }
            if (player.held != null) { why = "要空手才掛得上去（先放下" + player.held.label + "）"; return false; }
            if (f.sealedShut) { why = "這扇門封起來了，掛勾也被貼住"; return false; }
            if (f.kind != FrameKind.Box && (f.wantOpen || f.open01 > 0.001f)) { why = "門開著不能換牌，先把門關上"; return false; }
            if (!string.IsNullOrEmpty(f.onlyRoom) && p.room.id != f.onlyRoom) { why = "貨車出口只收「玄關」"; return false; }
            if (p.room.id == "foyer" && f.kind != FrameKind.Exit && f.kind != FrameKind.Box) { why = "玄關只能接在貨車出口，或收進封存盒"; return false; }
            if (f.kind == FrameKind.Box)
            {
                var host = f.box.item.space;
                if (host != null && IsInside(host, p.room)) { why = "這只箱子就在「" + p.room.label + "」裡面，收不進自己"; return false; }
                if (IsInside(cur, p.room)) { why = "你人還在「" + p.room.label + "」裡"; return false; }
                if (f.box.item.held) { why = "先把箱子放下"; return false; }
            }
            if (player.grabbing) { why = "先放開搬運板"; return false; }
            return true;
        }

        public bool HangPlate(Frame f, Plate p, out string why)
        {
            if (!CanHang(f, p, out why)) return false;
            Undo.Push((f.kind == FrameKind.Box ? "把「" + p.label + "」封箱" : "掛上門牌「" + p.label + "」"));
            AttachPlate(p, f);
            plateMoves++;
            if (!hangHistory.TryGetValue(p.room.id, out var h)) hangHistory[p.room.id] = h = new List<string>();
            h.Add(f.label);
            if (f.kind == FrameKind.Box)
            {
                Sfx.At("room_pack", f.plateAnchor.position);
                Sfx.At("tape_long", f.plateAnchor.position, 0.8f, 1f, 0.4f);
                f.box.tapeStrip.SetActive(true);
                f.box.wantOpen = false;
                if (p.room.mouth) RoomKit.FitMouth(p.room.mouth, null);
            }
            else
            {
                Sfx.At("plate_clip", f.plateAnchor.position);
                if (p.room.mouth) RoomKit.FitMouth(p.room.mouth, f);
            }
            if (f.fadedMark) f.fadedMark.SetActive(false);
            Refresh();
            Story.I?.Notify(f.kind == FrameKind.Box ? "packed" : "hung", f.id, p.room.id);
            return true;
        }

        public void AttachPlate(Plate p, Frame f)
        {
            if (p.frame != null) p.frame.plate = null;
            p.frame = f;
            f.plate = p;
            p.transform.SetParent(f.plateAnchor, false);
            p.transform.localPosition = Vector3.zero;
            p.transform.localRotation = Quaternion.identity;
            p.transform.localScale = f.kind == FrameKind.Box ? Vector3.one * 0.78f : Vector3.one;
            p.gameObject.SetActive(true);
            if (p.twine) p.twine.SetActive(f.kind != FrameKind.Box);
            if (f.fadedMark) f.fadedMark.SetActive(false);
            if (f.box) f.box.tapeStrip.SetActive(true);
            RoomKit.SetRenderMask(p.gameObject, f.kind == FrameKind.Box ? (f.box.item.space ? f.box.item.space.RenderMask : uint.MaxValue) : f.space.RenderMask);
        }

        public void DetachPlate(Plate p)
        {
            if (p.frame != null)
            {
                if (p.frame.fadedMark) p.frame.fadedMark.SetActive(true);
                if (p.frame.box) p.frame.box.tapeStrip.SetActive(false);
                p.frame.plate = null;
            }
            p.frame = null;
            p.transform.SetParent(pocket, false);
            p.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- 物件
        public bool Pick(Item it, out string why)
        {
            why = null;
            if (player.held != null) { why = "手上已經拿著" + player.held.label; return false; }
            if (player.grabbing) { why = "先放開搬運板"; return false; }
            if (it.box != null && it.box.wantOpen) it.box.wantOpen = false;
            Undo.Push("拿起" + it.label);
            it.held = true;
            it.space = null;
            if (it.col) it.col.enabled = false;
            player.Hold(it);
            Sfx.At(it.pick, it.transform.position);
            Story.I?.Notify("picked", it.id, null);
            return true;
        }

        public void Place(Item it, Space s, Vector3 pos, Quaternion rot)
        {
            Undo.Push("放下" + it.label);
            player.Release(it);
            PutItem(it, s, pos, rot);
            Sfx.At(it.put, pos);
            Story.I?.Notify("placed", it.id, s.id);
        }

        public void PutItem(Item it, Space s, Vector3 worldPos, Quaternion worldRot)
        {
            it.held = false;
            it.space = s;
            it.transform.SetParent(s.transform, true);
            it.transform.SetPositionAndRotation(worldPos, worldRot);
            it.transform.localScale = Vector3.one;
            foreach (var c in it.GetComponentsInChildren<Collider>(true)) c.enabled = true;
            RoomKit.SetRenderMask(it.gameObject, s.RenderMask);
            foreach (var r in it.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (it.box && it.box.frame.plate) RoomKit.SetRenderMask(it.box.frame.plate.gameObject, s.RenderMask);
            if (it.lamp) RoomKit.SetLightMask(it.lamp, s.RenderMask);
        }

        // ---------------------------------------------------------------- 漏光、漏聲、環境音
        void UpdateLeaks()
        {
            foreach (var s in active)
            {
                foreach (var f in s.frames)
                {
                    var r = RoomBehind(f);
                    float lvl = 0;
                    Color c = Color.white;
                    if (r != null)
                    {
                        c = r.lightColor;
                        float open = f.alwaysOpen ? 1 : f.open01;
                        lvl = r.brightness * Mathf.Lerp(f.closedLeak, 1f, open);
                    }
                    if (f.leak)
                    {
                        f.leak.color = c;
                        f.leak.intensity = Mathf.Lerp(f.leak.intensity, lvl * 3.2f, Time.deltaTime * 6);
                        f.leak.enabled = f.leak.intensity > 0.02f;
                    }
                    foreach (var m in f.glowMats) m.SetColor("_EmissionColor", c * (r != null ? r.brightness * 1.3f : 0.02f));
                    SetLeakAudio(f.leakAudio, ref f.leakClip, r, f.alwaysOpen ? 1 : f.open01, f.kind == FrameKind.GlassDoor ? 0.55f : 0.28f);
                }
                if (s.mouth != null)
                {
                    var f = FrameOfMouth(s);
                    Space a = f != null && f.kind != FrameKind.Box ? f.space : null;
                    float lvl = 0;
                    Color c = Color.white;
                    float open = f == null ? 0 : (f.alwaysOpen ? 1 : f.open01);
                    if (a != null)
                    {
                        c = a.lightColor;
                        lvl = a.brightness * Mathf.Lerp(f.closedLeak, 1f, open);
                    }
                    var m = s.mouth;
                    if (m.leak)
                    {
                        m.leak.color = c;
                        m.leak.intensity = Mathf.Lerp(m.leak.intensity, lvl * 3.2f, Time.deltaTime * 6);
                        m.leak.enabled = m.leak.intensity > 0.02f;
                    }
                    foreach (var gm in m.glowMats) gm.SetColor("_EmissionColor", c * (a != null ? a.brightness * 1.1f : 0.02f));
                    SetLeakAudio(m.leakAudio, ref m.leakClip, a, open, f != null && f.kind == FrameKind.GlassDoor ? 0.5f : 0.25f);
                }
            }
            foreach (var b in boxes)
            {
                var r = b.Packed;
                if (b.glow)
                {
                    b.glow.enabled = r != null && b.item.space != null && active.Contains(b.item.space);
                    if (r != null) { b.glow.color = r.lightColor; b.glow.intensity = 0.25f * r.brightness * (1 + 4 * b.open01); }
                }
                if (b.amb)
                {
                    var clip = r != null ? Lib.A(r.amb + (b.open01 > 0.5f ? "" : "_muffled")) : null;
                    bool on = clip != null && b.item.space != null && active.Contains(b.item.space);
                    if (b.amb.clip != clip) { b.amb.clip = clip; if (clip) b.amb.Play(); }
                    else if (clip && on && !b.amb.isPlaying && b.amb.isActiveAndEnabled && clip.loadState == AudioDataLoadState.Loaded) b.amb.Play();
                    b.amb.volume = on ? 0.55f + 0.4f * b.open01 : 0;
                }
                if (b.alarm)
                {
                    var clock = It("alarm");
                    bool inside = clock != null && !clock.held && clock.space != null && r != null && IsInside(clock.space, r);
                    bool on = inside && b.item.space != null && active.Contains(b.item.space);
                    if (on && !b.alarm.isPlaying) b.alarm.Play();
                    b.alarm.volume = on ? 0.6f : 0;
                }
            }
        }

        static void SetLeakAudio(AudioSource src, ref string current, Space r, float open, float vol)
        {
            if (src == null) return;
            string clip = r != null ? r.amb + (open > 0.4f ? "" : "_muffled") : null;
            if (clip != current)
            {
                current = clip;
                src.clip = clip != null ? Lib.A(clip) : null;
                if (src.clip)
                {
                    if (src.clip.loadState == AudioDataLoadState.Loaded) src.time = Random.Range(0, src.clip.length * 0.9f);
                    src.Play();
                }
            }
            else if (src.clip != null && !src.isPlaying && src.isActiveAndEnabled && src.clip.loadState == AudioDataLoadState.Loaded) src.Play();
            src.volume = r != null ? vol * Mathf.Lerp(0.6f, 1.6f, open) : 0;
        }

        void UpdateAmbience()
        {
            if (ambA == null)
            {
                ambA = gameObject.AddComponent<AudioSource>();
                ambB = gameObject.AddComponent<AudioSource>();
                foreach (var a in new[] { ambA, ambB }) { a.loop = true; a.spatialBlend = 0; a.playOnAwake = false; a.volume = 0; }
            }
            if (ambSpace != cur)
            {
                ambSpace = cur;
                (ambA, ambB) = (ambB, ambA);
                ambA.clip = Lib.A(cur.amb);
                if (ambA.clip)
                {
                    if (ambA.clip.loadState == AudioDataLoadState.Loaded) ambA.time = Random.Range(0, ambA.clip.length * 0.8f);
                    ambA.Play();
                }
                ambBlend = 0;
            }
            ambBlend = Mathf.MoveTowards(ambBlend, 1, Time.deltaTime * 0.8f);
            float master = Game.I != null ? Game.I.ambVolume : 1;
            ambA.volume = ambBlend * 0.75f * master;
            ambB.volume = (1 - ambBlend) * 0.75f * master;
        }

        public List<Item> ItemsIn(Space s, bool nested)
        {
            return items.Where(i => !i.held && i.space != null && (nested ? IsInside(i.space, s) : i.space == s)).ToList();
        }
    }
}
