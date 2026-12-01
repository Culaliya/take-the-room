using System.Collections.Generic;
using UnityEngine;

namespace MoveOut
{
    /// <summary>準心看到什麼、按 E／F 會發生什麼；拿著東西時的放置預覽。</summary>
    public class Interactor : MonoBehaviour
    {
        public Player p;
        public string prompt;
        public string sub;
        public bool promptOk = true;
        public string focusName;

        Interactable hitI;
        Item hitItem;
        bool placeOk;
        string placeWhy;
        Vector3 placePos;
        Quaternion placeRot;
        Space placeSpace;
        float placeYaw;
        GameObject ghost;
        Item ghostFor;
        Material ghostOk, ghostBad;
        const float Reach = 2.7f;

        void Start()
        {
            ghostOk = Lib.M("ghost_ok");
            ghostBad = Lib.M("ghost_bad");
        }

        void Update()
        {
            prompt = null;
            sub = null;
            promptOk = true;
            focusName = null;
            if (p.frozen || Game.I == null || !Game.I.playing || Game.I.paused)
            {
                SetGhost(false);
                return;
            }
            if (p.grabbing)
            {
                SetGhost(false);
                return;
            }
            Probe();
            if (InputX.cycle) World.I.CyclePlate();
            if (InputX.rotate && p.held) { placeYaw += 90; Sfx.Ui("ui_tick", 0.6f); }
            if (InputX.interact && Time.frameCount != Game.I.mover.inputFrame) Primary();
            else if (InputX.secondary) Secondary();
        }

        void Probe()
        {
            hitI = null;
            hitItem = null;
            placeOk = false;
            placeWhy = null;
            var cam = p.cam.transform;
            int mask = (1 << Geo.LayerDefault) | (1 << Geo.LayerItems) | (1 << Geo.LayerInteract);
            bool hit = Physics.Raycast(cam.position, cam.forward, out var h, Reach, mask, QueryTriggerInteraction.Collide);
            if (hit)
            {
                if (h.collider.gameObject.layer == Geo.LayerInteract) hitI = h.collider.GetComponent<Interactable>();
                else if (h.collider.gameObject.layer == Geo.LayerItems) hitItem = h.collider.GetComponentInParent<Item>();
            }
            // 拿著東西：先看能不能放
            if (p.held != null)
            {
                ComputePlacement(cam, mask);
                SetGhost(hitI == null);
            }
            else SetGhost(false);

            var w = World.I;
            if (hitI != null)
            {
                switch (hitI.kind)
                {
                    case IKind.Door:
                    {
                        var f = hitI.frame;
                        focusName = f.label;
                        if (f.sealedShut) { prompt = f.label + "（已封起來）"; promptOk = false; }
                        else prompt = (f.wantOpen ? "E 關上" : "E 打開") + f.label;
                        break;
                    }
                    case IKind.Mouth:
                    {
                        var r = hitI.mouth.room;
                        var f = w.FrameOfMouth(r);
                        focusName = "門";
                        if (f == null) { prompt = "E 開門（門後沒有接任何地方）"; promptOk = false; }
                        else if (f.kind == FrameKind.Box) { prompt = "門打不開"; promptOk = false; }
                        else prompt = f.wantOpen ? "E 關門" : "E 開門";
                        break;
                    }
                    case IKind.Plate:
                    case IKind.BoxSleeve:
                    {
                        var f = hitI.kind == IKind.Plate ? hitI.frame : hitI.box.frame;
                        focusName = f.label;
                        if (f.plate != null)
                        {
                            bool ok = w.CanTake(f, out var why);
                            prompt = f.kind == FrameKind.Box ? "E 取出門牌「" + f.plate.label + "」（拆箱）" : "E 拆下門牌「" + f.plate.label + "」";
                            if (!ok) { sub = why; promptOk = false; }
                        }
                        else
                        {
                            var sp = w.SelectedPlate;
                            if (sp == null) { prompt = f.label + "：空的掛勾"; sub = "門牌夾裡沒有門牌"; promptOk = false; }
                            else
                            {
                                bool ok = w.CanHang(f, sp, out var why);
                                prompt = f.kind == FrameKind.Box ? "E 把「" + sp.label + "」插進封存盒" : "E 掛上「" + sp.label + "」";
                                if (w.Pocket.Count > 1) prompt += "　Q 換一塊";
                                if (!ok) { sub = why; promptOk = false; }
                            }
                        }
                        if (hitI.kind == IKind.BoxSleeve && p.held == null) prompt += "　F 打開看看";
                        break;
                    }
                    case IKind.Sofa:
                        focusName = hitI.furniture.label;
                        if (!Game.I.mover.Available) { prompt = "沙發 · 第二趟"; sub = FurnitureMover.Waiting; promptOk = false; }
                        else if (p.held != null) { prompt = "先放下" + p.held.label; promptOk = false; }
                        else prompt = "E 握住搬運板（" + hitI.furniture.label + "）";
                        break;
                }
                return;
            }
            if (p.held != null)
            {
                prompt = placeOk ? "E 放下" + p.held.label + "　R 轉向" : null;
                if (!placeOk && placeWhy != null) { prompt = p.held.label; sub = placeWhy; promptOk = false; }
                return;
            }
            if (hitItem != null)
            {
                focusName = hitItem.label;
                prompt = "E 拿起" + hitItem.label + "（" + hitItem.WeightLabel + "）";
                if (hitItem.box != null)
                {
                    var r = hitItem.box.Packed;
                    prompt = "E 搬起封存盒" + (r != null ? "（" + r.label + "）" : "") + "　F 打開看看";
                }
            }
        }

