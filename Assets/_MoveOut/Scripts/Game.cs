using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MoveOut
{
    /// <summary>開機、標題、暫停、打開紙箱、結尾與點交單。</summary>
    [DefaultExecutionOrder(-100)]
    public class Game : MonoBehaviour
    {
        public static Game I;
        public static DoorAnim truckDoorAnim;
        public static readonly System.Collections.Generic.List<(Light l, float i, Color c)> suns = new();
        public static void RegisterSun(Light l) { suns.Add((l, l.intensity, l.color)); }
        Color glowBase;
        public World world;
        public Player player;
        public Interactor inter;
        public FurnitureMover mover;
        public Hud hud;
        public Story story;
        public bool playing, paused, peeking, onTitle = true, qa;
        public float ambVolume = 1f;

        ArchiveBox peekBox;
        MiniView mini;
        float peekT;
        Vector3 camFromPos;
        Quaternion camFromRot;
        AudioSource music;
        AudioSource movingMusic;
        public bool MusicEnabled { get; private set; }
        bool hadPointerLock;
        float musicTarget = 0.32f;
        Color ambSky, ambEq, ambGround;
        Color ambSky2, ambEq2, ambGround2;
        float mood, moodTarget;
        float titleT;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MO_Download(string name, string b64);
#endif

        void Awake()
        {
            I = this;
            suns.Clear();
            Application.targetFrameRate = 60;
            MusicEnabled = PlayerPrefs.GetInt("mo_music", 1) != 0;
            InputX.touchMode = Application.isMobilePlatform;
            InputX.sensitivity = PlayerPrefs.GetFloat("mo_sens", 1f);
        }

        void Start() { Setup(); }

        void Setup()
        {
            // 天花板朝下，吃到的是「地面色」：用暖色地板反光，天花板才會是白的
            ambSky = new Color(0.8f, 0.84f, 0.9f); ambEq = new Color(0.74f, 0.7f, 0.64f); ambGround = new Color(0.66f, 0.57f, 0.46f);
            ambSky2 = new Color(0.52f, 0.58f, 0.7f); ambEq2 = new Color(0.48f, 0.49f, 0.52f); ambGround2 = new Color(0.4f, 0.37f, 0.35f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            ApplyAmbient(0);
            RenderSettings.fog = false;
            if (Lib.I.skybox) RenderSettings.skybox = Lib.I.skybox;
            Sfx.Init(transform);
            Undo.Clear();

            world = new GameObject("World").AddComponent<World>();
            WorldBuilder.Build(world);
            player = Player.Create(null);
            world.player = player;
            var cd = player.cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            cd.renderShadows = true;
            BuildVolume();
            inter = player.gameObject.AddComponent<Interactor>();
            inter.p = player;
            mover = player.gameObject.AddComponent<FurnitureMover>();
            mover.p = player;
            hud = Hud.Create();
            story = gameObject.AddComponent<Story>();

            var living = world.S("living");
            world.cur = living;
            living.transform.position = Vector3.zero;
            player.SetPose(living.transform.TransformPoint(new Vector3(0.45f, 0, 3.05f)), -52f, 6f);
            world.Refresh();
            player.frozen = true;
            hud.FadeNow(1);
            hud.SetFade(0, 0.7f);
            music = gameObject.AddComponent<AudioSource>();
            music.clip = Lib.A("music_home");
            music.loop = true;
            music.volume = 0;
            music.spatialBlend = 0;
            music.playOnAwake = false;
            movingMusic = gameObject.AddComponent<AudioSource>();
            movingMusic.clip = Resources.Load<AudioClip>("Music/music_moving");
            movingMusic.playOnAwake = false;
            movingMusic.loop = true;
            movingMusic.volume = 0;
            movingMusic.spatialBlend = 0;
            if (Application.platform != RuntimePlatform.WebGLPlayer && MusicEnabled) music.Play();
#if UNITY_EDITOR || MOVEOUT_QA
            QAPilot.MaybeStart(this);
#endif
        }

        void BuildVolume()
        {
            var g = new GameObject("PostFX");
            var v = g.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 10;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            v.sharedProfile = p;
            var tm = p.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var bl = p.Add<Bloom>(true);
            bl.threshold.Override(1.0f);
            bl.intensity.Override(0.32f);
            bl.scatter.Override(0.72f);
            bl.tint.Override(new Color(1f, 0.92f, 0.82f));
            var ca = p.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.22f);
            ca.contrast.Override(8f);
            ca.saturation.Override(4f);
            var wb = p.Add<WhiteBalance>(true);
            wb.temperature.Override(7f);
            var vg = p.Add<Vignette>(true);
            vg.intensity.Override(0.24f);
            vg.smoothness.Override(0.45f);
        }

        void ApplyAmbient(float t)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(ambSky, ambSky2, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(ambEq, ambEq2, t);
            RenderSettings.ambientGroundColor = Color.Lerp(ambGround, ambGround2, t);
        }

        public void SetMood(bool balconyPacked) { moodTarget = balconyPacked ? 1 : 0; }

        // ---------------------------------------------------------------- 流程
        public void StartGame()
        {
            if (playing) return;
            onTitle = false;
            hud.title.SetActive(false);
            playing = true;
            player.frozen = false;
            musicTarget = 0;
            var lamp = world.It("lamp");
            var feet = world.S("living").transform.TransformPoint(new Vector3(-0.18f, 0.02f, 3.25f));
            var aim = lamp.col.bounds.center - (feet + Vector3.up * player.eye);
            player.SetPose(feet, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg);
            if (MusicEnabled && movingMusic.clip) movingMusic.Play();
            LockCursor();
            world.startTime = Time.time;
            story.Begin();
        }

        void LockCursor()
        {
            if (InputX.touchMode || qa) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Pause()
        {
            if (paused || !playing) return;
            paused = true;
            Time.timeScale = 0;
            hud.pause.SetActive(true);
            UnlockCursor();
        }

        public void Resume()
        {
            paused = false;
            hadPointerLock = false;
            Time.timeScale = 1;
            hud.pause.SetActive(false);
            hud.help.SetActive(false);
            LockCursor();
        }

        public void Restart()
        {
            Time.timeScale = 1;
            UnlockCursor();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void Sens(float d)
        {
            InputX.sensitivity = Mathf.Clamp(InputX.sensitivity + d, 0.25f, 3f);
            PlayerPrefs.SetFloat("mo_sens", InputX.sensitivity);
        }

        public void ToggleMusic()
        {
            MusicEnabled = !MusicEnabled;
            PlayerPrefs.SetInt("mo_music", MusicEnabled ? 1 : 0);
            if (MusicEnabled && movingMusic.clip && playing && !movingMusic.isPlaying) movingMusic.Play();
        }

        void Update()
        {
            InputX.Poll(playing && !paused && !peeking);
            mood = Mathf.MoveTowards(mood, moodTarget, Time.deltaTime * 0.35f);
            ApplyAmbient(mood);
            // 陽台收走以後：窗光變弱、偏冷，窗戶不再那麼亮
            foreach (var (l, i, c) in suns)
                if (l) { l.intensity = i * Mathf.Lerp(1f, 0.6f, mood); l.color = Color.Lerp(c, new Color(0.82f, 0.88f, 1f), mood * 0.55f); }
            var wg = Lib.M("window_glow");
            if (glowBase.maxColorComponent <= 0) glowBase = wg.GetColor("_EmissionColor");
            wg.SetColor("_EmissionColor", glowBase * Mathf.Lerp(1f, 0.7f, mood));
            float fade = Time.unscaledDeltaTime * 0.38f;
            if (music) music.volume = Mathf.MoveTowards(music.volume, MusicEnabled ? musicTarget : 0, fade);
            if (movingMusic)
            {
                float level = hud.Talking ? 0.19f : 0.34f;
                if (paused || peeking) level = 0.14f;
                movingMusic.volume = Mathf.MoveTowards(movingMusic.volume, playing && MusicEnabled ? level : 0, fade);
            }

            if (onTitle)
            {
                titleT += Time.deltaTime;
                player.yaw = -52f + Mathf.Sin(titleT * 0.12f) * 18f;
                player.pitch = 6f + Mathf.Sin(titleT * 0.09f) * 3f;
                if (musicTarget < 0.3f && titleT > 0.5f) musicTarget = 0.32f;
                if (Input.GetKeyDown(KeyCode.Escape)) { hud.credits.SetActive(false); hud.help.SetActive(false); }
                if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) && !hud.help.activeSelf && !hud.credits.activeSelf) StartGame();
                return;
            }
            if (!playing) return;
            if (InputX.pause)
            {
                if (hud.help.activeSelf) hud.help.SetActive(false);
                else if (paused) Resume();
                else Pause();
            }
            else if (!paused && !qa && !InputX.touchMode && hadPointerLock && Cursor.lockState != CursorLockMode.Locked && Application.isFocused)
            {
                Pause();
            }
            hadPointerLock = Cursor.lockState == CursorLockMode.Locked;
            if (paused) return;
            if (peeking) { UpdatePeek(); return; }
            if (InputX.undo && (mover.f == null || !mover.f.moving)) Undo.Pop();
        }

        void LateUpdate()
        {
            if (peeking && peekBox != null)
            {
                var b = peekBox.transform;
                var toPlayer = player.transform.position - b.position;
                toPlayer.y = 0;
                if (toPlayer.sqrMagnitude < 0.01f) toPlayer = -b.forward;
                toPlayer.Normalize();
                var top = b.position + Vector3.up * 0.3f;
                var pos = b.position + Vector3.up * 1.05f + toPlayer * 0.36f;
                var rot = Quaternion.LookRotation(top - pos, Vector3.up);
                float e = Mathf.SmoothStep(0, 1, Mathf.Clamp01(peekT / 0.9f));
                player.cam.transform.SetPositionAndRotation(Vector3.Lerp(camFromPos, pos, e), Quaternion.Slerp(camFromRot, rot, e));
            }
        }

        // ---------------------------------------------------------------- 打開紙箱
        public void Peek(ArchiveBox b)
        {
            if (peeking || !playing || player.held != null) return;
            peeking = true;
            peekBox = b;
            peekT = 0;
            player.frozen = true;
            camFromPos = player.cam.transform.position;
            camFromRot = player.cam.transform.rotation;
            b.wantOpen = true;
            Sfx.At("box_flap", b.transform.position);
            var r = b.Packed;
            if (r != null) mini = MiniView.Create(b, r);
            Story.I?.Notify("peek", r != null ? r.id : null, b.frame.id);
        }

        void UpdatePeek()
        {
            peekT += Time.deltaTime;
            if (peekT > 0.7f && (InputX.interact || InputX.secondary || InputX.pause)) ClosePeek(false);
            if (story.ending && peekT > 4.5f) ClosePeek(false);
        }

        public void ClosePeek(bool instant)
        {
            if (!peeking) return;
            peeking = false;
            if (peekBox)
            {
                peekBox.wantOpen = false;
                if (!instant) Sfx.At("box_flap", peekBox.transform.position, 0.7f);
            }
            if (mini) Destroy(mini.gameObject);
            player.cam.transform.localPosition = Vector3.zero;
            player.cam.transform.localRotation = Quaternion.identity;
            player.frozen = false;
            peekBox = null;
        }

        // ---------------------------------------------------------------- 結尾
        public void BeginEnding() { StartCoroutine(Ending()); }

        IEnumerator Ending()
        {
            while (peeking) yield return null;
            playing = false;
            player.frozen = true;
            mover.Release();
            yield return new WaitForSeconds(1.0f);
            var exit = world.F("EXIT");
            if (truckDoorAnim)
            {
                Sfx.At("truck_door", exit.WorldCenter, 1f, 1f, 0.5f);
                for (float t = 1; t > 0; t -= Time.deltaTime / 1.4f)
                {
                    truckDoorAnim.Set(Mathf.Clamp01(t));
                    yield return null;
                }
                truckDoorAnim.Set(0);
            }
            hud.SetFade(1, 0.8f);
            yield return new WaitForSeconds(1.4f);
            Sfx.Ui("engine_start", 0.9f);
            player.Shake(1f);
            yield return new WaitForSeconds(3.2f);
            musicTarget = 0.38f;
            if (MusicEnabled && !music.isPlaying) music.Play();
            hud.ClearRadio();
            var data = Receipt.Build(world);
            hud.ShowReceipt(data);
            hud.SetFade(0, 0.9f);
            UnlockCursor();
            Debug.Log("MO_ENDING_DONE");
        }

        public void SaveReceipt() { StartCoroutine(SaveRoutine()); }

        IEnumerator SaveRoutine()
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            var png = tex.EncodeToPNG();
            Destroy(tex);
            string name = "退租點交單_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
#if UNITY_WEBGL && !UNITY_EDITOR
            MO_Download(name, System.Convert.ToBase64String(png));
            hud.Toast("點交單已下載");
#else
            var dir = Application.persistentDataPath;
#if !UNITY_IOS && !UNITY_ANDROID
            var pics = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures);
            if (!string.IsNullOrEmpty(pics) && Directory.Exists(pics)) dir = pics;
#endif
            var path = Path.Combine(dir, name);
            File.WriteAllBytes(path, png);
            hud.Toast("已存到：" + path, 6f);
#endif
        }
    }
}
