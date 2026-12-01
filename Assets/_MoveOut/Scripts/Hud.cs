using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MoveOut
{
    /// <summary>全部 UI（UGUI，程式建立）：準心提示、對講機字幕、搬運單、門牌夾、標題、暫停、點交單、觸控。</summary>
    public class Hud : MonoBehaviour
    {
        public static Hud I;
        public static Sprite white;
        Font sans, hand;
        RectTransform root;

        Image crosshair;
        Text prompt, sub, toast, held, grabHint, undoHint;
        float toastT;
        Image toastBg, promptBg;

        RectTransform radio;
        CanvasGroup radioGroup;
        Text radioText;
        readonly Queue<string> lines = new();
        string line;
        float lineT, hold;
        AudioSource chatter;

        RectTransform list;
        Text listText, listTitle;
        CanvasGroup listGroup;
        float listShowT;
        public bool listPinned;
        string lastList;

        RectTransform pocketRow;
        readonly List<Image> chips = new();
        string pocketSig;
        Text pocketLabel;

        public GameObject title, pause, help, receipt, touch;
        Image fade;
        float fadeTarget, fadeSpeed = 1.5f;
        Text sensLabel, musicLabel, touchStep;
        RectTransform guide, marker;
        Text guideTitle, guideText, markerText, stamp;
        float nextGuideTime, stampUntil;
        Transform guideTarget;
        Vector3 guideOffset;
        public GameObject credits;
        static readonly Color Petrol = new(0.065f, 0.16f, 0.16f, 0.96f);
        static readonly Color Amber = new(1f, 0.77f, 0.38f);
        static readonly string[] Chapters = { "衣櫃裡的客廳", "沙發借過一下", "請把陽台收起來", "最後一件是家" };

        // ---------------------------------------------------------------- 建立
        public static Hud Create()
        {
            var g = new GameObject("HUD");
            var h = g.AddComponent<Hud>();
            h.Build();
            return h;
        }

        void Awake() { I = this; }

        void Build()
        {
            sans = Lib.I.sans;
            hand = Lib.I.hand;
            if (white == null)
            {
                var tx = new Texture2D(4, 4);
                var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                tx.SetPixels(px); tx.Apply();
                white = Sprite.Create(tx, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            }
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();
            root = (RectTransform)transform;
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            // 準心與提示
            crosshair = Img(root, "Cross", new Color(1, 1, 1, 0.75f));
            Place(crosshair.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7, 7));
            promptBg = Img(root, "PromptInk", new Color(0.055f, 0.12f, 0.12f, 0.87f));
            Place(promptBg.rectTransform, Vector2.one * 0.5f, new Vector2(0, -78), new Vector2(280, 53));
            promptBg.raycastTarget = false;
            prompt = Label(root, "Prompt", sans, 30, Color.white, TextAnchor.MiddleCenter);
            Place(prompt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -78), new Vector2(1400, 44));
            AddShadow(prompt);
            sub = Label(root, "Sub", sans, 24, new Color(1f, 0.78f, 0.55f), TextAnchor.MiddleCenter);
            Place(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -116), new Vector2(1400, 36));
            AddShadow(sub);
            held = Label(root, "Held", sans, 24, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleCenter);
            Place(held.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(900, 34));
            AddShadow(held);
            grabHint = Label(root, "Grab", sans, 26, new Color(1f, 0.85f, 0.55f), TextAnchor.MiddleCenter);
            Place(grabHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 92), new Vector2(1400, 40));
            AddShadow(grabHint);
            undoHint = Label(root, "Undo", sans, 20, new Color(1, 1, 1, 0.55f), TextAnchor.LowerLeft);
            Place(undoHint.rectTransform, new Vector2(0, 0), new Vector2(40, 18), new Vector2(900, 28), new Vector2(0, 0));
            toastBg = Img(root, "ToastBg", new Color(0, 0, 0, 0.45f));
            Place(toastBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(980, 58));
            toast = Label(toastBg.transform, "Toast", sans, 28, Color.white, TextAnchor.MiddleCenter);
            Stretch(toast.rectTransform);
            toastBg.gameObject.SetActive(false);

            // 對講機
            radio = Rect(root, "Radio");
            Place(radio, new Vector2(0, 0), new Vector2(40, 70), new Vector2(900, 132), new Vector2(0, 0));
            radioGroup = radio.gameObject.AddComponent<CanvasGroup>();
            var rb = Img(radio, "Bg", new Color(0.06f, 0.06f, 0.07f, 0.72f));
            Stretch(rb.rectTransform);
            var stripe = Img(radio, "Stripe", new Color(0.95f, 0.6f, 0.2f, 1));
            Place(stripe.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(8, 132), new Vector2(0, 0.5f));
            var nm = Label(radio, "Name", sans, 20, new Color(0.98f, 0.68f, 0.3f), TextAnchor.UpperLeft);
            Place(nm.rectTransform, new Vector2(0, 1), new Vector2(26, -12), new Vector2(600, 28), new Vector2(0, 1));
            nm.text = "對講機｜搬家公司調度　小周";
            radioText = Label(radio, "Text", sans, 28, Color.white, TextAnchor.UpperLeft);
            Place(radioText.rectTransform, new Vector2(0, 1), new Vector2(26, -44), new Vector2(850, 84), new Vector2(0, 1));
            radioText.horizontalOverflow = HorizontalWrapMode.Wrap;
            radioGroup.alpha = 0;
            chatter = gameObject.AddComponent<AudioSource>();
            chatter.clip = Lib.A("radio_chatter");
            chatter.loop = true; chatter.volume = 0; chatter.spatialBlend = 0;

            // 搬運單
            list = Rect(root, "List");
            Place(list, new Vector2(1, 1), new Vector2(-28, -24), new Vector2(470, 700), new Vector2(1, 1));
            listGroup = list.gameObject.AddComponent<CanvasGroup>();
            var paper = Img(list, "Paper", Color.white, SpriteOf("ui_paper"));
            Stretch(paper.rectTransform);
            var clip = Img(list, "Clip", new Color(0.35f, 0.36f, 0.38f));
            Place(clip.rectTransform, new Vector2(0.5f, 1), new Vector2(0, 14), new Vector2(150, 36));
            listTitle = Label(list, "Title", hand, 42, new Color(0.15f, 0.12f, 0.1f), TextAnchor.UpperLeft);
            Place(listTitle.rectTransform, new Vector2(0, 1), new Vector2(34, -40), new Vector2(400, 56), new Vector2(0, 1));
            listTitle.text = "搬運單";
            listText = Label(list, "Lines", hand, 25, new Color(0.18f, 0.15f, 0.12f), TextAnchor.UpperLeft);
            Place(listText.rectTransform, new Vector2(0, 1), new Vector2(34, -100), new Vector2(414, 560), new Vector2(0, 1));
            listText.horizontalOverflow = HorizontalWrapMode.Wrap;
            listText.lineSpacing = 1.12f;
            listText.supportRichText = true;
            var tabHint = Label(list, "Tab", sans, 18, new Color(0.3f, 0.3f, 0.3f), TextAnchor.LowerRight);
            Place(tabHint.rectTransform, new Vector2(1, 0), new Vector2(-24, 14), new Vector2(300, 24), new Vector2(1, 0));
            tabHint.text = "Tab 收起／打開";
            listGroup.alpha = 0;

            listGroup.blocksRaycasts = false;
            radioGroup.blocksRaycasts = false;
            BuildGuide();

            // 門牌夾
            pocketRow = Rect(root, "Pocket");
            Place(pocketRow, new Vector2(1, 0), new Vector2(-40, 40), new Vector2(700, 100), new Vector2(1, 0));
            pocketLabel = Label(pocketRow, "Label", sans, 20, new Color(1, 1, 1, 0.8f), TextAnchor.LowerRight);
            Place(pocketLabel.rectTransform, new Vector2(1, 1), new Vector2(0, 26), new Vector2(700, 26), new Vector2(1, 0));
            AddShadow(pocketLabel);

            fade = Img(root, "Fade", new Color(0, 0, 0, 1));
            Stretch(fade.rectTransform);
            fade.raycastTarget = false;
            BuildTitle();
            BuildPause();
            BuildHelp();
            BuildCredits();
            BuildTouch();
        }

        // ---------------------------------------------------------------- 小工具
        static RectTransform Rect(Transform p, string name)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(p, false);
            return (RectTransform)g.transform;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public static Image Img(Transform p, string name, Color c, Sprite s = null)
        {
            var r = Rect(p, name);
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = s ?? white;
            i.color = c;
            return i;
        }

        public Text Label(Transform p, string name, Font f, int size, Color c, TextAnchor a)
        {
            var r = Rect(p, name);
            var t = r.gameObject.AddComponent<Text>();
            t.font = f;
            t.fontSize = size;
            t.color = c;
            t.alignment = a;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        static void AddShadow(Text t)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.75f);
            s.effectDistance = new Vector2(2, -2);
        }

        static readonly Dictionary<string, Sprite> spriteCache = new();
        static Sprite gradient;

        /// <summary>左邊不透明、往右漸淡的橫向漸層。</summary>
        static Sprite Gradient()
        {
            if (gradient) return gradient;
            var t = new Texture2D(256, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++)
            {
                float a = Mathf.Clamp01(1.25f - x / 200f);
                a = a * a * (3 - 2 * a);
                for (int y = 0; y < 4; y++) t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            t.Apply();
            gradient = Sprite.Create(t, new Rect(0, 0, 256, 4), new Vector2(0.5f, 0.5f));
            return gradient;
        }

        public static Sprite SpriteOf(string tex)
        {
            if (spriteCache.TryGetValue(tex, out var sp) && sp != null) return sp;
            var t = Lib.T(tex);
            if (t == null) return white;
            sp = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
            spriteCache[tex] = sp;
            return sp;
        }

        public Button Btn(Transform p, string label, Vector2 pos, Vector2 size, Action click, int fs = 34, bool primary = false)
        {
            var img = Img(p, "Btn_" + label, primary ? new Color(0.95f, 0.62f, 0.22f, 0.95f) : new Color(1, 1, 1, 0.14f));
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, size);
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1);
            b.colors = cb;
            b.onClick.AddListener(() => { Sfx.Ui("ui_click"); click(); });
            var t = Label(img.transform, "T", sans, fs, primary ? new Color(0.12f, 0.08f, 0.05f) : Color.white, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform);
            t.text = label;
            return b;
        }

        void BuildGuide()
        {
            guide = Rect(root, "Dispatch");
            Place(guide, Vector2.up, new Vector2(38, -30), new Vector2(710, 120), Vector2.up);
            var bg = Img(guide, "Ink", Petrol);
            Stretch(bg.rectTransform);
            var strip = Img(guide, "Tape", Amber);
            Place(strip.rectTransform, Vector2.up, Vector2.zero, new Vector2(8, 120), Vector2.up);
            guideTitle = Label(guide, "Route", sans, 21, Amber, TextAnchor.UpperLeft);
            Place(guideTitle.rectTransform, Vector2.up, new Vector2(24, -12), new Vector2(600, 32), Vector2.up);
            guideText = Label(guide, "Action", sans, 32, Color.white, TextAnchor.UpperLeft);
            Place(guideText.rectTransform, Vector2.up, new Vector2(24, -43), new Vector2(662, 72), Vector2.up);
            guideText.resizeTextForBestFit = true;
            guideText.resizeTextMinSize = 23;
            guideText.resizeTextMaxSize = 32;
            guideText.horizontalOverflow = HorizontalWrapMode.Wrap;
            guideText.verticalOverflow = VerticalWrapMode.Truncate;
            guide.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            marker = Rect(root, "TargetTag");
            Place(marker, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(94, 39));
            var tag = Img(marker, "Tag", Petrol);
            Stretch(tag.rectTransform);
            tag.raycastTarget = false;
            markerText = Label(marker, "Pointer", sans, 22, Amber, TextAnchor.MiddleCenter);
            Stretch(markerText.rectTransform);
            stamp = Label(root, "CargoStamp", hand, 38, new Color(0.84f, 1, 0.87f), TextAnchor.MiddleCenter);
            Place(stamp.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 143), new Vector2(800, 66));
            AddShadow(stamp);
        }

        public void DeliveryStamp(string cargo)
        {
            stamp.text = "已裝車  /  " + cargo;
            stampUntil = Time.unscaledTime + 2.4f;
        }

        void UpdateGuide(Game g, bool visible)
        {
            guide.gameObject.SetActive(visible);
            stamp.enabled = visible && Time.unscaledTime < stampUntil;
            if (!visible) { marker.gameObject.SetActive(false); return; }
            if (Time.unscaledTime >= nextGuideTime)
            {
                nextGuideTime = Time.unscaledTime + 0.10f;
                var step = g.story.NextTask();
                guideText.text = step.text;
                int n = Mathf.Clamp(g.story.segment, 1, Chapters.Length);
                guideTitle.text = "搬運單   " + n.ToString("00") + " / 04     " + Chapters[n - 1];
                guideTarget = step.target;
                guideOffset = step.offset;
            }
            bool show = guideTarget && guideTarget.gameObject.activeInHierarchy;
            marker.gameObject.SetActive(show);
            if (!show) return;
            var view = g.player.cam.WorldToViewportPoint(guideTarget.position + guideOffset);
            bool edge = view.z <= 0 || view.x < 0.08f || view.x > 0.92f || view.y < 0.12f || view.y > 0.84f;
            float x = view.z <= 0 ? (view.x <= 0.5f ? 0.92f : 0.08f) : Mathf.Clamp(view.x, 0.08f, 0.92f);
            float y = edge ? 0.54f : Mathf.Clamp(view.y + 0.048f, 0.2f, 0.80f);
            bool vertical = view.z > 0 && view.x >= 0.08f && view.x <= 0.92f && (view.y < 0.12f || view.y > 0.84f);
            if (vertical) y = view.y < 0.12f ? 0.2f : 0.8f;
            marker.anchorMin = marker.anchorMax = new Vector2(x, y);
            marker.anchoredPosition = Vector2.zero;
            markerText.text = vertical ? (view.y < 0.12f ? "目標 ↓" : "目標 ↑") : edge ? (x < 0.5f ? "← 目標" : "目標 →") : "目標 ▼";
        }

        // ---------------------------------------------------------------- 標題、暫停、說明
        void BuildTitle()
        {
            var r = Rect(root, "Title");
            Stretch(r);
            title = r.gameObject;
            var g = Img(r, "Shade", new Color(0.05f, 0.04f, 0.03f, 0.35f));
            Stretch(g.rectTransform);
            var left = Img(r, "Left", new Color(0.04f, 0.03f, 0.02f, 0.7f), Gradient());
            Place(left.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(1250, 1400), new Vector2(0, 0.5f));
            var tape = Img(r, "Tape", Color.white, SpriteOf("tape_orange"));
            Place(tape.rectTransform, new Vector2(0, 0.5f), new Vector2(90, 205), new Vector2(820, 150), new Vector2(0, 0.5f));
            tape.rectTransform.localRotation = Quaternion.Euler(0, 0, 2.5f);
            var t1 = Label(r, "T1", hand, 92, new Color(0.14f, 0.09f, 0.06f), TextAnchor.MiddleLeft);
            Place(t1.rectTransform, new Vector2(0, 0.5f), new Vector2(130, 210), new Vector2(900, 120), new Vector2(0, 0.5f));
            t1.text = "退租時請把房間帶走";
            var t2 = Label(r, "T2", sans, 30, new Color(1, 0.95f, 0.88f), TextAnchor.MiddleLeft);
            Place(t2.rectTransform, new Vector2(0, 0.5f), new Vector2(136, 110), new Vector2(900, 44), new Vector2(0, 0.5f));
            t2.text = "房東說：自己的東西自己帶走。　——房間也是你的東西。";
            AddShadow(t2);
            var bs = Rect(r, "Buttons");
            Place(bs, new Vector2(0, 0.5f), new Vector2(136, -40), new Vector2(420, 300), new Vector2(0, 1));
            Btn(bs, "開始搬家", new Vector2(0, 110), new Vector2(420, 78), () => Game.I.StartGame(), 36, true);
            Btn(bs, "操作說明", new Vector2(0, 18), new Vector2(420, 64), () => help.SetActive(true), 28);
            Btn(bs, "製作名單", new Vector2(0, -60), new Vector2(420, 64), () => credits.SetActive(true), 28);
            var foot = Label(r, "Foot", sans, 20, new Color(1, 1, 1, 0.7f), TextAnchor.LowerLeft);
            Place(foot.rectTransform, new Vector2(0, 0), new Vector2(136, 40), new Vector2(1600, 60), new Vector2(0, 0));
            foot.text = "樂樂 Lele  ×  Aye Vale     /     小廢廢工廠\nGame Off 2026   ·   SHIFT";
            AddShadow(foot);
        }

        void BuildPause()
        {
            var r = Rect(root, "Pause");
            Stretch(r);
            pause = r.gameObject;
            var g = Img(r, "Shade", new Color(0, 0, 0, 0.6f));
            Stretch(g.rectTransform);
            var t = Label(r, "T", hand, 72, Color.white, TextAnchor.MiddleCenter);
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 300), new Vector2(800, 100));
            t.text = "先喘口氣";
            Btn(r, "繼續", new Vector2(0, 170), new Vector2(460, 74), () => Game.I.Resume(), 34, true);
            Btn(r, "復原上一步（Z）", new Vector2(0, 80), new Vector2(460, 62), () => { Undo.Pop(); }, 28);
            Btn(r, "操作說明", new Vector2(0, 6), new Vector2(460, 62), () => help.SetActive(true), 28);
            Btn(r, "－", new Vector2(-170, -70), new Vector2(80, 58), () => Game.I.Sens(-0.15f), 34);
            sensLabel = Label(r, "Sens", sans, 26, Color.white, TextAnchor.MiddleCenter);
            Place(sensLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(260, 58));
            Btn(r, "＋", new Vector2(170, -70), new Vector2(80, 58), () => Game.I.Sens(0.15f), 34);
            var mb = Btn(r, "音樂", new Vector2(0, -144), new Vector2(460, 62), () => Game.I.ToggleMusic(), 28);
            musicLabel = mb.GetComponentInChildren<Text>();
            Btn(r, "重新開始", new Vector2(0, -218), new Vector2(460, 62), () => Game.I.Restart(), 28);
            if (Application.platform != RuntimePlatform.WebGLPlayer && !Application.isMobilePlatform)
                Btn(r, "離開遊戲", new Vector2(0, -292), new Vector2(460, 62), () => Application.Quit(), 28);
            pause.SetActive(false);
        }

        void BuildHelp()
        {
            var r = Rect(root, "Help");
            Stretch(r);
            help = r.gameObject;
            var g = Img(r, "Shade", new Color(0, 0, 0, 0.78f));
            Stretch(g.rectTransform);
            var paper = Img(r, "Paper", Color.white, SpriteOf("ui_paper"));
            Place(paper.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1100, 820));
            var t = Label(paper.transform, "T", hand, 30, new Color(0.15f, 0.12f, 0.1f), TextAnchor.UpperLeft);
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(60, -50), new Vector2(980, 700), new Vector2(0, 1));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.lineSpacing = 1.15f;
            t.text =
                "<size=46>規則</size>\n" +
                "・門框上掛哪塊門牌，打開就是哪間房。沒掛牌的門框，後面只有它自己。\n" +
                "・一間房只有一份：換位置後，裡面的家具、紙箱、你剛放下的東西都還在。\n" +
                "・同時只有一扇門能開著。門要關著才能拆牌、換牌；拆、掛門牌要空手。\n" +
                "・門框尺寸固定。沙發只能沿著停靠點推拉，只有地上有膠帶圈的空地能轉向。\n" +
                "・把門牌插進封存盒，整間房就收進箱子裡。\n" +
                "・搬錯了沒關係：Z 復原上一步。\n\n" +
                "<size=46>操作</size>\n" +
                "WASD 移動　滑鼠或 IJKL 看　E 或左鍵 拿起／放下／開關門／拆掛門牌／握住搬運板\n" +
                "F 打開紙箱看看　Q 換一塊門牌　R 轉向（沙發、手上的東西）\n" +
                "Z 復原上一步　Tab 搬運單　Esc 暫停";
            Btn(r, "知道了", new Vector2(0, -430), new Vector2(360, 66), () => help.SetActive(false), 30, true);
            help.SetActive(false);
        }

        void BuildCredits()
        {
            var r = Rect(root, "Credits");
            Stretch(r);
            credits = r.gameObject;
            Stretch(Img(r, "Shade", new Color(0.03f, 0.06f, 0.06f, 0.9f)).rectTransform);
            var sheet = Img(r, "DispatchPaper", Color.white, SpriteOf("ui_receipt"));
            Place(sheet.rectTransform, Vector2.one * 0.5f, new Vector2(0, 34), new Vector2(900, 655));
            var ink = new Color(0.13f, 0.20f, 0.19f);
            var name = Label(sheet.transform, "Team", hand, 56, ink, TextAnchor.MiddleCenter);
            Place(name.rectTransform, Vector2.one * 0.5f, new Vector2(0, 208), new Vector2(840, 94));
            name.text = "退租搬家班 · 製作名單";
            var text = Label(sheet.transform, "People", sans, 31, ink, TextAnchor.MiddleCenter);
            Place(text.rectTransform, Vector2.one * 0.5f, new Vector2(0, -28), new Vector2(800, 420));
            text.lineSpacing = 1.3f;
            text.text = "原始企劃　樂樂 Lele\n遊戲製作　樂樂 Lele  ×  Aye Vale\n關卡設計協作　稜\n\n遊玩配樂　Home Screen Without Hurry\n樂樂的 Suno 音樂庫\n字型　Noto Sans TC · 霞鶩文楷 TC（OFL）";
            Btn(r, "返回", new Vector2(0, -348), new Vector2(320, 70), () => credits.SetActive(false), 32, true);
            credits.SetActive(false);
        }

        // ---------------------------------------------------------------- 觸控
        void BuildTouch()
        {
            var r = Rect(root, "Touch");
            Stretch(r);
            touch = r.gameObject;
            var ink = new Color(0.055f, 0.12f, 0.12f, 0.91f);
            var tape = new Color(1f, 0.73f, 0.30f, 0.98f);
            var tapeText = new Color(0.10f, 0.13f, 0.12f);
            var look = Img(r, "LookArea", new Color(0, 0, 0, 0));
            Place(look.rectTransform, new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(1150, 1080), new Vector2(1, 0.5f));
            look.gameObject.AddComponent<TouchLook>();
            var stick = Img(r, "Stick", new Color(0.055f, 0.12f, 0.12f, 0.50f));
            Place(stick.rectTransform, new Vector2(0, 0), new Vector2(230, 230), new Vector2(300, 300));
            var knob = Img(stick.transform, "Knob", new Color(0.98f, 0.89f, 0.71f, 0.85f));
            Place(knob.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120));
            var ts = stick.gameObject.AddComponent<TouchStick>();
            ts.knob = knob.rectTransform;
            void B(string key, string label, Vector2 pos, float s)
            {
                bool primary = key == "E";
                var img = Img(r, "T_" + key, primary ? tape : ink);
                Place(img.rectTransform, new Vector2(1, 0), pos, new Vector2(s, s));
                var t = Label(img.transform, "L", sans, (int)(s * 0.3f), primary ? tapeText : Color.white, TextAnchor.MiddleCenter);
                Stretch(t.rectTransform);
                t.text = label;
                var tb = img.gameObject.AddComponent<TouchButton>();
                tb.key = key;
                if (key == "F") touchStep = t;
            }
            B("E", "互動", new Vector2(-170, 200), 190);
            B("F", "看", new Vector2(-370, 140), 120);
            B("Q", "換牌", new Vector2(-370, 290), 120);
            B("R", "轉", new Vector2(-170, 400), 120);
            B("Z", "復原", new Vector2(-520, 140), 110);
            var top = Img(r, "T_Tab", ink);
            Place(top.rectTransform, new Vector2(1, 1), new Vector2(-560, -60), new Vector2(110, 80));
            var tl = Label(top.transform, "L", sans, 28, Color.white, TextAnchor.MiddleCenter); Stretch(tl.rectTransform); tl.text = "搬運單";
            top.gameObject.AddComponent<TouchButton>().key = "Tab";
            var pz = Img(r, "T_Esc", ink);
            Place(pz.rectTransform, new Vector2(1, 1), new Vector2(-680, -60), new Vector2(90, 80));
            var pl = Label(pz.transform, "L", sans, 28, Color.white, TextAnchor.MiddleCenter); Stretch(pl.rectTransform); pl.text = "Ⅱ";
            pz.gameObject.AddComponent<TouchButton>().key = "Esc";
            touch.SetActive(false);
        }

        // ---------------------------------------------------------------- 對外
        public void Toast(string s, float dur = 2.6f)
        {
            if (string.IsNullOrEmpty(s)) return;
            toast.text = s;
            toastT = dur;
            toastBg.rectTransform.sizeDelta = new Vector2(Mathf.Max(420, toast.preferredWidth + 70), 58);
            toastBg.gameObject.SetActive(true);
        }

        public void Say(string s)
        {
            lines.Enqueue(s);
            Debug.Log("MO_SAY " + s);
        }

        public bool Talking => line != null || lines.Count > 0;

        public void ClearRadio()
        {
            lines.Clear();
            line = null;
            radioGroup.alpha = 0;
            chatter.volume = 0;
        }

        public void ShowList(float sec = 5f) { listShowT = sec; }
        public void SetFade(float a, float speed = 1.5f) { fadeTarget = a; fadeSpeed = speed; }
        public void FadeNow(float a) { fadeTarget = a; fade.color = new Color(0, 0, 0, a); }

        // ---------------------------------------------------------------- 每幀
        void Update()
        {
            var g = Game.I;
            if (g == null) return;
            var w = World.I;
            var p = w != null ? w.player : null;
            bool hudOn = g.playing && !g.paused;

            // 提示
            var inter = g.inter;
            string pr = hudOn && inter ? inter.prompt : null;
            if (hudOn && g.peeking) pr = "E／F 把箱子闔上";
            prompt.text = InputX.touchMode && pr != null ? pr.Replace("E ", "互動 ").Replace("F ", "看 ").Replace("Q ", "換牌 ").Replace("R ", "轉 ").Replace("E／F", "互動／看") : pr ?? "";
            promptBg.enabled = !string.IsNullOrEmpty(prompt.text);
            if (promptBg.enabled) promptBg.rectTransform.sizeDelta = new Vector2(prompt.preferredWidth + 48, 53);
            prompt.color = inter && inter.promptOk ? Color.white : new Color(1, 1, 1, 0.7f);
            sub.text = hudOn && inter ? inter.sub ?? "" : "";
            crosshair.enabled = hudOn && !g.peeking;
            float cs = string.IsNullOrEmpty(pr) ? 7 : 12;
            crosshair.rectTransform.sizeDelta = Vector2.Lerp(crosshair.rectTransform.sizeDelta, new Vector2(cs, cs), Time.unscaledDeltaTime * 12);
            held.text = hudOn && p && p.held ? "手上：" + p.held.label + "（" + p.held.WeightLabel + "）" : "";
            grabHint.text = hudOn && p && p.grabbing ? (InputX.touchMode ? "推一步　／　轉向　／　互動 放手" : "F 推一步    WASD 自選方向    R 轉向    E 放手") : "";
            if (touchStep) touchStep.text = p && p.grabbing ? "推一步" : "看";
            var up = Undo.Peek;
            string controls = InputX.touchMode ? "左側走路 · 右側滑動轉身" : InputX.MouseLocked ? "WASD 走路 · 滑鼠轉身" : "WASD 走路 · 右鍵拖曳或 IJKL 轉身";
            undoHint.text = !hudOn ? "" : g.story.segment == 1 ? controls : up != null ? (InputX.touchMode ? "復原 · " : "Z 復原 · ") + up : "";

            // 吐司
            if (toastT > 0)
            {
                toastT -= Time.unscaledDeltaTime;
                if (toastT <= 0) toastBg.gameObject.SetActive(false);
            }

            UpdateGuide(g, hudOn && !g.peeking && g.story && g.story.started);
            UpdateRadio();
            UpdateList(hudOn);
            UpdatePocket(hudOn);

            float a = Mathf.MoveTowards(fade.color.a, fadeTarget, Time.unscaledDeltaTime * fadeSpeed);
            fade.color = new Color(0, 0, 0, a);
            fade.gameObject.SetActive(a > 0.001f);

            bool touchOn = InputX.touchMode && hudOn;
            if (touch.activeSelf != touchOn) touch.SetActive(touchOn);
            if (InputX.touchMode)
            {
                // 觸控：搬運單縮小，才不會蓋到右下的按鈕
                list.localScale = Vector3.one * 0.68f;
                radio.anchorMin = radio.anchorMax = new Vector2(0, 1);
                radio.pivot = new Vector2(0, 1);
                radio.anchoredPosition = new Vector2(38, -160);
                radio.localScale = Vector3.one * 0.78f;
            }
            if (musicLabel && g.paused) musicLabel.text = g.MusicEnabled ? "音樂　開" : "音樂　關";
            if (sensLabel) sensLabel.text = "靈敏度 " + InputX.sensitivity.ToString("0.00");
        }

        void UpdateRadio()
        {
            float dt = Time.unscaledDeltaTime;
            if (line == null && lines.Count > 0)
            {
                line = lines.Dequeue();
                lineT = 0;
                hold = 2.2f + line.Length * 0.06f;
                Sfx.Ui("radio_on", 0.7f);
                if (!chatter.isPlaying) chatter.Play();
            }
            if (line != null)
            {
                lineT += dt;
                int n = Mathf.Min(line.Length, (int)(lineT * 30));
                radioText.text = line.Substring(0, n);
                radioGroup.alpha = Mathf.MoveTowards(radioGroup.alpha, 1, dt * 5);
                chatter.volume = n < line.Length ? 0.35f * Sfx.volume : Mathf.MoveTowards(chatter.volume, 0, dt * 2);
                if (n >= line.Length)
                {
                    hold -= dt;
                    if (hold <= 0)
                    {
                        line = null;
                        if (lines.Count == 0) Sfx.Ui("radio_off", 0.5f);
                    }
                }
            }
            else
            {
                radioGroup.alpha = Mathf.MoveTowards(radioGroup.alpha, 0, dt * 2);
                chatter.volume = Mathf.MoveTowards(chatter.volume, 0, dt * 2);
                if (chatter.volume <= 0 && chatter.isPlaying) chatter.Stop();
            }
        }

        void UpdateList(bool hudOn)
        {
            var st = Story.I;
            if (st == null) return;
            var txt = st.ListText();
            if (txt != lastList)
            {
                if (!string.IsNullOrEmpty(lastList)) { listShowT = Mathf.Max(listShowT, 3.5f); Sfx.Ui("ui_page", 0.5f); }
                lastList = txt;
                listText.text = txt;
                list.sizeDelta = new Vector2(470, Mathf.Clamp(154 + listText.preferredHeight, 260, 740));
            }
            if (hudOn && InputX.checklist) { listPinned = !listPinned; Sfx.Ui("ui_page", 0.6f); }
            listShowT -= Time.unscaledDeltaTime;
            bool show = hudOn && (listPinned || listShowT > 0);
            listGroup.alpha = Mathf.MoveTowards(listGroup.alpha, show ? 1 : 0, Time.unscaledDeltaTime * 4);
        }

        void UpdatePocket(bool hudOn)
        {
            var w = World.I;
            if (w == null) return;
            var pk = w.Pocket;
            var sel = w.SelectedPlate;
            string sig = string.Join(",", pk.ConvertAll(x => x.room.id)) + "|" + (sel ? sel.room.id : "");
            if (sig != pocketSig)
            {
                pocketSig = sig;
                foreach (var c in chips) Destroy(c.gameObject);
                chips.Clear();
                float x = 0;
                for (int i = pk.Count - 1; i >= 0; i--)
                {
                    var pl = pk[i];
                    bool on = pl == sel;
                    var frame = Img(pocketRow, "Chip", on ? new Color(1f, 0.65f, 0.2f) : new Color(0, 0, 0, 0.4f));
                    float wdt = on ? 170 : 130, hgt = on ? 76 : 58;
                    Place(frame.rectTransform, new Vector2(1, 0), new Vector2(-x, 0), new Vector2(wdt, hgt), new Vector2(1, 0));
                    var face = Img(frame.transform, "Face", Color.white, SpriteOf(pl.faceMat.name));
                    var fr = face.rectTransform;
                    fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = new Vector2(4, 4); fr.offsetMax = new Vector2(-4, -4);
                    chips.Add(frame);
                    x += wdt + 12;
                }
                pocketLabel.text = pk.Count == 0 ? "" : pk.Count > 1 ? "門牌夾（Q 換一塊）" : "門牌夾";
                if (pk.Count > 0) Sfx.Ui("ui_tick", 0.4f);
            }
            pocketRow.gameObject.SetActive(hudOn);
        }

        // ---------------------------------------------------------------- 點交單
        public void ShowReceipt(Receipt.Data d)
        {
            var r = Rect(root, "Receipt");
            Stretch(r);
            receipt = r.gameObject;
            var bg = Img(r, "Bg", new Color(0.09f, 0.08f, 0.07f, 0.94f));
            Stretch(bg.rectTransform);
            // 左：最後的配置圖
            var map = Rect(r, "Map");
            Place(map, new Vector2(0.5f, 0.5f), new Vector2(-430, 20), new Vector2(860, 900));
            var mt = Label(map, "T", hand, 40, new Color(1, 0.92f, 0.8f), TextAnchor.UpperLeft);
            Place(mt.rectTransform, new Vector2(0, 1), new Vector2(20, -10), new Vector2(800, 56), new Vector2(0, 1));
            mt.text = "最後的配置";
            var area = Rect(map, "Area");
            Place(area, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(800, 780));
            Receipt.DrawMap(this, area, d);
            // 右：點交單
            var paper = Img(r, "Paper", Color.white, SpriteOf("ui_receipt"));
            Place(paper.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(400, 40), new Vector2(680, 900));
            var ink = new Color(0.14f, 0.12f, 0.1f);
            var head = Label(paper.transform, "Head", sans, 40, ink, TextAnchor.UpperCenter);
            Place(head.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(600, 56), new Vector2(0.5f, 1));
            head.text = "交屋點交單";
            var body = Label(paper.transform, "Body", sans, 24, ink, TextAnchor.UpperLeft);
            Place(body.rectTransform, new Vector2(0, 1), new Vector2(46, -118), new Vector2(595, 700), new Vector2(0, 1));
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.18f;
            body.text = d.body;
            var sign = Label(paper.transform, "Sign", hand, 30, new Color(0.2f, 0.25f, 0.55f), TextAnchor.LowerLeft);
            Place(sign.rectTransform, new Vector2(0, 0), new Vector2(46, 52), new Vector2(530, 90), new Vector2(0, 0));
            sign.text = d.sign;
            var team = Label(paper.transform, "Team", sans, 21, ink, TextAnchor.LowerLeft);
            Place(team.rectTransform, Vector2.zero, new Vector2(46, 22), new Vector2(600, 38), Vector2.zero);
            team.text = "搬家班　樂樂 Lele  ×  Aye Vale";
            // 按鈕
            Btn(r, "製作名單", new Vector2(-135, -470), new Vector2(240, 62), () => { credits.transform.SetAsLastSibling(); credits.SetActive(true); }, 26);
            Btn(r, "存成圖片", new Vector2(160, -470), new Vector2(250, 62), () => Game.I.SaveReceipt(), 26);
            Btn(r, "再搬一次", new Vector2(430, -470), new Vector2(250, 62), () => Game.I.Restart(), 26, true);
            if (Application.platform != RuntimePlatform.WebGLPlayer && !Application.isMobilePlatform)
                Btn(r, "離開", new Vector2(660, -470), new Vector2(170, 62), () => Application.Quit(), 26);
            receipt.transform.SetSiblingIndex(fade.transform.GetSiblingIndex());
        }

        public Text MapLabel(Transform p, string s, int size, Color c)
        {
            var t = Label(p, "L", hand, size, c, TextAnchor.MiddleCenter);
            t.text = s;
            return t;
        }
    }

    // ---------------------------------------------------------------- 觸控元件
    public class TouchButton : MonoBehaviour, IPointerDownHandler
    {
        public string key;
        public void OnPointerDown(PointerEventData e) { InputX.touchMode = true; InputX.Press(key); }
    }

    public class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public void OnPointerDown(PointerEventData e) => OnDrag(e);
        public void OnDrag(PointerEventData e)
        {
            var r = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out var lp);
            var v = Vector2.ClampMagnitude(lp / (r.sizeDelta.x * 0.4f), 1);
            knob.anchoredPosition = v * r.sizeDelta.x * 0.4f;
            InputX.touchMove = v;
        }
        public void OnPointerUp(PointerEventData e) { knob.anchoredPosition = Vector2.zero; InputX.touchMove = Vector2.zero; }
    }

    public class TouchLook : MonoBehaviour, IDragHandler
    {
        public void OnDrag(PointerEventData e) { InputX.touchLook += e.delta * 0.12f; }
    }
}
