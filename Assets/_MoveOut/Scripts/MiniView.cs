using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveOut
{
    /// <summary>打開封存盒：用 RenderMesh 把那間房（即時狀態、拿掉天花板）縮小畫在箱子裡，配一盞自己的小太陽。</summary>
    public class MiniView : MonoBehaviour
    {
        public const int MiniBit = 6;
        Space room;
        ArchiveBox box;
        float scale;
        Vector3 center;
        readonly List<(MeshRenderer r, MeshFilter f)> list = new();
        float refresh;

        public static MiniView Create(ArchiveBox b, Space r)
        {
            var g = new GameObject("Mini_" + r.id);
            g.transform.SetParent(b.miniAnchor, false);
            var m = g.AddComponent<MiniView>();
            m.room = r;
            m.box = b;
            m.Build();
            return m;
        }

        void Build()
        {
            var sz = room.interior.size;
            scale = Mathf.Min(0.44f / Mathf.Max(sz.x, 0.1f), 0.33f / Mathf.Max(sz.z, 0.1f));
            center = new Vector3(room.interior.center.x, 0, room.interior.center.z);
            Collect();
            var mask = 1u << MiniBit;
            var sun = Geo.SpotLight(transform, new Vector3(0.18f, 0.62f, 0.26f), new Vector3(-0.3f, -1f, -0.45f).normalized, room.lightColor, 0.55f * Mathf.Max(0.6f, room.brightness), 1.2f, 70, true, 40);
            sun.shadowBias = 0.002f;
            sun.shadowNormalBias = 0.05f;
            RoomKit.SetLightMask(sun, mask);
            var fill = Geo.PointLight(transform, new Vector3(0, 0.3f, 0), new Color(1f, 0.95f, 0.88f), 0.12f, 0.7f, false);
            RoomKit.SetLightMask(fill, mask);
        }

        static bool ActiveUnder(Transform t, Transform root)
        {
            while (t != null && t != root)
            {
                if (!t.gameObject.activeSelf) return false;
                t = t.parent;
            }
            return true;
        }

        void Collect()
        {
            list.Clear();
            var inv = room.transform.worldToLocalMatrix;
            var b = room.interior;
            b.Expand(new Vector3(0.6f, 0.6f, 0.6f));
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || room.ceiling.Contains(r)) continue;
                if (!ActiveUnder(r.transform, room.transform)) continue;
                var f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                var c = inv.MultiplyPoint3x4(r.transform.TransformPoint(f.sharedMesh.bounds.center));
                if (!b.Contains(c)) continue;
                list.Add((r, f));
            }
        }

        void LateUpdate()
        {
            if (room == null || box == null) return;
            refresh -= Time.deltaTime;
            if (refresh <= 0) { refresh = 0.5f; Collect(); }
            var m = transform.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * scale) * Matrix4x4.Translate(-center) * room.transform.worldToLocalMatrix;
            foreach (var (r, f) in list)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                var mesh = f.sharedMesh;
                var mtx = m * r.transform.localToWorldMatrix;
                for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++)
                {
                    var rp = new RenderParams(mats[i])
                    {
                        shadowCastingMode = r.shadowCastingMode,
                        receiveShadows = true,
                        renderingLayerMask = 1u << MiniBit,
                        layer = 0,
                    };
                    Graphics.RenderMesh(rp, mesh, i, mtx);
                }
            }
        }
    }
}
