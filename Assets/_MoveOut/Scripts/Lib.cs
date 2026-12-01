using System.Collections.Generic;
using UnityEngine;

namespace MoveOut
{
    /// <summary>編輯器產生的素材清單（材質、貼圖、音效、字型）。執行時從 Resources 載入。</summary>
    public class Lib : ScriptableObject
    {
        public Material[] materials;
        public Texture2D[] textures;
        public AudioClip[] clips;
        public Font sans;
        public Font hand;
        public Material skybox;

        Dictionary<string, Material> _m;
        Dictionary<string, Texture2D> _t;
        Dictionary<string, AudioClip> _a;
        static Lib _i;

        public static Lib I
        {
            get
            {
                if (_i == null)
                {
                    _i = Resources.Load<Lib>("MoveOutLib");
                    _i.Index();
                }
                return _i;
            }
        }

        void Index()
        {
            _m = new Dictionary<string, Material>();
            foreach (var m in materials) if (m) _m[m.name] = m;
            _t = new Dictionary<string, Texture2D>();
            foreach (var t in textures) if (t) _t[t.name] = t;
            _a = new Dictionary<string, AudioClip>();
            foreach (var a in clips) if (a) _a[a.name] = a;
        }

        public static Material M(string n)
        {
            if (I._m.TryGetValue(n, out var m)) return m;
            Debug.LogWarning("MO_MISSING material " + n);
            return I.materials[0];
        }

        /// <summary>同材質的獨立副本（可以改顏色、發光，關鍵字不變）。</summary>
        public static Material Inst(string n)
        {
            var m = new Material(M(n));
            m.name = n + "_inst";
            return m;
        }

        public static Texture2D T(string n)
        {
            if (I._t.TryGetValue(n, out var t)) return t;
            Debug.LogWarning("MO_MISSING texture " + n);
            return null;
        }

        public static AudioClip A(string n)
        {
            if (string.IsNullOrEmpty(n)) return null;
            if (I._a.TryGetValue(n, out var a)) return a;
            Debug.LogWarning("MO_MISSING clip " + n);
            return null;
        }

        public static bool HasClip(string n) => !string.IsNullOrEmpty(n) && I._a.ContainsKey(n);
    }
}
