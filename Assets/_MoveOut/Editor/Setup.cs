using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveOut.EditorTools
{
    /// <summary>
    /// 一鍵設定：貼圖／音效匯入參數、材質、素材清單（Resources/MoveOutLib）、主場景、Player 設定。
    ///   Unity -batchmode -projectPath … -executeMethod MoveOut.EditorTools.Setup.Run -quit
    /// </summary>
    public static class Setup
    {
        const string Root = "Assets/_MoveOut";
        const string Tex = Root + "/Art/Textures";
        const string Aud = Root + "/Art/Audio";
        const string Mat = Root + "/Art/Materials";

        [MenuItem("MoveOut/Setup Everything")]
        public static void Run()
        {
            Directory.CreateDirectory(Mat);
            Directory.CreateDirectory(Root + "/Resources");
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();
            ImportTextures();
            ImportAudio();
            var mats = MakeMaterials();
            MakeLib(mats);
            MakeScene();
            PlayerSetup();
            AssetDatabase.SaveAssets();
            Debug.Log("MO_SETUP done materials=" + mats.Count);
        }

        // ---------------------------------------------------------------- 匯入
        static void ImportTextures()
        {
            foreach (var path in Directory.GetFiles(Tex, "*.png"))
            {
                var p = path.Replace('\\', '/');
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (ti == null) continue;
                var name = Path.GetFileNameWithoutExtension(p);
                bool normal = name.EndsWith("_n");
                bool ui = name.StartsWith("ui_") || name == "icon";
                bool clamp = ui || name.StartsWith("plate_") || name == "photo" || name == "notice_sealed" || name == "address_plate" || name == "archive_label" || name == "skyline" || name == "faded_mark" || name == "circle_tape" || name == "arrow_tape";
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !normal;
                ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.mipmapEnabled = !ui;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = ui ? 1 : 4;
                ti.alphaIsTransparency = !normal;
                ti.maxTextureSize = name == "floor_wood" || name == "floor_wood_n" || name == "icon" || name == "skyline" || name == "ui_receipt" ? 1024 : 512;
                ti.textureCompression = ui || name.StartsWith("plate_") ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
        }

        static void ImportAudio()
        {
            foreach (var path in Directory.GetFiles(Aud, "*.wav"))
            {
                var p = path.Replace('\\', '/');
                var ai = (AudioImporter)AssetImporter.GetAtPath(p);
                if (ai == null) continue;
                var name = Path.GetFileNameWithoutExtension(p);
                bool longClip = name.StartsWith("amb_") || name.StartsWith("music") || name == "engine_start";
                var s = ai.defaultSampleSettings;
                s.loadType = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = longClip ? 0.55f : 0.7f;
                s.preloadAudioData = true;
                ai.defaultSampleSettings = s;
                ai.forceToMono = true;
                ai.loadInBackground = false;
                ai.SaveAndReimport();
            }
        }

        // ---------------------------------------------------------------- 材質
        class MatDef
        {
            public string name, tex, normal;
            public Color color = Color.white;
            public float smooth = 0.3f, metal;
            public Color? emission;
            public int mode; // 0 opaque 1 clip 2 transparent
            public bool unlit, twoSided;
            public float cutoff = 0.4f;
        }

        static MatDef D(string n, Color c, string tex = null, string nrm = null, float s = 0.3f, float m = 0)
            => new MatDef { name = n, color = c, tex = tex, normal = nrm, smooth = s, metal = m };

        static List<Material> MakeMaterials()
        {
            var W = Color.white;
            var defs = new List<MatDef>
            {
                D("floor", W, "floor_wood", "floor_wood_n", 0.45f),
                D("tile", W, "tile_floor", "tile_floor_n", 0.6f),
                D("balcony_tile", new Color(1f, 0.86f, 0.76f), "tile_floor", "tile_floor_n", 0.4f),
                D("wall", W, "wall_plaster", null, 0.12f),
                D("ceiling", W, "ceiling", null, 0.05f),
                D("plaster_ext", new Color(0.94f, 0.92f, 0.88f), "wall_plaster", null, 0.1f),
                D("trim", new Color(0.96f, 0.95f, 0.93f), null, null, 0.5f),
                D("door", W, "door_wood", null, 0.38f),
                D("wardrobe", W, "wardrobe_wood", null, 0.5f),
                D("lightwood", W, "light_wood", null, 0.35f),
                D("cardboard", W, "cardboard", null, 0.08f),
                D("cardboard_print", W, "cardboard_print", null, 0.08f),
                D("archive_label", W, "archive_label", null, 0.2f),
                new MatDef { name = "tape", tex = "tape_strip", smooth = 0.4f, mode = 1, cutoff = 0.3f },
                D("fabric", W, "fabric", "fabric_n", 0.08f),
                D("fabric_dark", new Color(0.55f, 0.52f, 0.5f), "fabric", "fabric_n", 0.06f),
                D("blanket", new Color(0.3f, 0.42f, 0.62f), "fabric", "fabric_n", 0.05f),
                D("towel", new Color(0.95f, 0.75f, 0.7f), "fabric", null, 0.05f),
                D("rug", W, "rug", null, 0.03f),
                D("books", W, "books_atlas", null, 0.3f),
                D("metal", W, "metal_ribbed", "metal_ribbed_n", 0.45f, 0.5f),
                D("steel", new Color(0.62f, 0.64f, 0.67f), null, null, 0.6f, 0.85f),
                D("brass", new Color(0.8f, 0.62f, 0.32f), null, null, 0.7f, 1f),
                D("black", new Color(0.06f, 0.06f, 0.07f), null, null, 0.4f),
                D("rubber", new Color(0.1f, 0.1f, 0.1f), null, null, 0.2f),
                D("paint_white", new Color(0.92f, 0.92f, 0.9f), null, null, 0.35f),
                D("alarm_red", new Color(0.78f, 0.12f, 0.1f), null, null, 0.6f),
                D("terracotta", new Color(0.74f, 0.4f, 0.26f), null, null, 0.2f),
                D("soil", new Color(0.22f, 0.15f, 0.1f), null, null, 0.05f),
                new MatDef { name = "leaf", color = new Color(0.75f, 1f, 0.75f), tex = "leaves", smooth = 0.35f, mode = 1, twoSided = true, cutoff = 0.5f },
                D("truckfloor", W, "truck_floor", null, 0.25f),
                D("concrete", W, "concrete", null, 0.1f),
                D("shutter", W, "shutter", "shutter_n", 0.45f, 0.5f),
                D("photo", W, "photo", null, 0.7f),
                D("notice", W, "notice_sealed", null, 0.05f),
                D("address", W, "address_plate", null, 0.6f, 0.3f),
                D("plate_living", W, "plate_living", null, 0.3f),
                D("plate_empty", W, "plate_empty", null, 0.3f),
                D("plate_balcony", W, "plate_balcony", null, 0.3f),
                D("plate_foyer", W, "plate_foyer", null, 0.3f),
                D("twine", new Color(0.6f, 0.48f, 0.32f), null, null, 0.1f),
                new MatDef { name = "screen", color = new Color(0.1f, 0.2f, 0.15f), smooth = 0.8f, emission = new Color(0.12f, 0.3f, 0.2f) },
                new MatDef { name = "window_glow", color = W, smooth = 0.2f, emission = new Color(1f, 0.97f, 0.92f) * 3.4f },
                new MatDef { name = "frosted", color = new Color(0.82f, 0.85f, 0.88f), smooth = 0.75f, emission = Color.black },
                new MatDef { name = "lampshade", color = new Color(0.95f, 0.9f, 0.8f), smooth = 0.1f, emission = new Color(1f, 0.75f, 0.45f) * 1.3f, twoSided = true },
                new MatDef { name = "bulb", color = new Color(1f, 0.95f, 0.85f), smooth = 0.6f, emission = new Color(1f, 0.85f, 0.6f) * 4f },
                new MatDef { name = "skylight", color = new Color(0.9f, 0.93f, 0.95f), smooth = 0.3f, emission = new Color(0.85f, 0.9f, 1f) * 1.7f },
                new MatDef { name = "curtain", tex = "curtain", smooth = 0.1f, mode = 2, twoSided = true },
                new MatDef { name = "bubble", tex = "bubble", smooth = 0.95f, mode = 2, twoSided = true },
                new MatDef { name = "faded_mark", tex = "faded_mark", color = new Color(1f, 0.98f, 0.94f, 0.5f), unlit = true, mode = 2 },
                new MatDef { name = "circle_tape", tex = "circle_tape", smooth = 0.4f, mode = 1, cutoff = 0.4f },
                new MatDef { name = "arrow", tex = "arrow_tape", color = new Color(1f, 0.85f, 0.55f, 0.9f), unlit = true, mode = 2, twoSided = true },
                new MatDef { name = "ring_red", color = new Color(1f, 0.25f, 0.2f, 0.75f), unlit = true, mode = 2, twoSided = true },
                new MatDef { name = "ghost_ok", color = new Color(0.6f, 1f, 0.7f, 0.33f), unlit = true, mode = 2 },
                new MatDef { name = "ghost_bad", color = new Color(1f, 0.4f, 0.35f, 0.33f), unlit = true, mode = 2 },
                new MatDef { name = "skyline", tex = "skyline", color = new Color(1.15f, 1.12f, 1.08f), unlit = true },
            };
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var list = new List<Material>();
            foreach (var d in defs)
            {
                var path = Mat + "/" + d.name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                var sh = d.unlit ? unlit : lit;
                if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
                m.shader = sh;
                m.shaderKeywords = new string[0];
                m.SetColor("_BaseColor", d.color);
                if (d.tex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "/" + d.tex + ".png"));
                else m.SetTexture("_BaseMap", null);
                if (!d.unlit)
                {
                    m.SetFloat("_Smoothness", d.smooth);
                    m.SetFloat("_Metallic", d.metal);
                    if (d.normal != null)
                    {
                        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "/" + d.normal + ".png"));
                        m.SetFloat("_BumpScale", 0.6f);
                        m.EnableKeyword("_NORMALMAP");
                    }
                    if (d.emission.HasValue)
                    {
                        m.SetColor("_EmissionColor", d.emission.Value);
                        m.EnableKeyword("_EMISSION");
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                }
                m.SetFloat("_Cull", d.twoSided ? 0 : 2);
                if (d.mode == 1)
                {
                    m.SetFloat("_AlphaClip", 1);
                    m.SetFloat("_Cutoff", d.cutoff);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.SetOverrideTag("RenderType", "TransparentCutout");
                    m.renderQueue = (int)RenderQueue.AlphaTest;
                }
                else if (d.mode == 2)
                {
                    m.SetFloat("_Surface", 1);
                    m.SetFloat("_Blend", 0);
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                    m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.renderQueue = (int)RenderQueue.Transparent;
                }
                else
                {
                    m.SetFloat("_Surface", 0);
                    m.SetFloat("_ZWrite", 1);
                    m.SetOverrideTag("RenderType", "Opaque");
                    m.renderQueue = -1;
                }
                EditorUtility.SetDirty(m);
                list.Add(m);
            }
            // 天空（陽台看得到）
            var skyPath = Mat + "/sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
            sky.SetFloat("_SunSize", 0.03f);
            sky.SetFloat("_AtmosphereThickness", 0.75f);
            sky.SetColor("_SkyTint", new Color(0.55f, 0.65f, 0.8f));
            sky.SetColor("_GroundColor", new Color(0.42f, 0.4f, 0.38f));
            sky.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(sky);
            AssetDatabase.SaveAssets();
            return list;
        }

        static void MakeLib(List<Material> mats)
        {
            var path = Root + "/Resources/MoveOutLib.asset";
            var lib = AssetDatabase.LoadAssetAtPath<Lib>(path);
            if (lib == null) { lib = ScriptableObject.CreateInstance<Lib>(); AssetDatabase.CreateAsset(lib, path); }
            lib.materials = mats.ToArray();
            var texNames = new[] { "ui_paper", "ui_receipt", "tape_orange", "plate_living", "plate_empty", "plate_balcony", "plate_foyer", "icon" };
            lib.textures = texNames.Select(n => AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "/" + n + ".png")).Where(t => t != null).ToArray();
            lib.clips = Directory.GetFiles(Aud, "*.wav").Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p.Replace('\\', '/'))).Where(c => c != null).ToArray();
            lib.sans = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Resources/Fonts/MO-Sans.ttf");
            lib.hand = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Resources/Fonts/MO-Hand.ttf");
            lib.skybox = AssetDatabase.LoadAssetAtPath<Material>(Mat + "/sky.mat");
            EditorUtility.SetDirty(lib);
            Debug.Log("MO_LIB materials=" + lib.materials.Length + " textures=" + lib.textures.Length + " clips=" + lib.clips.Length + " sans=" + (lib.sans != null) + " hand=" + (lib.hand != null));
        }

        static void MakeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var g = new GameObject("Game");
            g.AddComponent<Game>();
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(Mat + "/sky.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Lightmapping.bakedGI = false;
            Lightmapping.realtimeGI = false;
            var path = Root + "/Scenes/Main.unity";
            EditorSceneManager.SaveScene(scene, path);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        }

        static void PlayerSetup()
        {
            PlayerSettings.companyName = "Helion";
            PlayerSettings.productName = "退租時請把房間帶走";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.helion.taketheroom");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.helion.taketheroom");
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.memorySize = 512;
            PlayerSettings.WebGL.template = "PROJECT:MoveOut";
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.iOS, ManagedStrippingLevel.Minimal);
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.iOS.requiresFullScreen = true;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "/icon.png");
            if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            PlayerSettings.SplashScreen.showUnityLogo = false;
        }
    }
}
