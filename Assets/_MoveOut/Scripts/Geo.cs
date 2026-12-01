using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveOut
{
    /// <summary>程序網格與擺放小工具。所有 UV 以公尺為單位（除以 tile）。</summary>
    public static class Geo
    {
        public const int LayerDefault = 0;
        public const int LayerItems = 8;
        public const int LayerInteract = 9;
        public const int LayerPlayer = 10;
        public const int LayerKeepOut = 11;
        public const int LayerNoCollide = 12;

        static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        static Vector3 FaceV(Vector3 n) => Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;

        public static Mesh BoxMesh(Vector3 size, float tile = 1f, Vector2 uvOffset = default)
        {
            var h = size * 0.5f;
            var v = new List<Vector3>(24);
            var nrm = new List<Vector3>(24);
            var uv = new List<Vector2>(24);
            var tri = new List<int>(36);
            foreach (var n in FaceN)
            {
                var vv = FaceV(n);
                var u = Vector3.Cross(vv, -n);
                float hn = Mathf.Abs(Vector3.Dot(h, n));
                float hu = Mathf.Abs(Vector3.Dot(h, u));
                float hv = Mathf.Abs(Vector3.Dot(h, vv));
                int b = v.Count;
                for (int k = 0; k < 4; k++)
                {
                    float su = (k == 0 || k == 1) ? -1 : 1;
                    float sv = (k == 0 || k == 3) ? -1 : 1;
                    var p = n * hn + u * (su * hu) + vv * (sv * hv);
                    v.Add(p);
                    nrm.Add(n);
                    uv.Add(new Vector2((su * hu + hu) / tile + uvOffset.x, (sv * hv + hv) / tile + uvOffset.y));
                }
                tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 3);
            }
            var m = new Mesh { name = "box" };
            m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>圓角方塊（沙發坐墊、門牌、紙箱邊）。</summary>
        public static Mesh RoundBoxMesh(Vector3 size, float r, int seg = 4, float tile = 1f)
        {
            var h = size * 0.5f;
            r = Mathf.Min(r, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.999f);
            var coords = new List<float>();
            var v = new List<Vector3>();
            var nrm = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            foreach (var n in FaceN)
            {
                var vv = FaceV(n);
                var u = Vector3.Cross(vv, -n);
                float hn = Mathf.Abs(Vector3.Dot(h, n));
                float hu = Mathf.Abs(Vector3.Dot(h, u));
                float hv = Mathf.Abs(Vector3.Dot(h, vv));
                var cu = Coords(hu, r, seg);
                var cv = Coords(hv, r, seg);
                int b = v.Count;
                for (int j = 0; j < cv.Count; j++)
                    for (int i = 0; i < cu.Count; i++)
                    {
                        var p = n * hn + u * cu[i] + vv * cv[j];
                        var inner = new Vector3(Mathf.Clamp(p.x, -h.x + r, h.x - r), Mathf.Clamp(p.y, -h.y + r, h.y - r), Mathf.Clamp(p.z, -h.z + r, h.z - r));
                        var d = p - inner;
                        var dn = d.sqrMagnitude > 1e-10f ? d.normalized : n;
                        v.Add(inner + dn * r);
                        nrm.Add(dn);
                        uv.Add(new Vector2((cu[i] + hu) / tile, (cv[j] + hv) / tile));
                    }
                int w = cu.Count;
                for (int j = 0; j < cv.Count - 1; j++)
                    for (int i = 0; i < w - 1; i++)
                    {
                        int a = b + j * w + i;
                        tri.Add(a); tri.Add(a + w); tri.Add(a + w + 1);
                        tri.Add(a); tri.Add(a + w + 1); tri.Add(a + 1);
                    }
            }
            var m = new Mesh { name = "roundbox" };
            m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        static List<float> Coords(float half, float r, int seg)
        {
            var c = new List<float>();
            for (int k = 0; k <= seg; k++) c.Add(-half + r * (1 - Mathf.Cos(k / (float)seg * Mathf.PI * 0.5f)));
            for (int k = seg; k >= 0; k--)
            {
                float x = half - r * (1 - Mathf.Cos(k / (float)seg * Mathf.PI * 0.5f));
                if (x > c[c.Count - 1] + 1e-5f) c.Add(x);
            }
            return c;
        }

        /// <summary>圓柱或截錐（r0 底、r1 頂），底部中心在原點。</summary>
        public static Mesh CylMesh(float r0, float r1, float hgt, int seg = 16, bool caps = true, bool inside = false, float tile = 1f)
        {
            var v = new List<Vector3>();
            var nrm = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            float slope = (r0 - r1) / Mathf.Max(hgt, 1e-4f);
            for (int pass = 0; pass < (inside ? 2 : 1); pass++)
            {
                int b = v.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var n = (dir + Vector3.up * slope).normalized;
                    if (pass == 1) n = -n;
                    v.Add(dir * r0); nrm.Add(n); uv.Add(new Vector2(i / (float)seg * Mathf.PI * 2 * r0 / tile, 0));
                    v.Add(dir * r1 + Vector3.up * hgt); nrm.Add(n); uv.Add(new Vector2(i / (float)seg * Mathf.PI * 2 * r0 / tile, hgt / tile));
                }
                for (int i = 0; i < seg; i++)
                {
                    int a = b + i * 2;
                    if (pass == 0) { tri.Add(a); tri.Add(a + 1); tri.Add(a + 3); tri.Add(a); tri.Add(a + 3); tri.Add(a + 2); }
                    else { tri.Add(a); tri.Add(a + 3); tri.Add(a + 1); tri.Add(a); tri.Add(a + 2); tri.Add(a + 3); }
                }
            }
            if (caps)
            {
                for (int c = 0; c < 2; c++)
                {
                    float y = c == 0 ? 0 : hgt;
                    float rr = c == 0 ? r0 : r1;
                    var n = c == 0 ? Vector3.down : Vector3.up;
                    int center = v.Count;
                    v.Add(Vector3.up * y); nrm.Add(n); uv.Add(new Vector2(0.5f, 0.5f));
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = i / (float)seg * Mathf.PI * 2;
                        v.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr)); nrm.Add(n);
                        uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                    }
                    for (int i = 0; i < seg; i++)
                    {
                        if (c == 0) { tri.Add(center); tri.Add(center + 1 + i); tri.Add(center + 2 + i); }
                        else { tri.Add(center); tri.Add(center + 2 + i); tri.Add(center + 1 + i); }
                    }
                }
            }
            var m = new Mesh { name = "cyl" };
            m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>平面四邊形，正面朝本地 +Z（觀看者站在 +Z 往 -Z 看）。</summary>
        public static Mesh QuadMesh(float w, float h, bool flipU = false)
        {
            var m = new Mesh { name = "quad" };
            float x = w * 0.5f, y = h * 0.5f;
            m.SetVertices(new List<Vector3> { new(x, -y, 0), new(x, y, 0), new(-x, y, 0), new(-x, -y, 0) });
            m.SetNormals(new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            if (flipU) m.SetUVs(0, new List<Vector2> { new(1, 0), new(1, 1), new(0, 1), new(0, 0) });
            else m.SetUVs(0, new List<Vector2> { new(0, 0), new(0, 1), new(1, 1), new(1, 0) });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>地上的平面圓環（朝上）。</summary>
        public static Mesh RingMesh(float r0, float r1, int seg = 48)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * r0); uv.Add(new Vector2(i / (float)seg * 8, 0));
                v.Add(d * r1); uv.Add(new Vector2(i / (float)seg * 8, 1));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2;
                tri.Add(a); tri.Add(a + 3); tri.Add(a + 1);
                tri.Add(a); tri.Add(a + 2); tri.Add(a + 3);
            }
            var m = new Mesh { name = "ring" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------ 擺放
        public static GameObject Node(Transform parent, string name, Vector3 localPos = default, Quaternion? rot = null)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = rot ?? Quaternion.identity;
            return g;
        }

        public static MeshRenderer Show(GameObject g, Mesh mesh, Material mat, bool shadows = true)
        {
            var mf = g.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mr;
        }

        /// <summary>中心點擺放的方塊。collider=true 時加 BoxCollider（Default 圖層）。</summary>
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = true, float tile = 1f, Quaternion? rot = null, bool shadows = true)
        {
            var g = Node(parent, name, center, rot);
            Show(g, BoxMesh(size, tile), mat, shadows);
            if (collider)
            {
                var c = g.AddComponent<BoxCollider>();
                c.size = size;
            }
            return g;
        }

        public static GameObject RBox(Transform parent, string name, Vector3 center, Vector3 size, float r, Material mat, bool collider = false, Quaternion? rot = null, int seg = 3, float tile = 1f)
        {
            var g = Node(parent, name, center, rot);
            Show(g, RoundBoxMesh(size, r, seg, tile), mat);
            if (collider)
            {
                var c = g.AddComponent<BoxCollider>();
                c.size = size;
            }
            return g;
        }

        public static GameObject Cyl(Transform parent, string name, Vector3 baseCenter, float r0, float r1, float h, Material mat, int seg = 16, Quaternion? rot = null, bool caps = true, bool inside = false, bool shadows = true)
        {
            var g = Node(parent, name, baseCenter, rot);
            Show(g, CylMesh(r0, r1, h, seg, caps, inside), mat, shadows);
            return g;
        }

        /// <summary>面向 normal 方向的四邊形（觀看者在 normal 那一側）。</summary>
        public static GameObject Quad(Transform parent, string name, Vector3 center, Vector2 size, Vector3 normal, Material mat, bool shadows = false, Vector3? up = null)
        {
            var g = Node(parent, name, center, Quaternion.LookRotation(normal, up ?? (Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up)));
            Show(g, QuadMesh(size.x, size.y), mat, shadows);
            return g;
        }

        public static void SetLayerRecursive(GameObject g, int layer)
        {
            g.layer = layer;
            foreach (Transform c in g.transform) SetLayerRecursive(c.gameObject, layer);
        }

        public static Light PointLight(Transform parent, Vector3 pos, Color c, float intensity, float range, bool shadows = false)
        {
            var g = Node(parent, "PointLight", pos);
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        public static Light SpotLight(Transform parent, Vector3 pos, Vector3 dir, Color c, float intensity, float range, float angle, bool shadows = true, float inner = -1)
        {
            var g = Node(parent, "SpotLight", pos, Quaternion.LookRotation(dir));
            var l = g.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = inner > 0 ? inner : angle * 0.55f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowBias = 0.02f;
            l.shadowNormalBias = 0.3f;
            return l;
        }
    }
}
