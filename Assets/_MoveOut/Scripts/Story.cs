using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MoveOut
{
    /// <summary>四個段落、搬運單、對講機台詞與卡關提示。只聽 World 送來的事件，不直接改世界（除了封原房門）。</summary>
    public class Story : MonoBehaviour
    {
        public static Story I;
        public int segment = 1;
        public bool started;
        readonly HashSet<string> said = new();
        float idle;
        int hintStage;
        public bool homePacked, checkedCargo, ending;
        public bool wardrobeLivingSeen, lampDelivered;
        bool tutorialPlateTaken, enteredFoyer;
        public float lastProgress;

        World W => World.I;
        void Awake() { I = this; }

        public bool FoyerUnlocked => segment >= 4;

        void Say(string key, string text)
        {
            if (!said.Add(key)) return;
            Hud.I?.Say(text);
        }

        public void Begin()
        {
            started = true;
            Say("intro1", "調度小周呼叫。看到窗邊亮著的檯燈了嗎？今天頭一件，先搬它。");
        }

        void Progress() { idle = 0; hintStage = 0; lastProgress = Time.time; }

        // ---------------------------------------------------------------- 任務
        bool Delivered(string id)
        {
            var it = W.It(id);
            return it != null && !it.held && it.space != null && W.IsDelivered(it.space);
        }

        bool SofaDone => W.sofa != null && W.sofa.dock.space == W.truck;
        bool BalconyDone => W.S("balcony").plate.frame != null && W.S("balcony").plate.frame.kind == FrameKind.Box && W.IsDelivered(W.S("balcony"));
        bool HomeDone
        {
            get
            {
                var f = W.S("foyer").plate.frame;
                return f != null && f.kind == FrameKind.Box && W.IsDelivered(W.S("foyer"));
            }
        }

        public bool SegmentDone(int s)
        {
            switch (s)
            {
                case 1: return Delivered("lamp") && Delivered("books") && Delivered("stool");
                case 2: return SofaDone;
                case 3: return Delivered("chair") && BalconyDone;
                default: return HomeDone && checkedCargo;
            }
        }

        public string SofaInstruction()
        {
            var sofa = W.sofa;
            var dock = sofa.dock;
            var shutter = W.F("S");
            if (sofa.space == W.truck) return "沙發已上車，放開搬運板";
            if (sofa.space.id == "living" && W.S("living").plate.frame != shutter)
                return "把「客廳」門牌掛到玄關最寬的搬運門";
            if (sofa.space.id == "foyer" && !Game.I.mover.Lengthwise && W.RoomBehind(shutter) != W.S("empty"))
                return "沙發停在玄關，改把「空房」掛到搬運門";
            if (dock.canTurn && !Game.I.mover.Lengthwise)
                return InputX.touchMode ? "在膠帶圈上按「轉」，讓沙發轉九十度" : "在膠帶圈上按 R，讓沙發轉九十度";
            var next = Game.I.mover.NextDock();
            return next == null ? "放開搬運板，檢查門牌與走道" : "沙發下一站 · " + next.label;
        }

        // The label follows the current room, cargo and plate state, including undo.
        public (string text, Transform target, Vector3 offset) NextTask()
        {
            var living = W.S("living");
            var foyer = W.S("foyer");
            var player = W.player;
            var lamp = W.It("lamp");
            var mount = living.plate.frame;
            var storage = W.F("FC");
            var mouth = W.cur.mouthPose;
            (string, Transform, Vector3) Tip(string text, Transform target = null, float lift = 0) =>
                (text, target, Vector3.up * lift);
            (string, Transform, Vector3) Door(string text, Frame door, bool plaque = false) =>
                Tip(text, plaque ? door.plateAnchor : door.pose, plaque ? 0 : 1.15f);
            if (segment == 1)
            {
                if (mount == storage)
                {
                    if (!said.Contains("loop1"))
                    {
                        if (!player.held && !lamp.held) return Tip("拿起窗邊的檯燈", lamp.transform, 0.32f);
                        return Tip(storage.wantOpen ? "穿過客廳門，看看另一頭" : "轉身，打開身後的客廳門", living.mouthPose, 1.05f);
                    }
                    if (player.held) return Tip("看向一塊空地，先放下" + player.held.label);
                    if (storage.wantOpen) return Door("把儲物間門關上", storage);
                    return Door("拆下儲物間上方的「客廳」門牌", storage, true);
                }
                if (!mount)
                {
                    if (W.cur == living) return Tip("從客廳門走回玄關", living.mouthPose, 1.05f);
                    if (W.F("D1").wantOpen && W.cur == foyer) return Door("帶上原客廳門，讓調度員貼封條", W.F("D1"));
                    if (!player.held) return Door("把「客廳」掛到玄關衣櫃上", W.F("W"), true);
                }
                if (player.held)
                {
                    if (W.cur == W.truck) return Tip("對準車斗的空地，放下" + player.held.label);
                    return Tip(W.cur == foyer ? "走進貨車，把物件放上車斗" : "帶著" + player.held.label + "走出房門", mouth, 1.05f);
                }
                var item = !Delivered("lamp") ? lamp : !Delivered("books") ? W.It("books") : W.It("stool");
                if (item.space == W.cur) return Tip("找到" + item.label + "，把它搬上車", item.transform, item.size.y * 0.65f);
                if (W.cur == foyer && mount && mount.space == foyer) return Door("從" + mount.label + "進去取" + item.label, mount);
                return Tip("回玄關取下一件 · " + item.label, W.cur == W.truck ? W.F("EXIT").pose : mouth, 1.05f);
            }
            if (segment == 2)
            {
                string step = SofaInstruction();
                if (player.grabbing) return Tip(step);
                var sofa = W.sofa;
                if (sofa.space == living && mount != W.F("S"))
                {
                    if (W.cur == living) return Tip("先出客廳，到玄關換門牌", living.mouthPose, 1.05f);
                    if (W.cur == foyer && mount && mount.space == foyer) return Door("關門，取下「客廳」門牌", mount, !mount.wantOpen);
                    if (W.cur == foyer) return Door(step, W.F("S"), true);
                    return Tip("從車尾回到玄關", W.F("EXIT").pose, 1.05f);
                }
                if (sofa.space == foyer && !Game.I.mover.Lengthwise && W.RoomBehind(W.F("S")) != W.S("empty") && W.cur == foyer)
                {
                    var shutter = W.F("S");
                    if (shutter.plate) return Door("沙發留在玄關，關門並拆下搬運門的門牌", shutter, !shutter.wantOpen);
                    var emptyMount = W.S("empty").plate.frame;
                    if (emptyMount && emptyMount.space == foyer) return Door("取下側門的「空房」門牌", emptyMount, !emptyMount.wantOpen);
                    return Door("選「空房」，掛上搬運門", shutter, true);
                }
                if (sofa.gameObject.activeInHierarchy) return Tip(sofa.dock.canTurn ? "握住搬運板，在膠帶圈轉向" : "握住沙發的搬運板", sofa.transform, 0.65f);
                return Tip(step);
            }
            if (segment == 3)
            {
                if (!Delivered("chair")) return Tip("先從陽台搬出折疊椅，送上貨車");
                if (!BalconyDone) return Tip("關上陽台門，把門牌插進封存盒，再把箱子搬上車");
            }
            if (!HomeDone) return Tip("搬一只空盒上車，拆下車尾的「玄關」門牌封箱");
            return Tip("打開車上的封存盒，再看一眼你的家");
        }

        static string Box(bool done) => done ? "<color=#8a7f70>■ " : "□ ";
        static string End(bool done) => done ? "</color>" : "";

        string Line(bool done, string text) => Box(done) + text + End(done) + "\n";

        public string ListText()
        {
            if (!started || W == null) return "";
            var sb = new StringBuilder();
            sb.Append("<size=22>一、衣櫃裡的客廳</size>\n");
            sb.Append(Line(Delivered("lamp"), "檯燈 → 貨車"));
            if (lampDelivered || segment > 1)
            {
                sb.Append(Line(Delivered("books"), "書箱 → 貨車（重）"));
                sb.Append(Line(Delivered("stool"), "椅凳 → 貨車"));
            }
            if (segment >= 2)
            {
                sb.Append("<size=22>二、沙發借過一下</size>\n");
                sb.Append(Line(SofaDone, "沙發 → 貨車（轉向找膠帶圈）"));
            }
            if (segment >= 3)
            {
                sb.Append("<size=22>三、請把陽台收起來</size>\n");
                sb.Append(Line(Delivered("chair"), "折疊椅 → 貨車"));
                sb.Append(Line(BalconyDone, "陽台（整間）→ 封存盒 → 貨車"));
            }
            if (segment >= 4)
            {
                sb.Append("<size=22>四、最後一件是家</size>\n");
                int packed = W.spaces.Values.Count(s => s.IsRoom && s.id != "foyer" && W.IsDelivered(s));
                sb.Append("<color=#6b6258>○ 其他房間自選（已上車 " + packed + " 間）</color>\n");
                sb.Append(Line(HomeDone, "玄關 → 最後一只封存盒"));
                sb.Append(Line(checkedCargo, "上車前再檢查一次貨物"));
            }
            sb.Append("<size=22>順手帶走（可選）</size>\n<color=#6b6258>");
            foreach (var id in new[] { "photo", "alarm", "plant" })
            {
                var it = W.It(id);
                if (it == null) continue;
                sb.Append((Delivered(id) ? "■" : "○") + it.label + "　");
            }
            sb.Append("</color>");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- 事件
        public void Notify(string evt, string a, string b)
        {
            if (!started || ending) return;
            if (W == null) return;
            Debug.Log("MO_EVT " + evt + " " + a + " " + b);
            switch (evt)
            {
                case "loop":
                    Progress();
                    Say("loop1", "……等一下，你剛剛是不是從儲物間走出來？");
                    Say("loop2", "看一下那扇門上面的門牌。誰把「客廳」掛在客廳裡面的？");
                    break;
                case "took":
                    Progress();
                    if (b == "living" && a == "FC" && !tutorialPlateTaken)
                    {
                        tutorialPlateTaken = true;
                        Say("took1", "拆下來了。現在客廳沒掛在任何地方……那它應該會退回原本的門。再開一次客廳的門試試。");
                    }
                    if (b == "foyer")
                    {
                        Say("home1", "……原地址只剩一面牆了。");
                        Say("home2", "把「玄關」插進最後一只封存盒。");
                    }
                    break;
                case "space":
                    if (a == "foyer" && !enteredFoyer)
                    {
                        enteredFoyer = true;
                        Progress();
                        Say("foyer1", "出來了！這裡是玄關。……房東剛剛說，原來的房門今天要先收回。");
                        var d1 = W.F("D1");
                        if (d1 != null && d1.wantOpen) Say("foyer2", "麻煩把那扇門帶上。");
                    }
                    if (a == "truck") Say("truck1", "這台是我們的車。東西放車斗裡就算上車，最裡面有塊搬運板。");
                    if (a == "empty") Say("empty1", "空房。好亮。地上那個膠帶圈是我們貼的，大件家具可以在那邊轉身。");
                    if (a == "balcony") Say("balcony1", "陽台！聽得到嗎，樓下早餐店在吵。");
                    break;
                case "closed":
                    if (a == "D1") TrySeal();
                    break;
                case "hung":
                    Progress();
                    if (a == "W" && b == "living") Say("hungW", "掛上去了。打開衣櫃看看。");
                    break;
                case "opened":
                    Progress();
                    if (a == "W" && b == "living" && !wardrobeLivingSeen)
                    {
                        wardrobeLivingSeen = true;
                        Say("wardrobe1", "……整間客廳在衣櫃裡。好，很合理。");
                        if (lampDelivered) Say("roomcame", "很好，房間有跟著來，請確認房東沒有。");
                    }
                    if (b == "balcony") Say("balconyOpen", "陽台門一開，整間都亮了。");
                    break;
                case "placed":
                    Progress();
                    if (W.It(a) is Item cargo && Delivered(a)) Hud.I?.DeliveryStamp(cargo.label);
                    if (a == "lamp" && Delivered("lamp") && !lampDelivered)
                    {
                        lampDelivered = true;
                        if (wardrobeLivingSeen) Say("roomcame", "很好，房間有跟著來，請確認房東沒有。");
                        else Say("lampNoWardrobe", "檯燈收到！……客廳門牌還在你身上吧？原房門封了，裡面還有東西。把「客廳」掛到衣櫃上。");
                        Say("next1", "接下來書箱跟椅凳。書箱很重，慢慢來。");
                    }
                    break;
                case "picked":
                    Progress();
                    if (a == "books") Say("books", "聽起來很重。不用急，走慢一點沒關係。");
                    if (a == "alarm") Say("alarm", "那個鬧鐘關不掉。房東說它從上一任房客就在響了。");
                    if (a == "plant") Say("plant", "盆栽很重，但它會記得你。");
                    if (a == "photo") Say("photo", "照片帶走吧，房東不需要回憶。");
                    break;
                case "bump":
                    if (a == "sofa" && b == "W") Say("bumpW", "衣櫃有底座，搬運板過不去。最寬的門是玄關底的搬運門。");
                    else if (b == "pinch") Say("bumpPinch", "玄關太窄，沙發要直的才過得去。");
                    else if (b == "EXIT") Say("bumpExit", "貨車出口只有 1.1 公尺，沙發得直著進去。");
                    break;
                case "noturn":
                    Say("noturn", "轉向要在地上貼了膠帶圈的空地。");
                    break;
                case "sofa":
                    Progress();
                    if (a == "truck") Hud.I?.DeliveryStamp("沙發");
                    if (a == "foyer" && b == "shutter") Say("sofaFoyer", "沙發出來了。可是玄關……好像沒地方讓它轉身。");
                    if (a == "empty") Say("sofaEmpty", "沙發進空房了！借一下膠帶圈。");
                    break;
                case "turned":
                    Progress();
                    if (a == "empty") Say("turned", "轉過來了！借用空房，完美。");
                    break;
                case "packed":
                    Progress();
                    if (b == "balcony")
                    {
                        Say("packB1", "……客廳暗了一點。聽到了嗎？鳥叫跑到箱子裡了。");
                        Game.I.SetMood(true);
                    }
                    else if (b == "foyer")
                    {
                        homePacked = true;
                        Say("check1", "好。上車前，再檢查一次貨物——打開一只箱子看看。");
                    }
                    else Say("pack_" + b, "「" + W.S(b).label + "」收好了。");
                    if (b != "balcony" && !W.S("balcony").plate.frame) { }
                    break;
                case "unpacked":
                    if (b == "balcony") Game.I.SetMood(false);
                    break;
                case "peek":
                    Progress();
                    if (homePacked && HomeDone && segment >= 4 && !checkedCargo)
                    {
                        checkedCargo = true;
                        Say("checked", a == "balcony" ? "……嗯。陽台在裡面曬太陽。都在。出發囉。" : "嗯，都在。出發囉。");
                    }
                    else if (a != null) Say("peek_" + a, "箱子裡是" + W.S(a).label + "。……縮小版的，一樣的光。");
                    break;
                case "undo":
                    Say("undo", "沒事，搬家本來就會反悔。");
                    break;
                case "grab":
                    Say("grab", "握住搬運板了：推拉只能沿著停靠點，轉向要在膠帶圈上。");
                    break;
            }
        }

        void TrySeal()
        {
            var d1 = W.F("D1");
            if (d1 == null || d1.sealedShut) return;
            if (W.cur != W.S("foyer")) return;
            if (W.S("living").plate.frame != null && W.S("living").plate.frame == d1) return;
            RoomKit.SetSealed(d1, true);
            Sfx.At("tape_slap", d1.WorldCenter);
            Sfx.At("tape_long", d1.WorldCenter, 0.9f);
            Say("sealed", "原房門貼封條了。「客廳」門牌在你手上——衣櫃上面有掛勾，掛上去試試。");
        }

        // ---------------------------------------------------------------- 每幀
        void Update()
        {
            if (!started || ending || W == null || Game.I == null || !Game.I.playing) return;
            if (Game.I.paused) return;
            idle += Time.deltaTime;

            // 教學後補封原房門（玩家沒關門就直接走開）
            var d1 = W.F("D1");
            if (d1 != null && !d1.sealedShut && enteredFoyer && !d1.wantOpen && d1.open01 <= 0 && W.cur == W.S("foyer")) TrySeal();

            if (segment < 4 && SegmentDone(segment))
            {
                Sfx.Ui("ui_done", 0.7f);
                segment++;
                Hud.I?.ClearRadio();
                Progress();
                switch (segment)
                {
                    case 2:
                        Say("seg2a", "小東西搞定。換沙發。");
                        Say("seg2b", "沙發在搬運板上，可以推拉，但轉向要在地上有膠帶圈的空地。門框尺寸是固定的，你量量看。");
                        Say("seg2c", "空房的門牌在玄關的側門上，要用就拿去。");
                        break;
                    case 3:
                        Say("seg3a", "沙發上車。你是不是有點會？");
                        Say("seg3b", "房東補充：陽台也是你的。");
                        Say("seg3c", "先把陽台上的折疊椅拿出來，再把「陽台」門牌插進封存盒——整間就收走了。封存盒在玄關。");
                        break;
                    case 4:
                        Say("seg4a", "家具都齊了。剩下的房間要不要帶，你決定。掛在玄關門框上的房間，等一下會跟著玄關一起走。");
                        Say("seg4b", "最後一件是家。先把一只空箱子搬上車，然後站在貨車裡，把出口旁邊的「玄關」門牌拆下來收進去。");
                        break;
                }
                Hud.I?.ShowList(6);
            }
            if (segment >= 4 && HomeDone && checkedCargo && !ending)
            {
                ending = true;
                Game.I.BeginEnding();
            }
            Hints();
        }

        void Hint(float after, string key, string text)
        {
            if (idle > after && !said.Contains(key)) { Say(key, text); idle = 0; }
        }

        void Hints()
        {
            if (Hud.I != null && Hud.I.Talking) return;
            var living = W.S("living");
            switch (segment)
            {
                case 1:
                    if (!said.Contains("loop1")) Hint(35, "h1", "門在你後面。拿著檯燈出去就對了。");
                    else if (!tutorialPlateTaken)
                    {
                        Hint(25, "h2", "門牌在儲物間門的上方。要空手、而且門關著才拆得下來。");
                        Hint(25, "h2b", "先把檯燈放下（對著地板按 E），再拆門牌。");
                    }
                    else if (!enteredFoyer) Hint(20, "h3", "客廳的門再開一次試試。");
                    else if (living.plate.frame == null) Hint(25, "h4", "衣櫃上方有個掛勾。看著它按 E，就能掛上「客廳」。");
                    else if (!lampDelivered) Hint(40, "h5", "貨車在玄關另一頭的出口外面。");
                    else Hint(60, "h6", "書箱跟椅凳都在客廳裡。");
                    break;
                case 2:
                    Hint(60, "s2h1", "沙發要先出客廳：最寬的門是玄關底的搬運門。把「客廳」掛到搬運門上試試。");
                    if (said.Contains("s2h1")) Hint(60, "s2h2", "玄關太窄、沒有膠帶圈，沙發轉不了身。空房中間有膠帶圈。");
                    if (said.Contains("s2h2")) Hint(60, "s2h3", "沙發先停在玄關，關上搬運門，把搬運門改掛「空房」——推進去轉身，再拉出來。");
                    break;
                case 3:
                    Hint(60, "s3h1", "陽台在客廳的磨砂玻璃門後面。");
                    if (said.Contains("s3h1")) Hint(60, "s3h2", "封存盒側面有個套袋，手空著對它按 E，就能把門牌插進去。");
                    if (said.Contains("s3h2")) Hint(60, "s3h3", "陽台門牌要先從陽台門上拆下來——記得先把門關上。");
                    break;
                case 4:
                    Hint(70, "s4h1", "站在貨車裡，看出口旁邊那塊「玄關」門牌。要先有一只空的封存盒在車上。");
                    if (said.Contains("s4h1")) Hint(60, "s4h2", "收好玄關之後，對任何一只封存盒按 F 打開看看。");
                    break;
            }
        }
    }
}
