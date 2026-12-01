using UnityEngine;

namespace MoveOut
{
    /// <summary>第一人稱：走路、看、拿東西的手感（重量決定速度、下沉與晃動）。</summary>
    public class Player : MonoBehaviour
    {
        public CharacterController cc;
        public Camera cam;
        public Transform head;
        public Transform hold;
        public Item held;
        public bool grabbing;
        public bool frozen;
        public float yaw, pitch;
        public float eye = 1.58f;

        Vector3 vel;
        float bobT, stepAcc, landT;
        Vector3 holdVel;
        Vector3 holdOffset;
        Vector2 sway;
        float shake;
        public Vector3 Center => transform.position + Vector3.up * 0.9f;

        public static Player Create(Transform parent)
        {
            var g = new GameObject("Player");
            g.transform.SetParent(parent, false);
            g.layer = Geo.LayerPlayer;
            var p = g.AddComponent<Player>();
            p.cc = g.AddComponent<CharacterController>();
            p.cc.height = 1.7f;
            p.cc.radius = 0.25f;
            p.cc.center = new Vector3(0, 0.86f, 0);
            p.cc.stepOffset = 0.3f;
            p.cc.slopeLimit = 50;
            p.cc.skinWidth = 0.03f;
            p.head = Geo.Node(g.transform, "Head", new Vector3(0, p.eye, 0)).transform;
            var cg = Geo.Node(p.head, "Camera");
            p.cam = cg.AddComponent<Camera>();
            p.cam.nearClipPlane = 0.04f;
            p.cam.farClipPlane = 120f;
            p.cam.fieldOfView = 68f;
            cg.AddComponent<AudioListener>();
            cg.tag = "MainCamera";
            p.hold = Geo.Node(cg.transform, "Hold").transform;
            return p;
        }

        public float SpeedMul => held == null ? 1f : held.weight == Weight.Heavy ? 0.58f : held.weight == Weight.Medium ? 0.82f : 0.95f;

        void Update()
        {
            if (!frozen) Look();
            if (!frozen && !grabbing) Move();
            else if (!grabbing && cc.enabled) cc.Move(Vector3.down * 0.02f);
            UpdateHead();
            UpdateHeld();
        }

        void Look()
        {
            var l = InputX.look;
            yaw += l.x;
            pitch = Mathf.Clamp(pitch - l.y, -82, 82);
            sway = Vector2.Lerp(sway, new Vector2(-l.x, -l.y) * 0.004f, Time.deltaTime * 10);
        }

        void Move()
        {
            if (!cc.enabled) return;
            var f = Quaternion.Euler(0, yaw, 0);
            var input = InputX.move;
            var want = f * new Vector3(input.x, 0, input.y) * 2.7f * SpeedMul;
            var h = new Vector3(vel.x, 0, vel.z);
            h = Vector3.MoveTowards(h, want, Time.deltaTime * (want.sqrMagnitude > 0.01f ? 14f : 18f));
            if (cc.isGrounded) vel.y = -1f; else vel.y -= 18f * Time.deltaTime;
            vel = new Vector3(h.x, vel.y, h.z);
            var before = transform.position;
            cc.Move(vel * Time.deltaTime);
            var moved = transform.position - before;
            moved.y = 0;
            float d = moved.magnitude;
            if (cc.isGrounded && d > 0.0005f)
            {
                bobT += d * (held && held.weight == Weight.Heavy ? 4.2f : 5.4f);
                stepAcc += d;
                float stride = held && held.weight == Weight.Heavy ? 0.5f : 0.62f;
                if (stepAcc > stride) { stepAcc = 0; Footstep(); }
            }
        }

        void Footstep()
        {
            string kind = "wood";
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 0.8f, 1 << Geo.LayerDefault, QueryTriggerInteraction.Ignore))
            {
                var sp = hit.collider.GetComponentInParent<Space>();
                var n = hit.collider.name;
                if (n.StartsWith("Tile")) kind = "tile";
                else if (sp != null) kind = sp.floorKind;
            }
            int count = kind == "wood" ? 4 : 3;
            float v = held && held.weight == Weight.Heavy ? 0.75f : 0.5f;
            Sfx.At("step_" + kind + "_" + Random.Range(0, count), transform.position, v, held && held.weight == Weight.Heavy ? 0.9f : 1f, 0.3f);
        }

        void UpdateHead()
        {
            float heavy = held && held.weight == Weight.Heavy ? 1 : 0;
            float amp = Mathf.Lerp(0.022f, 0.04f, heavy) * Mathf.Clamp01(new Vector2(vel.x, vel.z).magnitude / 2f);
            float by = Mathf.Sin(bobT * 2) * amp;
            float bx = Mathf.Cos(bobT) * amp * 0.6f;
            float dip = held ? (held.weight == Weight.Heavy ? -0.09f : held.weight == Weight.Medium ? -0.03f : 0) : 0;
            shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 2.5f);
            var sh = shake > 0 ? Random.insideUnitSphere * shake * 0.03f : Vector3.zero;
            head.localPosition = Vector3.Lerp(head.localPosition, new Vector3(bx, eye + by + dip, 0), Time.deltaTime * 12) + sh;
            head.localRotation = Quaternion.Euler(pitch, 0, Mathf.Sin(bobT) * amp * 20 * (1 + heavy));
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        public void Shake(float s) { shake = Mathf.Max(shake, s); }

        void UpdateHeld()
        {
            if (held == null) return;
            float lag = held.weight == Weight.Heavy ? 0.16f : held.weight == Weight.Medium ? 0.09f : 0.05f;
            var target = held.holdPos + new Vector3(sway.x, sway.y, 0) * (held.weight == Weight.Heavy ? 2.5f : 1.2f);
            target.y += Mathf.Sin(bobT * 2) * 0.012f;
            holdOffset = Vector3.SmoothDamp(holdOffset, target, ref holdVel, lag);
            held.transform.localPosition = holdOffset;
            held.transform.localRotation = Quaternion.Slerp(held.transform.localRotation, Quaternion.Euler(held.holdEuler + new Vector3(-sway.y * 300, sway.x * 300, sway.x * 200)), Time.deltaTime * 8);
        }

        public void Hold(Item it, bool instant = false)
        {
            held = it;
            it.transform.SetParent(hold, true);
            holdOffset = instant ? it.holdPos : it.transform.localPosition;
            holdVel = Vector3.zero;
            if (instant)
            {
                it.transform.localPosition = it.holdPos;
                it.transform.localRotation = Quaternion.Euler(it.holdEuler);
            }
            RoomKit.SetRenderMask(it.gameObject, uint.MaxValue);
            foreach (var c in it.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            if (it.lamp) RoomKit.SetLightMask(it.lamp, uint.MaxValue);
            foreach (var r in it.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (it.box && it.box.frame.plate) RoomKit.SetRenderMask(it.box.frame.plate.gameObject, uint.MaxValue);
        }

        public void Release(Item it)
        {
            if (held == it) held = null;
        }

        public void Teleport(Vector3 feet, Quaternion delta)
        {
            bool was = cc.enabled;
            cc.enabled = false;
            transform.position = feet;
            yaw += delta.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            vel = Quaternion.Euler(0, delta.eulerAngles.y, 0) * vel;
            cc.enabled = was;
        }

        public void SetPose(Vector3 feet, float newYaw, float newPitch = 0)
        {
            bool was = cc.enabled;
            cc.enabled = false;
            transform.position = feet;
            yaw = newYaw;
            pitch = newPitch;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            vel = Vector3.zero;
            cc.enabled = was;
        }
    }
}
