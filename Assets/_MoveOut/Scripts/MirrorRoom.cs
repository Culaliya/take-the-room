using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveOut
{
    /// <summary>
    /// 自我迴圈用：房間接在自己的門框上時，同一間房要同時出現在「門口外」和「門框外」。
    /// 用 Graphics.RenderMesh 每幀把真房間再畫一次（家具、門扇、剛放下的東西都即時同步），
    /// 複製牆與地板的碰撞，玩家走進鏡像後換算座標瞬移回真房間。
    /// </summary>
    public class MirrorRoom : MonoBehaviour
    {
        public Space src;
        public Frame frame;
        public bool behindMouth;
        Matrix4x4 copyRoot;
        readonly List<(MeshRenderer r, MeshFilter f)> list = new();
        readonly List<(Light src, Light copy)> lights = new();
        GameObject colRoot;
        float refresh;
        readonly List<(Transform src, Transform copy)> doorTriggers = new();

        public static MirrorRoom Create(Space r, Frame f, bool behindMouth)
        {
            var g = new GameObject("Mirror_" + r.id + (behindMouth ? "_mouth" : "_frame"));
            var m = g.AddComponent<MirrorRoom>();
            m.src = r;
            m.frame = f;
            m.behindMouth = behindMouth;
            m.Build();
            return m;
        }

        Matrix4x4 Compute() => behindMouth ? World.FrameSpaceMatrix(src, frame, src) : World.RoomBehindMatrix(src, frame);

        void Build()
        {
            copyRoot = Compute();
            Collect();
            foreach (var l in src.GetComponentsInChildren<Light>(false))
            {
                if (l.GetComponentInParent<Item>() != null) continue;
                var g = new GameObject("MirrorLight");
                g.transform.SetParent(transform, false);
                var c = g.AddComponent<Light>();
                c.type = l.type;
                c.color = l.color;
                c.intensity = l.intensity;
                c.range = l.range;
                c.spotAngle = l.spotAngle;
                c.innerSpotAngle = l.innerSpotAngle;
                c.shadows = l.type == LightType.Spot && l.shadows != LightShadows.None ? LightShadows.Soft : LightShadows.None;
                c.shadowBias = l.shadowBias;
                c.shadowNormalBias = l.shadowNormalBias;
                c.renderingLayerMask = l.renderingLayerMask;
                lights.Add((l, c));
            }
            colRoot = new GameObject("MirrorColliders");
            colRoot.transform.SetParent(transform, false);
            var inv = src.transform.worldToLocalMatrix;
            foreach (var bc in src.GetComponentsInChildren<BoxCollider>(false))
            {
                if (!bc.enabled || bc.isTrigger || bc.gameObject.layer != Geo.LayerDefault) continue;
                if (bc.name == "Blocker" || bc.GetComponentInParent<Item>() != null || bc.GetComponentInParent<Furniture>() != null) continue;
                var g = new GameObject("c");
                g.transform.SetParent(colRoot.transform, false);
                var m = inv * bc.transform.localToWorldMatrix;
                g.transform.localPosition = m.GetPosition();
                g.transform.localRotation = m.rotation;
                var c = g.AddComponent<BoxCollider>();
                c.center = bc.center;
                c.size = Vector3.Scale(bc.size, bc.transform.lossyScale);
            }
            // 門口這一側看到的門扇是畫出來的：補一個點得到的觸發框，才關得了門
            if (behindMouth)
                foreach (var ia in frame.GetComponentsInChildren<Interactable>(true))
                {
                    if (ia.kind != IKind.Door) continue;
                    var bc = ia.GetComponent<BoxCollider>();
                    if (bc == null) continue;
                    var g = new GameObject("MirrorDoorTrigger");
                    g.layer = Geo.LayerInteract;
                    g.transform.SetParent(transform, false);
                    var c = g.AddComponent<BoxCollider>();
                    c.isTrigger = true;
                    c.center = bc.center;
                    c.size = bc.size;
                    var it = g.AddComponent<Interactable>();
                    it.kind = IKind.Door;
                    it.frame = frame;
                    doorTriggers.Add((ia.transform, g.transform));
                }
            Reposition();
        }

        void Collect()
        {
            list.Clear();
            foreach (var r in src.GetComponentsInChildren<MeshRenderer>(false))
            {
                var f = r.GetComponent<MeshFilter>();
                if (f && f.sharedMesh) list.Add((r, f));
            }
        }

        public void Reposition()
        {
            copyRoot = Compute();
            colRoot.transform.SetPositionAndRotation(copyRoot.GetPosition(), copyRoot.rotation);
            Physics.SyncTransforms();
        }

        public bool Contains(Vector3 p)
        {
            var q = copyRoot.inverse.MultiplyPoint3x4(p);
            var b = src.interior;
            const float s = 0.22f;
            return q.x > b.min.x + s && q.x < b.max.x - s && q.z > b.min.z + s && q.z < b.max.z - s && q.y > b.min.y - 0.6f && q.y < b.max.y + 0.6f;
        }

        public void Teleport(Player p)
        {
            var q = copyRoot.inverse.MultiplyPoint3x4(p.transform.position);
            var real = src.transform.TransformPoint(q);
            var delta = src.transform.rotation * Quaternion.Inverse(copyRoot.rotation);
            p.Teleport(real, delta);
        }

        void LateUpdate()
        {
            if (src == null) return;
            refresh -= Time.deltaTime;
            if (refresh <= 0) { refresh = 0.2f; Collect(); }
            var toCopy = copyRoot * src.transform.worldToLocalMatrix;
            foreach (var (r, f) in list)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var mats = r.sharedMaterials;
                var mesh = f.sharedMesh;
                var mtx = toCopy * r.localToWorldMatrix;
                for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++)
                {
                    var rp = new RenderParams(mats[i])
                    {
                        shadowCastingMode = r.shadowCastingMode,
                        receiveShadows = true,
                        renderingLayerMask = r.renderingLayerMask,
                        layer = 0,
                    };
                    Graphics.RenderMesh(rp, mesh, i, mtx);
                }
            }
            foreach (var (st, ct) in doorTriggers)
            {
                if (st == null) continue;
                var dm = toCopy * st.localToWorldMatrix;
                ct.SetPositionAndRotation(dm.GetPosition(), dm.rotation);
            }
            foreach (var (s, c) in lights)
            {
                if (s == null) continue;
                var m = toCopy * s.transform.localToWorldMatrix;
                c.transform.SetPositionAndRotation(m.GetPosition(), m.rotation);
                c.intensity = s.isActiveAndEnabled ? s.intensity : 0;
                c.color = s.color;
            }
        }
    }
}