        void ComputePlacement(Transform cam, int mask)
        {
            int m2 = (1 << Geo.LayerDefault) | (1 << Geo.LayerItems);
            if (!Physics.Raycast(cam.position, cam.forward, out var h, Reach, m2, QueryTriggerInteraction.Ignore))
            {
                placeWhy = null;
                return;
            }
            if (h.normal.y < 0.7f) { placeWhy = null; return; }
            if (h.collider.gameObject.layer == Geo.LayerItems) { placeWhy = "不要疊在別的東西上"; return; }
            if (h.collider.GetComponentInParent<Furniture>() != null) { placeWhy = "沙發等一下要搬，別放上面"; return; }
            var sp = h.collider.GetComponentInParent<Space>();
            if (sp == null || !World.I.active.Contains(sp)) { placeWhy = null; return; }
            var it = p.held;
            placeRot = Quaternion.Euler(0, p.yaw + 180 + placeYaw, 0);
            placePos = h.point;
            var half = it.size * 0.5f * 0.9f;
            var c = placePos + Vector3.up * (it.size.y * 0.5f + 0.03f);
            var hits = Physics.OverlapBox(c, half, placeRot, (1 << Geo.LayerDefault) | (1 << Geo.LayerItems) | (1 << Geo.LayerKeepOut), QueryTriggerInteraction.Collide);
            foreach (var o in hits)
            {
                if (o.gameObject.layer == Geo.LayerKeepOut) { placeWhy = "別擋在門口"; return; }
                if (o.isTrigger) continue;
                placeWhy = "這裡放不下";
                return;
            }
            placeSpace = sp;
            placeOk = true;
        }

        void SetGhost(bool show)
        {
            if (p.held == null || !show)
            {
                if (ghost) ghost.SetActive(false);
                return;
            }
            if (ghostFor != p.held)
            {
                if (ghost) Destroy(ghost);
                ghost = BuildGhost(p.held);
                ghostFor = p.held;
            }
            bool vis = placeOk || placeWhy != null;
            ghost.SetActive(vis && placePos != Vector3.zero);
            if (!vis) return;
            ghost.transform.SetPositionAndRotation(placePos + Vector3.up * 0.01f, placeRot);
            var mat = placeOk ? ghostOk : ghostBad;
            foreach (var r in ghost.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = mat;
        }

        GameObject BuildGhost(Item it)
        {
            var g = new GameObject("Ghost_" + it.id);
            var inv = it.transform.worldToLocalMatrix;
            foreach (var mf in it.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.GetComponentInParent<Plate>() != null) continue;
                var c = new GameObject("g");
                c.transform.SetParent(g.transform, false);
                var m = inv * mf.transform.localToWorldMatrix;
                c.transform.localPosition = m.GetPosition();
                c.transform.localRotation = m.rotation;
                c.transform.localScale = m.lossyScale;
                Geo.Show(c, mf.sharedMesh, ghostOk, false);
            }
            return g;
        }

