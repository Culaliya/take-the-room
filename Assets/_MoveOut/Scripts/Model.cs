using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveOut
{
    public enum FrameKind { Door, Wardrobe, Shutter, GlassDoor, Exit, Box }
    public enum Weight { Light, Medium, Heavy }

    /// <summary>一個獨立的空間盒子（房間模組、玄關、貨車）。本地座標：地板 y=0，房間的門口在原點、往 +Z 延伸。</summary>
    public class Space : MonoBehaviour
    {
        public string id;
        public string label;
        public Bounds interior;
        public Transform mouthPose;
        public Mouth mouth;
        public readonly List<Frame> frames = new();
        public Plate plate;
        public Frame nativeFrame;
        public int layerBit = 1;
        public Color lightColor = Color.white;
        public float brightness = 1f;
        public string amb;
        public readonly List<Renderer> ceiling = new();
        public readonly List<Dock> docks = new();
        public string floorKind = "wood";
        public Vector3 parkPos;

        public uint RenderMask => 1u << layerBit;
        public bool IsRoom => mouth != null;

        public bool Contains(Vector3 world, float shrink = 0.02f)
        {
            var p = transform.InverseTransformPoint(world);
            return p.x > interior.min.x + shrink && p.x < interior.max.x - shrink &&
                   p.z > interior.min.z + shrink && p.z < interior.max.z - shrink &&
                   p.y > interior.min.y - 0.6f && p.y < interior.max.y + 0.6f;
        }

        public Dock Dock(string id)
        {
            foreach (var d in docks) if (d.id == id) return d;
            return null;
        }
    }

    /// <summary>可以掛門牌的門框。pose：開口底部中央、牆外側面上；forward 朝外（接上的房間往那邊長）。</summary>
    public class Frame : MonoBehaviour
    {
        public string id;
        public string label;
        public FrameKind kind;
        public Space space;
        public float width, height, depth = 0.12f;
        public Transform pose;
        public Transform plateAnchor;
        public Plate plate;
        public Space nativeRoom;
        public bool sealedShut;
        public bool furnitureOk = true;
        public string furnitureNote;
        public string onlyRoom;
        public bool alwaysOpen;
        public Dock dock;
        public DoorAnim door;
        public GameObject backing;
        public GameObject sealVisual;
        public Light leak;
        public readonly List<Material> glowMats = new();
        public AudioSource leakAudio;
        public Collider blocker;
        public float closedLeak = 0.05f;
        public string openSfx = "door_open", closeSfx = "door_close";
        public ArchiveBox box;
        public GameObject fadedMark;

        [NonSerialized] public float open01;
        [NonSerialized] public bool wantOpen;
        [NonSerialized] public string leakClip;

        public Vector3 WorldCenter => pose.position + pose.up * (height * 0.5f);
    }

    /// <summary>房間的門口：接到哪種門框，就長成那種門的內側樣子。</summary>
    public class Mouth : MonoBehaviour
    {
        public Space room;
        public Dock dock;
        public Transform adapterRoot;
        public Transform proxyRoot;
        public Collider blocker;
        public Light leak;
        public AudioSource leakAudio;
        public readonly List<Material> glowMats = new();
        [NonSerialized] public int builtKind = -1;
        [NonSerialized] public float builtW, builtH;
        [NonSerialized] public string leakClip;
    }

    public class Plate : MonoBehaviour
    {
        public Space room;
        public string label;
        public Frame frame;
        public GameObject twine;
        public Transform plaque;
        public Material faceMat;
    }

    public class DoorAnim : MonoBehaviour
    {
        public readonly List<Transform> hinges = new();
        public readonly List<float> angles = new();
        public Transform slide;
        public Vector3 slideClosed, slideOpen;
        public Vector3 scaleClosed = Vector3.one, scaleOpen = Vector3.one;
        public float speed = 1.8f;

        public void Set(float t)
        {
            float e = t * t * (3 - 2 * t);
            for (int i = 0; i < hinges.Count; i++) hinges[i].localRotation = Quaternion.Euler(0, angles[i] * e, 0);
            if (slide)
            {
                slide.localPosition = Vector3.Lerp(slideClosed, slideOpen, e);
                slide.localScale = Vector3.Lerp(scaleClosed, scaleOpen, e);
            }
        }
    }

    public class Item : MonoBehaviour
    {
        public string id;
        public string label;
        public Weight weight;
        public bool required;
        public bool optional;
        public int segment;
        public string pick = "pick_medium", put = "put_medium";
        public Vector3 size;
        public Space space;
        public BoxCollider col;
        public Vector3 holdPos = new(0.0f, -0.32f, 0.62f);
        public Vector3 holdEuler;
        public AudioSource loop;
        public Light lamp;
        public ArchiveBox box;
        [NonSerialized] public bool held;

        public string WeightLabel => weight == Weight.Heavy ? "重" : weight == Weight.Medium ? "中" : "輕";
    }

    public class Dock
    {
        public string id;
        public Space space;
        public Vector3 local;
        public bool canTurn;
        public float turnR = 1.25f;
        public readonly List<DockEdge> edges = new();
        public Frame frame;
        public Space mouthOf;
        public string label;
        public Vector3 World => space.transform.TransformPoint(local);
    }

    public class DockEdge
    {
        public Dock to;
        public float width = 99f;
        public float height = 99f;
        public float pinch = 0.5f;
        public string why;
        public Frame door;
    }

    public class Furniture : MonoBehaviour
    {
        public string id;
        public string label;
        public float length = 2.0f, depth = 0.86f, height = 0.84f;
        public Dock dock;
        public BoxCollider col;
        public Transform model;
        [NonSerialized] public bool moving;
        [NonSerialized] public bool turnedIn;
        [NonSerialized] public string turnedWhere;
        public Space space => dock != null ? dock.space : null;
    }

    public class ArchiveBox : MonoBehaviour
    {
        public Item item;
        public Frame frame;
        public Transform[] flaps;
        public float[] flapAngles;
        public GameObject tapeStrip;
        public Light glow;
        public AudioSource amb;
        public AudioSource alarm;
        public Transform miniAnchor;
        public int number;
        [NonSerialized] public float open01;
        [NonSerialized] public bool wantOpen;
        public Space Packed => frame.plate != null ? frame.plate.room : null;
    }

    public enum IKind { Door, Mouth, Plate, Sofa, BoxSleeve }

    public class Interactable : MonoBehaviour
    {
        public IKind kind;
        public Frame frame;
        public Mouth mouth;
        public Furniture furniture;
        public ArchiveBox box;
    }
}
