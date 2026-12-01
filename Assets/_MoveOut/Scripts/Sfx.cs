using UnityEngine;

namespace MoveOut
{
    /// <summary>音效：3D 一次性音源池＋2D 介面音。</summary>
    public static class Sfx
    {
        static AudioSource[] pool;
        static AudioSource ui;
        static int next;
        public static float volume = 1f;

        public static void Init(Transform parent)
        {
            var root = new GameObject("Sfx").transform;
            root.SetParent(parent, false);
            pool = new AudioSource[20];
            for (int i = 0; i < pool.Length; i++)
            {
                var g = new GameObject("s" + i);
                g.transform.SetParent(root, false);
                var a = g.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 1;
                a.rolloffMode = AudioRolloffMode.Logarithmic;
                a.minDistance = 1.2f;
                a.maxDistance = 30f;
                a.dopplerLevel = 0;
                pool[i] = a;
            }
            ui = root.gameObject.AddComponent<AudioSource>();
            ui.playOnAwake = false;
            ui.spatialBlend = 0;
        }

        public static void At(string clip, Vector3 pos, float vol = 1f, float pitch = 1f, float spatial = 0.85f)
        {
            if (pool == null) return;
            var c = Lib.A(clip);
            if (c == null) return;
            var a = pool[next];
            next = (next + 1) % pool.Length;
            a.transform.position = pos;
            a.clip = c;
            a.volume = vol * volume;
            a.pitch = pitch * Random.Range(0.96f, 1.04f);
            a.spatialBlend = spatial;
            a.Play();
        }

        public static void Ui(string clip, float vol = 1f)
        {
            if (ui == null) return;
            var c = Lib.A(clip);
            if (c) ui.PlayOneShot(c, vol * volume);
        }

        public static AudioSource Loop(Transform parent, string clip, float vol, float spatial = 1f, float maxDist = 18f)
        {
            var a = parent.gameObject.AddComponent<AudioSource>();
            a.clip = Lib.A(clip);
            a.loop = true;
            a.volume = vol;
            a.spatialBlend = spatial;
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.minDistance = 1.0f;
            a.maxDistance = maxDist;
            a.dopplerLevel = 0;
            a.playOnAwake = true;
            if (a.clip) a.Play();
            return a;
        }
    }

    /// <summary>鍵盤滑鼠與觸控合併後的輸入。每幀由 Game.Update 最先呼叫 Poll。</summary>
    public static class InputX
    {
        public static Vector2 move, look;
        public static bool interact, secondary, cycle, rotate, undo, checklist, pause, any;
        public static bool touchMode;
        public static float sensitivity = 1f;
        public static Vector2 touchMove, touchLook;
        static bool tI, tF, tQ, tR, tZ, tTab, tEsc;

        static float acceptLookAt;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void MO_SetMouseCapture(int active);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int MO_MouseLocked();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern float MO_ReadMouse(int vertical);
        public static bool MouseLocked => MO_MouseLocked() != 0;
#else
        public static bool MouseLocked => Cursor.lockState == CursorLockMode.Locked;
#endif
        public static void CaptureMouse(bool active)
        {
            acceptLookAt = Time.unscaledTime + 0.25f;
            look = touchLook = Vector2.zero;
            interact = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            MO_SetMouseCapture(active ? 1 : 0);
#else
            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
#endif
        }

        public static void Press(string k)
        {
            switch (k)
            {
                case "E": tI = true; break;
                case "F": tF = true; break;
                case "Q": tQ = true; break;
                case "R": tR = true; break;
                case "Z": tZ = true; break;
                case "Tab": tTab = true; break;
                case "Esc": tEsc = true; break;
            }
        }

        public static void Poll(bool lookAllowed)
        {
            var kb = new Vector2((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                                 (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0));
            move = Vector2.ClampMagnitude(kb + touchMove, 1);
            look = Vector2.zero;
#if UNITY_WEBGL && !UNITY_EDITOR
            var mouse = new Vector2(MO_ReadMouse(0), MO_ReadMouse(1)) * 0.20f;
#else
            var mouse = MouseLocked || Input.GetMouseButton(1)
                ? new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f : Vector2.zero;
#endif
            if (lookAllowed && Time.unscaledTime >= acceptLookAt)
            {
                float horizontal = (Input.GetKey(KeyCode.L) ? 1 : 0) - (Input.GetKey(KeyCode.J) ? 1 : 0);
                float vertical = (Input.GetKey(KeyCode.I) ? 1 : 0) - (Input.GetKey(KeyCode.K) ? 1 : 0);
                look = ((touchMode ? Vector2.zero : mouse) + touchLook) * sensitivity
                     + new Vector2(horizontal, vertical) * (95f * Time.unscaledDeltaTime);
            }
            touchLook = Vector2.zero;
            // The click that starts or resumes the game belongs to the menu.
            bool clickInWorld = lookAllowed && !touchMode && Time.unscaledTime >= acceptLookAt && Input.GetMouseButtonDown(0);
            interact = Input.GetKeyDown(KeyCode.E) || clickInWorld || tI;
            secondary = Input.GetKeyDown(KeyCode.F) || tF;
            cycle = Input.GetKeyDown(KeyCode.Q) || Input.mouseScrollDelta.y != 0 && MouseLocked || tQ;
            rotate = Input.GetKeyDown(KeyCode.R) || tR;
            undo = Input.GetKeyDown(KeyCode.Z) || tZ;
            checklist = Input.GetKeyDown(KeyCode.Tab) || tTab;
            pause = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P) || tEsc;
            any = Input.anyKeyDown || interact;
            tI = tF = tQ = tR = tZ = tTab = tEsc = false;
            if (Input.touchCount > 0) touchMode = true;
        }
    }
}