        void Fail(string why)
        {
            if (string.IsNullOrEmpty(why)) return;
            Hud.I?.Toast(why);
            Sfx.Ui("ui_error", 0.6f);
        }

        void Primary()
        {
            var w = World.I;
            string why;
            if (hitI != null)
            {
                switch (hitI.kind)
                {
                    case IKind.Door:
                        if (hitI.frame.wantOpen) { if (!w.Close(hitI.frame, out why)) Fail(why); }
                        else if (!w.Open(hitI.frame, out why)) Fail(why);
                        return;
                    case IKind.Mouth:
                    {
                        var f = w.FrameOfMouth(hitI.mouth.room);
                        if (f != null && f.wantOpen) { if (!w.Close(f, out why)) Fail(why); }
                        else if (!w.OpenMouth(hitI.mouth.room, out why)) Fail(why);
                        return;
                    }
                    case IKind.Plate:
                    case IKind.BoxSleeve:
                    {
                        var f = hitI.kind == IKind.Plate ? hitI.frame : hitI.box.frame;
                        if (f.plate != null) { if (!w.TakePlate(f, out why)) Fail(why); }
                        else if (!w.HangPlate(f, w.SelectedPlate, out why)) Fail(why);
                        return;
                    }
                    case IKind.Sofa:
                        if (p.held != null) { Fail("先放下" + p.held.label); return; }
                        Game.I.mover.Grab(hitI.furniture);
                        return;
                }
            }
            if (p.held != null)
            {
                if (placeOk)
                {
                    var it = p.held;
                    var fromPos = it.transform.position;
                    var fromRot = it.transform.rotation;
                    w.Place(it, placeSpace, placePos, placeRot);
                    Fly.Launch(it, 0.16f, fromPos, fromRot);
                    placeYaw = 0;
                }
                else Fail(placeWhy ?? "對準地板或桌面再放");
                return;
            }
            if (hitItem != null)
            {
                if (!w.Pick(hitItem, out why)) Fail(why);
            }
        }

        void Secondary()
        {
            ArchiveBox b = null;
            if (hitI != null && hitI.kind == IKind.BoxSleeve) b = hitI.box;
            else if (hitItem != null && hitItem.box != null) b = hitItem.box;
            if (b != null && p.held == null) Game.I.Peek(b);
        }
    }

    /// <summary>放下時從手上飛到定點的小動畫（在父空間的本地座標裡做）。</summary>
    public class Fly : MonoBehaviour
    {
        Vector3 fromL, toL;
        Quaternion fromR, toR;
        float t, dur;

        public static void Launch(Item it, float dur, Vector3 fromWorld, Quaternion fromWorldRot)
        {
            var f = it.gameObject.AddComponent<Fly>();
            f.dur = dur;
            f.toL = it.transform.localPosition;
            f.toR = it.transform.localRotation;
            f.fromL = it.transform.parent.InverseTransformPoint(fromWorld);
            f.fromR = Quaternion.Inverse(it.transform.parent.rotation) * fromWorldRot;
            it.transform.localPosition = f.fromL;
            it.transform.localRotation = f.fromR;
        }

        void Update()
        {
            t += Time.deltaTime / dur;
            float e = 1 - (1 - Mathf.Clamp01(t)) * (1 - Mathf.Clamp01(t));
            transform.localPosition = Vector3.Lerp(fromL, toL, e) + Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.05f;
            transform.localRotation = Quaternion.Slerp(fromR, toR, e);
            if (t >= 1)
            {
                transform.localPosition = toL;
                transform.localRotation = toR;
                Destroy(this);
            }
        }
    }
}
