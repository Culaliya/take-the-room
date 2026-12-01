#if UNITY_EDITOR || MOVEOUT_QA
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MoveOut
{
    /// <summary>
    /// 自動通關驗收（不靠合成按鍵，直接呼叫遊戲的操作 API）：
    ///   桌面版：--qa-auto [--qa-shots 目錄]；網頁版：網址加 ?qa=auto
    /// 每一步印 MO_QA ok/FAIL，最後印 MO_QA_DONE fails=N。截圖只在指定目錄時才寫。
    /// </summary>
    public class QAPilot : MonoBehaviour
    {
        string shots;
        int fails, shotN;
        Game g;
        World w;
        public static bool active;

        public static void MaybeStart(Game game)
        {
            var args = Environment.GetCommandLineArgs();
            bool on = Array.IndexOf(args, "--qa-auto") >= 0;
            string dir = null;
            int i = Array.IndexOf(args, "--qa-shots");
            if (i >= 0 && i + 1 < args.Length) dir = args[i + 1];
            if (Application.platform == RuntimePlatform.WebGLPlayer && Application.absoluteURL.Contains("qa=auto")) on = true;
            if (!on) return;
            active = true;
            game.qa = true;
            var p = game.gameObject.AddComponent<QAPilot>();
            p.g = game;
            p.shots = dir;
            if (dir != null) Directory.CreateDirectory(dir);
        }

        void Start()
        {
            w = World.I;
            StartCoroutine(Run());
        }

        void Ok(bool c, string what)
        {
            if (c) Debug.Log("MO_QA ok " + what);
            else { fails++; Debug.LogError("MO_QA FAIL " + what); }
        }

        IEnumerator Shot(string name)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            if (shots == null) yield break;
            shotN++;
            var path = Path.Combine(shots, shotN.ToString("00") + "_" + name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("MO_SHOT " + path);
            yield return null;
            yield return null;
        }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator LookAt(Vector3 world)
        {
            var p = w.player;
            var d = world - (p.transform.position + Vector3.up * p.eye);
            p.yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            p.pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            yield return Frames(4);
        }

        IEnumerator View(string space, Vector3 local, Vector3 lookWorld, string shot)
        {
            yield return Go(space, local, 0, 0);
            yield return LookAt(lookWorld);
            yield return Sec(0.35f);
            yield return Shot(shot);
        }
        IEnumerator Sec(float s) { yield return new WaitForSeconds(s); }

        IEnumerator Go(string space, Vector3 local, float yawLocal, float pitch = 8)
        {
            var s = w.S(space);
            if (!s.gameObject.activeInHierarchy) { Ok(false, "go " + space + " (inactive)"); yield break; }
            var p = s.transform.TransformPoint(local);
            w.player.SetPose(p, s.transform.eulerAngles.y + yawLocal, pitch);
            yield return Frames(3);
            Ok(w.cur == s, "in " + space + " (cur=" + w.cur.id + ")");
        }

        IEnumerator WaitDoors()
        {
            float t = 0;
            while (t < 4f)
            {
                bool busy = false;
                foreach (var f in w.frames) if (f.kind != FrameKind.Box && !f.alwaysOpen && !Mathf.Approximately(f.open01, f.wantOpen ? 1 : 0)) busy = true;
                if (!busy) break;
                t += Time.deltaTime;
                yield return null;
            }
            yield return Frames(2);
        }

        IEnumerator Open(string id)
        {
            Ok(w.Open(w.F(id), out var why), "open " + id + " " + why);
            yield return WaitDoors();
        }

        IEnumerator OpenMouth(string room)
        {
            Ok(w.OpenMouth(w.S(room), out var why), "open mouth " + room + " " + why);
            yield return WaitDoors();
        }

        IEnumerator Close(string id)
        {
            Ok(w.Close(w.F(id), out var why), "close " + id + " " + why);
            yield return WaitDoors();
        }

        IEnumerator Take(string frame)
        {
            Ok(w.TakePlate(w.F(frame), out var why), "take plate " + frame + " " + why);
            yield return Frames(2);
        }

        IEnumerator Hang(string frame, string room)
        {
            var p = w.P(room);
            Ok(w.HangPlate(w.F(frame), p, out var why), "hang " + room + " on " + frame + " " + why);
            yield return Frames(2);
        }

        IEnumerator Pick(string id)
        {
            Ok(w.Pick(w.It(id), out var why), "pick " + id + " " + why);
            yield return Sec(0.3f);
        }

        IEnumerator Put(string id, string space, Vector3 local, float yaw = 0)
        {
            var s = w.S(space);
            var it = w.It(id);
            w.Place(it, s, s.transform.TransformPoint(local), s.transform.rotation * Quaternion.Euler(0, yaw, 0));
            yield return Sec(0.3f);
        }

        IEnumerator Sofa(string space, string dock)
        {
            var d = w.S(space).Dock(dock);
            Ok(g.mover.TryMoveTo(d), "sofa → " + space + "/" + dock);
            yield return Frames(2);
            float t = 0;
            while (w.sofa.moving && t < 12) { t += Time.deltaTime; yield return null; }
            yield return Frames(3);
            Ok(w.sofa.dock == d, "sofa at " + space + "/" + dock + " (now " + w.sofa.dock.space.id + "/" + w.sofa.dock.id + ")");
        }

        IEnumerator SofaBump(Dock target, string what)
        {
            var before = w.sofa.dock;
            g.mover.TryMoveTo(target);
            yield return Frames(2);
            float t = 0;
            while (w.sofa.moving && t < 8) { t += Time.deltaTime; yield return null; }
            Ok(w.sofa.dock == before, "bump stays: " + what);
        }

        IEnumerator Turn()
        {
            var rot = w.sofa.transform.rotation;
            g.mover.TryTurn();
            yield return Frames(2);
            float t = 0;
            while (w.sofa.moving && t < 6) { t += Time.deltaTime; yield return null; }
            Ok(Quaternion.Angle(rot, w.sofa.transform.rotation) > 80, "sofa turned");
        }

        IEnumerator Run()
        {
            yield return Sec(1.2f);
            yield return Shot("title");
            g.StartGame();
            yield return Sec(1.5f);
            yield return Shot("living_start");
            Ok(!g.mover.Available, "first job protects the dolly");
            g.mover.Grab(w.sofa);
            Ok(!g.player.grabbing && !g.mover.f, "early sofa cannot trap walking controls");
            Ok(g.inter.focusName == w.It("lamp").label, "new player already faces the reachable lamp");
            InputX.Press("E");
            yield return Frames(4);
            Ok(g.player.held == w.It("lamp"), "first interaction picks lamp via normal raycast");
            Ok(g.story.NextTask().target == w.S("living").mouthPose, "guide advances to doorway");
            InputX.Press("Z");
            yield return Frames(4);
            Ok(g.player.held == null && g.story.NextTask().target == w.It("lamp").transform, "undo restores first target");

            // ---------------- 第一段
            yield return Go("living", new Vector3(-0.95f, 0, 4.2f), -60, 18);
            yield return Pick("lamp");
            yield return Go("living", new Vector3(0, 0, 1.2f), 180, 0);
            InputX.Press("E");
            yield return Frames(4);
            var L = w.S("living");
            Ok(w.F("FC").wantOpen, "normal interaction opens the loop door from inside");
            yield return WaitDoors();
            yield return Shot("loop_view");
            InputX.touchMove = Vector2.up;
            float walking = 0;
            while (walking < 2.5f && L.transform.InverseTransformPoint(w.player.transform.position).x > -1.2f)
            {
                walking += Time.deltaTime;
                yield return null;
            }
            InputX.touchMove = Vector2.zero;
            yield return Frames(4);
            var lp = L.transform.InverseTransformPoint(w.player.transform.position);
            Ok(w.cur == L && lp.x < -1.2f, "walking through loop actually returns beside the storage door: " + lp);
            yield return Go("living", new Vector3(-1.6f, 0, 1.7f), -90, 12);
            yield return Shot("storage_plate");
            string why;
            Ok(!w.TakePlate(w.F("FC"), out why), "cannot take plate while open/holding: " + why);
            yield return Close("FC");
            yield return Put("lamp", "living", new Vector3(-1.2f, 0, 2.2f), 30);
            yield return Take("FC");
            Ok(w.FrameOfMouth(L) == w.F("D1"), "living falls back to D1");
            yield return Go("living", new Vector3(0, 0, 1.2f), 180, 0);
            yield return OpenMouth("living");
            yield return Go("foyer", new Vector3(-0.2f, 0, 2.4f), 0, 4);
            yield return Close("D1");
            yield return Frames(5);
            Ok(w.F("D1").sealedShut, "D1 sealed");
            yield return View("foyer", new Vector3(-0.55f, 0, 3.9f), w.F("D1").WorldCenter, "foyer_sealed");
            yield return Go("foyer", new Vector3(0.2f, 0, 4.6f), -90, 10);
            yield return Hang("W", "living");
            yield return View("foyer", new Vector3(0.35f, 0, 3.6f), w.F("W").WorldCenter + Vector3.up * 0.3f, "wardrobe_plate");
            yield return Open("W");
            yield return Sec(0.5f);
            yield return Shot("wardrobe_living");
            yield return Go("living", new Vector3(-0.9f, 0, 2.0f), 140, 15);
            yield return Pick("lamp");
            yield return Go("truck", new Vector3(0.3f, 0, 2.6f), 0, 15);
            yield return Put("lamp", "truck", new Vector3(0.2f, 0.13f, 3.9f));
            yield return Shot("truck_lamp");
            Ok(w.IsDelivered(w.It("lamp").space), "lamp delivered");
            yield return Go("living", new Vector3(0.5f, 0, 1.8f), 160, 30);
            yield return Pick("books");
            yield return Go("truck", new Vector3(0.3f, 0, 2.6f), 0, 15);
            yield return Put("books", "truck", new Vector3(0.8f, 0, 2.8f), 90);
            yield return Go("living", new Vector3(1.6f, 0, 1.6f), 90, 25);
            yield return Pick("stool");
            yield return Go("truck", new Vector3(0.3f, 0, 2.6f), 0, 15);
            yield return Put("stool", "truck", new Vector3(-0.75f, 0, 1.6f));
            yield return Sec(1.5f);
            Ok(Story.I.segment == 2, "segment 2 (now " + Story.I.segment + ")");

            // ---------------- 第二段：沙發
            yield return Go("foyer", new Vector3(0.2f, 0, 4.6f), -90, 5);
            yield return Close("W");
            yield return Take("W");
            yield return Go("foyer", new Vector3(0.0f, 0, 5.0f), 0, 5);
            yield return Hang("S", "living");
            yield return Open("S");
            yield return Go("living", new Vector3(0.0f, 0, 3.4f), 0, 10);
            g.mover.Grab(w.sofa);
            InputX.Press("F");
            yield return Frames(3);
            Ok(w.sofa.moving && g.player.grabbing, "one-step action moves the dolly");
            InputX.Press("E");
            yield return Sec(4f);
            Ok(!g.player.grabbing && w.sofa.dock == w.S("living").Dock("center"), "release pressed mid-push is honored at dock");
            g.mover.Grab(w.sofa);
            yield return Sofa("living", "door");
            yield return Close("S");
            // The host of the living room is parked when the shutter is closed.
            // Use the same input direction as WASD, then release during the door opening.
            var exitDirection = (w.S("living").mouthPose.position - w.sofa.dock.World).normalized;
            Ok(g.mover.TryMove(exitDirection), "direction resolves own side of closed shutter");
            yield return Frames(2);
            Ok(w.sofa.moving && !g.mover.TryMoveTo(w.S("foyer").Dock("shutter")), "opening door reserves one movement");
            InputX.Press("E");
            yield return Sec(6);
            Ok(!g.player.grabbing && w.sofa.dock == w.S("foyer").Dock("shutter"), "crosses shutter once and releases safely");
            g.mover.Grab(w.sofa);
            yield return SofaBump(w.S("foyer").Dock("mid"), "foyer too narrow sideways");
            g.mover.TryTurn();
            yield return Sec(0.3f);
            Ok(!w.sofa.moving, "no turn in foyer");
            g.mover.Release();
            yield return View("foyer", new Vector3(-0.2f, 0, 3.2f), w.sofa.transform.position + Vector3.up * 0.4f, "sofa_in_foyer");
            yield return Go("foyer", new Vector3(0.2f, 0, 3.3f), 0, 5);
            yield return Close("S");
            yield return Take("S");
            yield return Go("foyer", new Vector3(0.2f, 0, 5.0f), 90, 5);
            yield return Take("D2");
            yield return Hang("S", "empty");
            yield return Open("S");
            g.mover.Grab(w.sofa);
            yield return Sofa("empty", "door");
            yield return Sofa("empty", "center");
            g.mover.Release();
            yield return View("empty", new Vector3(1.5f, 0, 4.3f), w.sofa.transform.position + Vector3.up * 0.3f, "sofa_empty_room");
            g.mover.Grab(w.sofa);
            yield return Turn();
            yield return Sofa("empty", "door");
            yield return Sofa("foyer", "shutter");
            yield return Sofa("foyer", "mid");
            yield return Sofa("foyer", "door");
            yield return Sofa("truck", "bed");
            g.mover.Release();
            yield return Sec(1.5f);
            yield return View("truck", new Vector3(0.75f, 0, 0.55f), w.sofa.transform.position + Vector3.up * 0.3f, "sofa_truck");
            Ok(Story.I.segment == 3, "segment 3 (now " + Story.I.segment + ")");

            // ---------------- 第三段：陽台
            yield return Go("foyer", new Vector3(0.2f, 0, 4.6f), -90, 5);
            yield return Hang("W", "living");
            yield return Open("W");
            yield return Go("living", new Vector3(1.6f, 0, 3.9f), 90, 5);
            yield return Shot("glass_door_glow");
            yield return Open("B");
            yield return Go("balcony", new Vector3(0.6f, 0, 0.7f), 60, 5);
            yield return Shot("balcony");
            yield return Pick("chair");
            yield return Go("living", new Vector3(1.6f, 0, 3.9f), -90, 5);
            yield return Close("B");
            Ok(!w.TakePlate(w.F("B"), out why), "hands full blocks plate: " + why);
            yield return Put("chair", "living", new Vector3(0.9f, 0, 4.0f), 90);
            yield return Take("B");
            yield return Pick("chair");
            yield return View("living", new Vector3(-1.2f, 0, 2.0f), w.F("B").WorldCenter, "living_before_pack");
            yield return OpenMouth("living");
            yield return Go("foyer", new Vector3(0.0f, 0, 3.0f), 180, 5);
            yield return Go("truck", new Vector3(0.8f, 0, 0.9f), 0, 10);
            yield return Put("chair", "truck", new Vector3(-0.8f, 0, 2.3f), 90);
            yield return Go("foyer", new Vector3(-0.4f, 0, 1.8f), -90, 30);
            yield return Pick("box1");
            yield return Go("truck", new Vector3(0.8f, 0, 0.9f), 0, 30);
            yield return Put("box1", "truck", new Vector3(0.75f, 0, 2.3f), 180);
            var box1 = w.F("BOX1");
            Ok(w.HangPlate(box1, w.P("balcony"), out why), "pack balcony " + why);
            yield return Sec(1.6f);
            yield return View("living", new Vector3(-1.2f, 0, 2.0f), w.F("B").WorldCenter, "living_after_pack");
            Ok(Story.I.segment == 4, "segment 4 (now " + Story.I.segment + ")");

            // ---------------- 第四段
            yield return Go("foyer", new Vector3(-0.4f, 0, 2.4f), -90, 30);
            yield return Pick("box2");
            yield return Go("truck", new Vector3(0.8f, 0, 0.9f), 0, 30);
            yield return Put("box2", "truck", new Vector3(-0.75f, 0, 0.9f), 180);
            yield return Go("foyer", new Vector3(0.2f, 0, 5.0f), 0, 5);
            yield return Take("S");
            yield return Go("truck", new Vector3(0.8f, 0, 0.9f), 0, 30);
            Ok(w.HangPlate(w.F("BOX2"), w.P("empty"), out why), "pack empty " + why);
            yield return Go("foyer", new Vector3(-0.4f, 0, 3.0f), -90, 30);
            yield return Pick("box3");
            yield return Go("truck", new Vector3(0.8f, 0, 0.9f), 0, 30);
            yield return Put("box3", "truck", new Vector3(-0.35f, 0.13f, 3.95f), 180);
            yield return Go("truck", new Vector3(0.3f, 0, 0.8f), 180, 0);
            yield return Take("EXIT");
            yield return Sec(0.4f);
            yield return Shot("one_wall");
            Ok(!w.S("foyer").gameObject.activeSelf, "foyer detached");
            Ok(w.HangPlate(w.F("BOX3"), w.P("foyer"), out why), "pack home " + why);
            yield return Sec(0.8f);
            yield return Go("truck", new Vector3(0.8f, 0, 1.55f), 180, 40);
            g.Peek(w.boxes[0]);
            yield return Sec(1.6f);
            yield return Shot("peek_balcony");
            float t = 0;
            while (g.hud.receipt == null && t < 25) { t += Time.deltaTime; yield return null; }
            Ok(g.hud.receipt != null, "receipt shown");
            yield return Sec(1.5f);
            yield return Shot("receipt");
            Debug.Log("MO_QA_DONE fails=" + fails);
        }
    }
}

#endif
