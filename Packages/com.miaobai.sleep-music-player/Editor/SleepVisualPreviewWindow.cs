using System.Collections.Generic;
using System.IO;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using VRC.Udon;

/// <summary>
/// Apple Music 视觉升级自动化构建器与离线预览调试窗口。
/// </summary>
public class SleepVisualPreviewWindow : EditorWindow
{
    private const string PkgRoot = "Packages/com.miaobai.sleep-music-player";
    private const string FontSourcePath = PkgRoot + "/Fonts/NotoSansSC-Medium.otf";
    private const string FontAssetPath = PkgRoot + "/Fonts/NotoSansSC_SleepSDF.asset";
    private const string MatDir = PkgRoot + "/Materials";
    private const string PrefabStagePath = PkgRoot + "/Prefabs/SleepMusicStage (Lyrics & Cover Only).prefab";
    private const string PrefabAllInOnePath = PkgRoot + "/Prefabs/SleepMusicPlayer (All-in-One).prefab";
    private const string PreviewScenePath = "Assets/Scenes/SleepMusic_AppleMusicPreview.unity";
    private const string ClientSimScenePath = "Assets/Scenes/SleepMusic_ClientSimTest.unity";
    private const string VrcWorldPrefabPath = "Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCWorld.prefab";

    private float _curveDeg;
    private float _scrubSec = 6.5f;
    private SleepVisualPreviewDriver _driver;
    private TMP_FontAsset _fallbackFontAsset;

    [MenuItem("Tools/眠境音乐播放器/1. 构建 Apple Music 视觉资产并升级预制体", false, 110)]
    public static void BuildAllAndUpgradePrefabs()
    {
        TMP_FontAsset fontAsset = CreateOrUpdateFontAsset();
        if (fontAsset == null)
        {
            Debug.LogError("[眠境视觉升级] 未能生成 TMP SDF 字体资产: " + FontSourcePath);
            return;
        }

        RenderTexture cover512 = AssetDatabase.LoadAssetAtPath<RenderTexture>(MatDir + "/RT_MusicCover_512.renderTexture");
        RenderTexture coverPrev512 = CreateOrUpdateRenderTexture(MatDir + "/RT_MusicCoverPrev_512.renderTexture", 512);
        RenderTexture ambCurr = CreateOrUpdateRenderTexture(MatDir + "/RT_AmbientCurr_64.renderTexture", 64);
        RenderTexture ambPrev = CreateOrUpdateRenderTexture(MatDir + "/RT_AmbientPrev_64.renderTexture", 64);

        Material prefilterMat = CreateOrUpdateMaterial(MatDir + "/Mat_BackdropPrefilter.mat", "SleepSanctuary/GPU/BackdropPrefilter");
        Material backdropMat = CreateOrUpdateMaterial(MatDir + "/Mat_MusicAmbientBackdrop.mat", "SleepSanctuary/GPU/MusicAmbientBackdrop");
        Material cardMat = CreateOrUpdateMaterial(MatDir + "/Mat_AlbumCoverCard.mat", "SleepSanctuary/GPU/AlbumCoverCard");
        Material metaTmpMat = CreateOrUpdateMaterial(MatDir + "/Mat_LyricTMP_Meta.mat", "SleepSanctuary/GPU/TMPLyricSDF");
        Material glassCapsuleMat = CreateOrUpdateMaterial(MatDir + "/Mat_LiquidGlassUI.mat", "SleepSanctuary/GPU/LiquidGlassUI");
        Material glassPanelMat = CreateOrUpdateMaterial(MatDir + "/Mat_LiquidGlassPanel.mat", "SleepSanctuary/GPU/LiquidGlassUI");
        Material glassPillMat = CreateOrUpdateMaterial(MatDir + "/Mat_LiquidGlassPill.mat", "SleepSanctuary/GPU/LiquidGlassUI");
        Material glassThemeBtnMat = CreateOrUpdateMaterial(MatDir + "/Mat_LiquidGlassThemeBtn.mat", "SleepSanctuary/GPU/LiquidGlassUI");

        Material[] slotMats = new Material[5];
        for (int i = 0; i < 5; i++)
        {
            slotMats[i] = CreateOrUpdateMaterial(MatDir + "/Mat_LyricTMP_Slot" + i + ".mat", "SleepSanctuary/GPU/TMPLyricSDF");
        }

        ConfigureMaterials(fontAsset, cover512, coverPrev512, ambCurr, ambPrev, prefilterMat, backdropMat, cardMat, metaTmpMat, slotMats, glassCapsuleMat, glassPanelMat, glassPillMat, glassThemeBtnMat);

        UpgradePrefab(PrefabStagePath, fontAsset, cover512, coverPrev512, ambCurr, ambPrev, prefilterMat, backdropMat, cardMat, metaTmpMat, slotMats, glassCapsuleMat, glassPanelMat, glassPillMat, glassThemeBtnMat, false);
        UpgradePrefab(PrefabAllInOnePath, fontAsset, cover512, coverPrev512, ambCurr, ambPrev, prefilterMat, backdropMat, cardMat, metaTmpMat, slotMats, glassCapsuleMat, glassPanelMat, glassPillMat, glassThemeBtnMat, true);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[眠境视觉升级] 已完成 TMP SDF 字体、64x64 氛围预滤波材质、液体玻璃 UI 与两套 Prefab 升级！");
    }

    [MenuItem("Tools/眠境音乐播放器/2. 创建或打开离线视觉预览场景", false, 111)]
    public static void CreateOrOpenPreviewScene()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
        {
            AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // 确保场景存在 EventSystem，方便 Play Mode 下直接点击悬浮胶囊按钮
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        GameObject allInOnePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAllInOnePath);
        bool useAllInOne = allInOnePrefab != null && CountMissingScripts(allInOnePrefab) == 0;
        GameObject prefab = useAllInOne
            ? allInOnePrefab
            : AssetDatabase.LoadAssetAtPath<GameObject>(PrefabStagePath);
        if (prefab == null)
        {
            Debug.LogError("[眠境视觉升级] 找不到预览预制体: " + (useAllInOne ? PrefabAllInOnePath : PrefabStagePath));
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = useAllInOne ? "SleepMusicPlayer_AllInOne_Preview" : "SleepMusicStage_Preview";
        instance.transform.position = new Vector3(0f, 1.5f, 0f);
        instance.transform.rotation = Quaternion.identity;

        SleepMusicLyricsController lyricsCtrl = instance.GetComponentInChildren<SleepMusicLyricsController>(true);
        SleepMusicThemeController themeCtrl = instance.GetComponentInChildren<SleepMusicThemeController>(true);
        SleepPlayerUIController existingUiCtrl = instance.GetComponentInChildren<SleepPlayerUIController>(true);
        if (existingUiCtrl != null)
        {
            existingUiCtrl.enableAutoHideHud = false;
            existingUiCtrl.themeController = themeCtrl;
            SyncUdonProxy(existingUiCtrl);
        }

        // 先构造离线预览驱动器与液体玻璃悬浮快捷胶囊
        GameObject driverGo = new GameObject("SleepVisualPreviewDriver");
        SleepVisualPreviewDriver driver = driverGo.AddUdonSharpComponent<SleepVisualPreviewDriver>();
        driver.lyricsController = lyricsCtrl;
        driver.themeController = themeCtrl;
        driver.autoPlayOnStart = true;
        driver.initialCoverPreset = 0;

        SyncUdonProxy(driver);

        Canvas stageCanvas = lyricsCtrl != null && lyricsCtrl.musicStageRoot != null
            ? lyricsCtrl.musicStageRoot.GetComponentInParent<Canvas>(true)
            : instance.GetComponentInChildren<Canvas>(true);
        GameObject barParent = stageCanvas != null ? stageCanvas.gameObject : instance;
        SleepPlayerUIController previewUiCtrl = BuildPreviewGlassControlBar(barParent, themeCtrl, driver, useAllInOne);
        driver.uiController = previewUiCtrl != null ? previewUiCtrl : existingUiCtrl;
        if (previewUiCtrl != null) SyncUdonProxy(previewUiCtrl);
        SyncUdonProxy(driver);
        if (lyricsCtrl != null) SyncUdonProxy(lyricsCtrl);
        if (themeCtrl != null) SyncUdonProxy(themeCtrl);

        // 精准对准完整一体版（舞台大屏 + 顶部快捷胶囊 + 底部控制条 + 右侧播放列表）
        Transform stageT = lyricsCtrl != null && lyricsCtrl.musicStageRoot != null
            ? lyricsCtrl.musicStageRoot.transform
            : instance.transform;

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.035f, 0.05f, 1f);
            cam.fieldOfView = 45f;
            Bounds totalBounds = ComputeStageWorldBounds(stageT);
            if (previewUiCtrl != null)
            {
                EncapsulateRectCorners(ref totalBounds, previewUiCtrl.GetComponent<RectTransform>());
            }
            if (useAllInOne)
            {
                string[] extraPanels = { "Control Panel Root", "Main Detailed Controls", "Playlist UI" };
                Transform[] allTransforms = instance.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allTransforms.Length; i++)
                {
                    Transform t = allTransforms[i];
                    if (t == null || !t.gameObject.activeInHierarchy) continue;
                    for (int k = 0; k < extraPanels.Length; k++)
                    {
                        if (t.name == extraPanels[k])
                        {
                            EncapsulateRectCorners(ref totalBounds, t.GetComponent<RectTransform>());
                            break;
                        }
                    }
                }
            }

            float halfH = Mathf.Max(0.4f, totalBounds.size.y * 0.5f);
            float halfW = Mathf.Max(0.7f, totalBounds.size.x * 0.5f);
            float tanHalfV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distV = halfH / tanHalfV;
            float distH = halfW / (tanHalfV * Mathf.Max(0.85f, Mathf.Min(cam.aspect, 1.45f)));
            float dist = Mathf.Max(distV, distH) * 1.18f;
            Vector3 viewTarget = totalBounds.center;
            cam.transform.position = viewTarget - stageT.forward * dist;
            cam.transform.LookAt(viewTarget, Vector3.up);
        }

        // 确保全部 WorldSpace Canvas 可被鼠标点击（GraphicRaycaster + worldCamera + 关闭舞台背景遮挡）
        Canvas[] allCanvases = instance.GetComponentsInChildren<Canvas>(true);
        for (int i = 0; i < allCanvases.Length; i++)
        {
            Canvas c = allCanvases[i];
            if (c == null) continue;
            c.worldCamera = cam;
            if (c.GetComponent<GraphicRaycaster>() == null) c.gameObject.AddComponent<GraphicRaycaster>();
        }
        if (lyricsCtrl != null && lyricsCtrl.musicStageRoot != null)
        {
            Graphic[] stageGraphics = lyricsCtrl.musicStageRoot.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < stageGraphics.Length; i++)
            {
                if (stageGraphics[i] == null) continue;
                if (previewUiCtrl != null && stageGraphics[i].transform.IsChildOf(previewUiCtrl.transform)) continue;
                stageGraphics[i].raycastTarget = false;
            }
        }

        EditorSceneManager.SaveScene(scene, PreviewScenePath);
        Debug.Log("[眠境视觉升级] 离线预览场景已保存到: " + PreviewScenePath + "，点击 Play 即可直接预览全部 Apple Music 效果！");
    }

    [MenuItem("Tools/眠境音乐播放器/4. 创建 ClientSim 联机测试场景 (含 VRCWorld)", false, 113)]
    public static void CreateClientSimTestScene()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
        {
            AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        GameObject vrcWorldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VrcWorldPrefabPath);
        if (vrcWorldPrefab != null)
        {
            GameObject vrcWorld = (GameObject)PrefabUtility.InstantiatePrefab(vrcWorldPrefab, scene);
            vrcWorld.name = "VRCWorld";
            vrcWorld.transform.position = Vector3.zero;
            vrcWorld.transform.rotation = Quaternion.identity;
        }
        else
        {
            Debug.LogWarning("[眠境视觉升级] 未找到 VRCWorld 预制体: " + VrcWorldPrefabPath + "，请确认已安装 VRChat Worlds SDK。");
        }

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "ClientSim_Floor";
        floor.transform.position = Vector3.zero;
        floor.transform.localScale = new Vector3(4f, 1f, 4f);
        Renderer floorRenderer = floor.GetComponent<Renderer>();
        if (floorRenderer != null && floorRenderer.sharedMaterial != null)
        {
            Material darkFloor = new Material(floorRenderer.sharedMaterial);
            darkFloor.color = new Color(0.06f, 0.07f, 0.09f, 1f);
            floorRenderer.sharedMaterial = darkFloor;
        }

        GameObject allInOnePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAllInOnePath);
        GameObject prefab = (allInOnePrefab != null && CountMissingScripts(allInOnePrefab) == 0)
            ? allInOnePrefab
            : AssetDatabase.LoadAssetAtPath<GameObject>(PrefabStagePath);
        if (prefab == null)
        {
            Debug.LogError("[眠境视觉升级] 找不到播放器预制体: " + PrefabAllInOnePath);
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = "SleepMusicPlayer_ClientSim";
        instance.transform.position = new Vector3(0f, 1.85f, 4.5f);
        instance.transform.rotation = Quaternion.identity;

        Camera cam = Camera.main;
        Canvas[] allCanvases = instance.GetComponentsInChildren<Canvas>(true);
        for (int i = 0; i < allCanvases.Length; i++)
        {
            Canvas c = allCanvases[i];
            if (c == null) continue;
            c.worldCamera = cam;
            if (c.GetComponent<GraphicRaycaster>() == null) c.gameObject.AddComponent<GraphicRaycaster>();
        }

        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.035f, 0.05f, 1f);
            cam.transform.position = new Vector3(0f, 1.6f, 0f);
            cam.transform.LookAt(instance.transform.position, Vector3.up);
        }

        EditorSceneManager.SaveScene(scene, ClientSimScenePath);
        Debug.Log("[眠境视觉升级] ClientSim 联机测试场景已保存到: " + ClientSimScenePath + "（含 VRCWorld 与 PlayerData 持久化就绪）");
    }

    [MenuItem("Tools/眠境音乐播放器/3. 打开 Apple Music 视觉离线预览面板", false, 112)]
    public static void ShowWindow()
    {
        GetWindow<SleepVisualPreviewWindow>("Apple Music 视觉预览");
    }

    private void OnEnable()
    {
        FindDriver();
    }

    private void FindDriver()
    {
        if (_driver == null) _driver = FindObjectOfType<SleepVisualPreviewDriver>(true);
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("眠境音乐 · Apple Music 极致视觉调试", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("构建资产并升级预制体", GUILayout.Height(26))) BuildAllAndUpgradePrefabs();
        if (GUILayout.Button("打开离线预览场景", GUILayout.Height(26))) CreateOrOpenPreviewScene();
        if (GUILayout.Button("打开 ClientSim 场景", GUILayout.Height(26))) CreateClientSimTestScene();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("多语言 Fallback 字体扩展 (日/韩/生僻字)", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        _fallbackFontAsset = (TMP_FontAsset)EditorGUILayout.ObjectField(_fallbackFontAsset, typeof(TMP_FontAsset), false);
        if (GUILayout.Button("一键绑定 Fallback 字体", GUILayout.Width(170)))
        {
            BindFallbackFont(_fallbackFontAsset);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("请先点击上方「打开离线预览场景」，再按 Unity 顶部 Play 按钮进入运行模式即可实时试看全部封面、主题与景深歌词效果。", MessageType.Info);
            return;
        }

        FindDriver();
        if (_driver == null)
        {
            EditorGUILayout.HelpBox("当前场景未找到 SleepVisualPreviewDriver。", MessageType.Warning);
            return;
        }

        EditorGUILayout.LabelField("1. 视觉主题切换与省电降载 (四套主题 + Quest 模式)", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("眠境暗夜 (护眼)")) SendDriverEvent("SetThemeDark");
        if (GUILayout.Button("鲜艳果味 (原生)")) SendDriverEvent("SetThemeVivid");
        if (GUILayout.Button("封面自适应 (流光)")) SendDriverEvent("SetThemeAdaptive");
        if (GUILayout.Button("极暗微光 (助眠)")) SendDriverEvent("SetThemeSleep");
        EditorGUILayout.EndHorizontal();
        if (GUILayout.Button("切换 Quest / 省电降载模式", GUILayout.Height(22))) SendDriverEvent("TogglePerformanceMode");

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("2. 切换测试封面 (验证融色与防重影)", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("暖琥珀日落")) SendDriverEvent("LoadCover0");
        if (GUILayout.Button("极光靛蓝")) SendDriverEvent("LoadCover1");
        if (GUILayout.Button("高对比白字测试")) SendDriverEvent("LoadCover2");
        if (GUILayout.Button("果味霓虹")) SendDriverEvent("LoadCover3");
        if (GUILayout.Button("无封面黑胶")) SendDriverEvent("LoadCover4");
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("3. 播放态、纯音乐与间奏测试", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("播放 / 暂停 (缩放)")) SendDriverEvent("TogglePlayPause");
        if (GUILayout.Button("纯音乐居中黑胶")) SendDriverEvent("ToggleInstrumental");
        if (GUILayout.Button("前奏呼吸点 (0.5s)")) SendDriverEvent("SeekIntroDots");
        if (GUILayout.Button("主歌扫光 (9.5s)")) SendDriverEvent("SeekChorus");
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();
        _scrubSec = EditorGUILayout.Slider("跳转时间 (秒)", _scrubSec, 0f, 23.5f);
        if (GUILayout.Button("跳转", GUILayout.Width(60)))
        {
            SetDriverVar("inspectorSeekSec", _scrubSec);
            SendDriverEvent("ApplyInspectorSeek");
        }
        EditorGUILayout.EndHorizontal();

        float nextCurve = EditorGUILayout.Slider("曲面屏弧度 (°)", _curveDeg, -45f, 65f);
        if (Mathf.Abs(nextCurve - _curveDeg) > 0.1f)
        {
            _curveDeg = nextCurve;
            SetDriverVar("inspectorCurveDeg", _curveDeg);
            SendDriverEvent("ApplyInspectorCurve");
        }
    }

    private void SendDriverEvent(string eventName)
    {
        if (_driver == null) return;
        UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(_driver);
        if (backing != null) backing.SendCustomEvent(eventName);
    }

    private void SetDriverVar(string varName, object value)
    {
        if (_driver == null) return;
        UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(_driver);
        if (backing != null) backing.SetProgramVariable(varName, value);
    }

    private static void BindFallbackFont(TMP_FontAsset fallback)
    {
        if (fallback == null)
        {
            Debug.LogWarning("[眠境视觉升级] 请先拖入一个日文/韩文/生僻字 TMP_FontAsset，再点击绑定。");
            return;
        }
        TMP_FontAsset mainFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (mainFont == null)
        {
            Debug.LogError("[眠境视觉升级] 未找到主字体资产: " + FontAssetPath);
            return;
        }
        if (mainFont.fallbackFontAssetTable == null)
        {
            mainFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
        }
        if (!mainFont.fallbackFontAssetTable.Contains(fallback))
        {
            mainFont.fallbackFontAssetTable.Add(fallback);
            EditorUtility.SetDirty(mainFont);
            AssetDatabase.SaveAssets();
            Debug.Log("[眠境视觉升级] 已成功将 Fallback 字体绑定至 NotoSansSC_SleepSDF: " + fallback.name);
        }
        else
        {
            Debug.Log("[眠境视觉升级] Fallback 字体已存在于 NotoSansSC_SleepSDF 表中: " + fallback.name);
        }
    }

    private static TMP_FontAsset CreateOrUpdateFontAsset(bool forceRebuild = false)
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (existing != null)
        {
            if (!forceRebuild && existing.atlasWidth >= 2048)
            {
                EnsureFontFallbackShader(existing);
                return existing;
            }
            AssetDatabase.DeleteAsset(FontAssetPath);
        }

        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(FontSourcePath);
        if (sourceFont == null) return null;

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            sourceFont,
            48,
            7,
            GlyphRenderMode.SDFAA,
            2048,
            2048,
            AtlasPopulationMode.Dynamic,
            true);

        if (fontAsset == null) return null;
        fontAsset.name = "NotoSansSC_SleepSDF";

        AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
        if (fontAsset.atlasTexture != null)
        {
            fontAsset.atlasTexture.name = "NotoSansSC_SleepSDF Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
        }
        if (fontAsset.material != null)
        {
            fontAsset.material.name = "NotoSansSC_SleepSDF Material";
            EnsureFontFallbackShader(fontAsset);
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        }

        // 预烘焙常用高频汉字、ASCII 与全部 UI/演示字符至单张 2048 图集，彻底消除运行期 SubMeshUI 溢出与卡顿
        string seedChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,!?:;-_'\"()[]{}/+*#·♪●—~" +
                           "平面曲面切换测试封面播放暂停主题眠境暗夜鲜艳果味自适应静享此刻纯音乐正在加载缓冲同步进度错误" +
                           "潮汐轻吻着夜幕的边缘星光穿过玻璃在房间漫延把所有喧嚣都放进梦里面听风写下诗篇此刻世界安静得像一张唱片微光里我们慢慢闭上双眼极光之海文字防重影霓虹黑胶" +
                           "的一是在不了有和人这中大为上个国我以要他时来用们生到作地于出就分对成会可主发年动同工也能下过子说产种面而方后多定行学法所民得经十三之进着等部度家电力里如水化高自二理起小物现实加量都两体制机当使点从业本去把性好应开它合还因由其些然前外天政四日那社义事平形相全表间样与关各重新线内数正心反你明看原又么利比或但质气第向道命此变条只没结解问意建月公无系军很情者最立代想已通并提直题党程展五果料象员革位入常文总次品式活设及管特件长求老头基资边流路级少图山统接知较将组见计别她手角期根论运农指几九区强放决西被干做必战先回则任取据处队南给色光门即保治北造百规热领七海口东导器压志世金增争济阶油思术极交受联什认六共权收证改清己美再采转更单风切打白教速花带安场身车例真务具万每目至达走积示议声报斗完类八离华名确才科张信马节话米整空元况今集温传土许步群广石记需段研界拉林律叫且究观越织装影算低持音众书布复容儿须际商非验连断深难近矿千周委素技备半办青省列习响约支般史感劳便团往酸历市克何除消构府称太准精值号率族维划选标写存候毛亲快效斯院查江型眼王按格养易置派层片始却专状育厂京识适属圆包火住调满县局照参红细引听该铁价严";
        fontAsset.TryAddCharacters(seedChars);

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
    }

    private static void EnsureFontFallbackShader(TMP_FontAsset fontAsset)
    {
        if (fontAsset == null || fontAsset.material == null) return;
        Shader lyricShader = Shader.Find("SleepSanctuary/GPU/TMPLyricSDF");
        if (lyricShader != null) fontAsset.material.shader = lyricShader;
        fontAsset.material.renderQueue = 3002;
        fontAsset.material.SetFloat("_IsActive", 0f);
        fontAsset.material.SetFloat("_BlurSoftness", 0f);
        fontAsset.material.SetFloat("_FadeTopY", 9999f);
        fontAsset.material.SetFloat("_FadeBottomY", -9999f);
        fontAsset.material.SetFloat("_WeightOffset", 0.02f);
        fontAsset.material.SetFloat("_TextureWidth", fontAsset.atlasWidth);
        fontAsset.material.SetFloat("_TextureHeight", fontAsset.atlasHeight);
        if (fontAsset.atlasTexture != null) fontAsset.material.SetTexture("_MainTex", fontAsset.atlasTexture);
    }

    private static RenderTexture CreateOrUpdateRenderTexture(string path, int size)
    {
        RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
        if (rt == null)
        {
            rt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            rt.name = Path.GetFileNameWithoutExtension(path);
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.filterMode = FilterMode.Bilinear;
            rt.useMipMap = false;
            rt.autoGenerateMips = false;
            AssetDatabase.CreateAsset(rt, path);
        }
        return rt;
    }

    private static Material CreateOrUpdateMaterial(string path, string shaderName)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError("[眠境视觉升级] 找不到 Shader: " + shaderName);
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void ConfigureMaterials(
        TMP_FontAsset fontAsset,
        RenderTexture cover512,
        RenderTexture coverPrev512,
        RenderTexture ambCurr,
        RenderTexture ambPrev,
        Material prefilterMat,
        Material backdropMat,
        Material cardMat,
        Material metaTmpMat,
        Material[] slotMats,
        Material glassCapsuleMat,
        Material glassPanelMat,
        Material glassPillMat,
        Material glassThemeBtnMat)
    {
        if (prefilterMat != null)
        {
            prefilterMat.SetTexture("_MainTex", cover512);
            prefilterMat.SetFloat("_BlurRadius", 0.28f);
        }

        if (backdropMat != null)
        {
            backdropMat.renderQueue = 2998;
            backdropMat.SetTexture("_MainTex", ambCurr);
            backdropMat.SetTexture("_PrevTex", ambPrev);
            backdropMat.SetFloat("_Crossfade", 1f);
            backdropMat.SetFloat("_DimFactor", 0.38f);
            backdropMat.SetFloat("_SatBoost", 1.35f);
            backdropMat.SetFloat("_BrightLift", 0.08f);
            backdropMat.SetFloat("_GlowIntensity", 0.22f);
            backdropMat.SetFloat("_GrainAmount", 0.002f);
            backdropMat.SetFloat("_AudioLinkIntensity", 0.55f);
            backdropMat.SetFloat("_PerformanceMode", 0f);
        }

        if (cardMat != null)
        {
            cardMat.renderQueue = 2999;
            cardMat.SetTexture("_MainTex", cover512);
            cardMat.SetTexture("_PrevMainTex", coverPrev512);
            cardMat.SetTexture("_AmbientTex", ambCurr);
            cardMat.SetTexture("_PrevAmbientTex", ambPrev);
            cardMat.SetFloat("_Crossfade", 1f);
            cardMat.SetFloat("_BacklightIntensity", 0.85f);
            cardMat.SetFloat("_SpecularIntensity", 0.22f);
            cardMat.SetFloat("_AudioLinkIntensity", 0.55f);
            cardMat.SetFloat("_PerformanceMode", 0f);
        }

        Texture atlasTex = fontAsset.atlasTexture;
        for (int i = 0; i < slotMats.Length; i++)
        {
            Material m = slotMats[i];
            if (m == null) continue;
            m.renderQueue = 3002;
            m.SetTexture("_MainTex", atlasTex);
            m.SetTexture("_ThemeTex", ambCurr);
            m.SetTexture("_PrevThemeTex", ambPrev);
            m.SetFloat("_Crossfade", 1f);
            m.SetFloat("_HasCover", 0f);
            m.SetFloat("_PerformanceMode", 0f);
            m.SetFloat("_TextureWidth", fontAsset.atlasWidth);
            m.SetFloat("_TextureHeight", fontAsset.atlasHeight);
            m.SetFloat("_IsActive", i == 2 ? 1f : 0f);
            m.SetFloat("_Sweep", i == 2 ? 0f : 0f);
            m.SetFloat("_BlurSoftness", i == 2 ? 0f : ((i == 1 || i == 3) ? 0.20f : 0.38f));
            m.SetFloat("_FadeTopY", 480f);
            m.SetFloat("_FadeBottomY", -480f);
            m.SetFloat("_FadeRange", 140f);
            m.SetFloat("_WeightOffset", i == 2 ? 0.03f : 0.0f);
        }

        if (metaTmpMat != null)
        {
            metaTmpMat.renderQueue = 3002;
            metaTmpMat.SetTexture("_MainTex", atlasTex);
            metaTmpMat.SetTexture("_ThemeTex", ambCurr);
            metaTmpMat.SetTexture("_PrevThemeTex", ambPrev);
            metaTmpMat.SetFloat("_Crossfade", 1f);
            metaTmpMat.SetFloat("_HasCover", 0f);
            metaTmpMat.SetFloat("_TextureWidth", fontAsset.atlasWidth);
            metaTmpMat.SetFloat("_TextureHeight", fontAsset.atlasHeight);
            metaTmpMat.SetFloat("_IsActive", 0f);
            metaTmpMat.SetFloat("_BlurSoftness", 0f);
            metaTmpMat.SetFloat("_FadeTopY", 9999f);
            metaTmpMat.SetFloat("_FadeBottomY", -9999f);
            metaTmpMat.SetFloat("_WeightOffset", 0.02f);
            metaTmpMat.SetFloat("_PerformanceMode", 0f);
        }

        ConfigureGlassMat(glassCapsuleMat, new Vector4(1460f, 310f, 72f, 0f), ambCurr, ambPrev);
        ConfigureGlassMat(glassPanelMat, new Vector4(520f, 840f, 34f, 0f), ambCurr, ambPrev);
        ConfigureGlassMat(glassPillMat, new Vector4(1340f, 84f, 36f, 0f), ambCurr, ambPrev);
        ConfigureGlassMat(glassThemeBtnMat, new Vector4(210f, 48f, 22f, 0f), ambCurr, ambPrev);
    }

    private static void ConfigureGlassMat(Material mat, Vector4 rectSize, RenderTexture ambCurr, RenderTexture ambPrev)
    {
        if (mat == null) return;
        mat.SetVector("_RectSize", rectSize);
        mat.SetTexture("_ThemeTex", ambCurr);
        mat.SetTexture("_PrevThemeTex", ambPrev);
        mat.SetFloat("_Crossfade", 1f);
        mat.SetFloat("_HasCover", 0f);
        mat.SetColor("_TintColor", new Color(0.08f, 0.09f, 0.12f, 0.76f));
        mat.SetColor("_BorderColor", new Color(1.0f, 0.96f, 0.90f, 0.24f));
        mat.SetColor("_HighlightColor", new Color(1.0f, 0.95f, 0.88f, 0.42f));
    }

    private static void UpgradePrefab(
        string prefabPath,
        TMP_FontAsset fontAsset,
        RenderTexture cover512,
        RenderTexture coverPrev512,
        RenderTexture ambCurr,
        RenderTexture ambPrev,
        Material prefilterMat,
        Material backdropMat,
        Material cardMat,
        Material metaTmpMat,
        Material[] slotMats,
        Material glassCapsuleMat,
        Material glassPanelMat,
        Material glassPillMat,
        Material glassThemeBtnMat,
        bool isAllInOne)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
        {
            Debug.LogWarning("[眠境视觉升级] 跳过不存在的 Prefab: " + prefabPath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            int missingScripts = 0;
            Component[] allComps = root.GetComponentsInChildren<Component>(true);
            for (int i = 0; i < allComps.Length; i++)
            {
                if (allComps[i] == null) missingScripts++;
            }
            if (missingScripts > 0)
            {
                Debug.LogWarning("[眠境视觉升级] 已无损跳过包含 " + missingScripts + " 个外部播放器 Missing Script 的预制体（例如尚未安装 VizVid 时的 All-in-One，避免破坏其内部绑定）: " + prefabPath);
                return;
            }

            SleepMusicLyricsController ctrl = root.GetComponentInChildren<SleepMusicLyricsController>(true);
            if (ctrl == null)
            {
                Debug.LogWarning("[眠境视觉升级] Prefab 内未找到 SleepMusicLyricsController: " + prefabPath);
                return;
            }

            // 1. 确保挂载 SleepMusicThemeController
            Transform hostT = ctrl.musicStageRoot != null ? ctrl.musicStageRoot.transform : ctrl.transform;
            SleepMusicThemeController themeCtrl = root.GetComponentInChildren<SleepMusicThemeController>(true);
            if (themeCtrl == null) themeCtrl = hostT.gameObject.AddUdonSharpComponent<SleepMusicThemeController>();

            themeCtrl.prefilterMat = prefilterMat;
            themeCtrl.ambientCurrRT = ambCurr;
            themeCtrl.ambientPrevRT = ambPrev;
            themeCtrl.ambientBackdropMat = backdropMat;
            themeCtrl.albumCardMat = cardMat;
            themeCtrl.lyricSlotMats = slotMats;
            themeCtrl.metaTextMat = metaTmpMat;
            themeCtrl.liquidGlassMats = isAllInOne
                ? new Material[] { glassCapsuleMat, glassPanelMat, glassPillMat, glassThemeBtnMat }
                : new Material[0];

            ctrl.themeController = themeCtrl;
            ctrl.ambientBackdropMat = backdropMat;
            ctrl.albumCardMat = cardMat;
            ctrl.coverRenderTarget = cover512;
            ctrl.prevCoverRenderTarget = coverPrev512;
            ctrl.lyricSlotMats = slotMats;
            ctrl.metaTmpMat = metaTmpMat;
            ctrl.tmpDefaultFallbackMat = fontAsset.material;
            ctrl.curvedTextMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Mat_CurvedUIText.mat");

            // 2. 将舞台上的 UGUI Text 升级为 TextMeshProUGUI（幂等：二次运行也会按节点名找回并刷新 TMP）
            Transform stageRootT = ctrl.musicStageRoot != null ? ctrl.musicStageRoot.transform : null;
            if (ctrl.songTitleTMP == null && stageRootT != null) { Transform t = stageRootT.Find("Txt_SongTitle"); if (t != null) ctrl.songTitleTMP = t.GetComponent<TMP_Text>(); }
            ctrl.songTitleTMP = UpgradeOrRefreshTMP(ctrl.songTitleText, ctrl.songTitleTMP, fontAsset, metaTmpMat, TextAlignmentOptions.Center);
            ctrl.songTitleText = null;

            if (ctrl.songArtistTMP == null && stageRootT != null) { Transform t = stageRootT.Find("Txt_SongArtist"); if (t != null) ctrl.songArtistTMP = t.GetComponent<TMP_Text>(); }
            ctrl.songArtistTMP = UpgradeOrRefreshTMP(ctrl.songArtistText, ctrl.songArtistTMP, fontAsset, metaTmpMat, TextAlignmentOptions.Center);
            ctrl.songArtistText = null;

            if (ctrl.statusBadgeTMP == null && stageRootT != null) { Transform t = stageRootT.Find("Txt_StatusBadge"); if (t != null) ctrl.statusBadgeTMP = t.GetComponent<TMP_Text>(); }
            ctrl.statusBadgeTMP = UpgradeOrRefreshTMP(ctrl.statusBadgeText, ctrl.statusBadgeTMP, fontAsset, metaTmpMat, TextAlignmentOptions.Center);
            ctrl.statusBadgeText = null;

            if (ctrl.activeTranslationTMP == null && stageRootT != null) { Transform t = stageRootT.Find("LyricTranslation_Active"); if (t != null) ctrl.activeTranslationTMP = t.GetComponent<TMP_Text>(); }
            ctrl.activeTranslationTMP = UpgradeOrRefreshTMP(ctrl.activeTranslationText, ctrl.activeTranslationTMP, fontAsset, metaTmpMat, TextAlignmentOptions.MidlineLeft);
            ctrl.activeTranslationText = null;

            int lineCount = 0;
            if (ctrl.lyricLineTexts != null) lineCount = Mathf.Max(lineCount, ctrl.lyricLineTexts.Length);
            if (ctrl.lyricLineTMPs != null) lineCount = Mathf.Max(lineCount, ctrl.lyricLineTMPs.Length);
            if (lineCount > 0)
            {
                TMP_Text[] tmpLines = new TMP_Text[lineCount];
                for (int i = 0; i < lineCount; i++)
                {
                    Material sm = (i < slotMats.Length) ? slotMats[i] : slotMats[0];
                    Text leg = (ctrl.lyricLineTexts != null && i < ctrl.lyricLineTexts.Length) ? ctrl.lyricLineTexts[i] : null;
                    TMP_Text curTmp = (ctrl.lyricLineTMPs != null && i < ctrl.lyricLineTMPs.Length) ? ctrl.lyricLineTMPs[i] : null;
                    if (curTmp == null && ctrl.musicStageRoot != null)
                    {
                        Transform lineT = ctrl.musicStageRoot.transform.Find("LyricLine_" + i);
                        if (lineT != null) curTmp = lineT.GetComponent<TMP_Text>();
                    }
                    tmpLines[i] = UpgradeOrRefreshTMP(leg, curTmp, fontAsset, sm, TextAlignmentOptions.MidlineLeft);
                    if (ctrl.lyricLineTexts != null && i < ctrl.lyricLineTexts.Length) ctrl.lyricLineTexts[i] = null;
                }
                ctrl.lyricLineTMPs = tmpLines;
            }

            // 3. 创建间奏呼吸三点对象
            if (ctrl.musicStageRoot != null)
            {
                Transform existingDots = ctrl.musicStageRoot.transform.Find("InterludeDots");
                GameObject dotsGo = existingDots != null ? existingDots.gameObject : new GameObject("InterludeDots", typeof(RectTransform));
                if (existingDots == null)
                {
                    dotsGo.transform.SetParent(ctrl.musicStageRoot.transform, false);
                }
                TextMeshProUGUI dotsTmp = dotsGo.GetComponent<TextMeshProUGUI>();
                if (dotsTmp == null) dotsTmp = dotsGo.AddComponent<TextMeshProUGUI>();
                dotsTmp.font = fontAsset;
                dotsTmp.fontSharedMaterial = metaTmpMat;
                dotsTmp.alignment = TextAlignmentOptions.MidlineLeft;
                dotsTmp.color = new Color(1f, 1f, 1f, 0.85f);
                dotsTmp.raycastTarget = false;
                dotsTmp.enableWordWrapping = false;
                dotsTmp.text = "";
                dotsGo.SetActive(false);
                ctrl.interludeDotsTMP = dotsTmp;

                // 同步替换背景与封面 RawImage 材质引用，并确保曲面细分网格与分割线绑定完整（杜绝曲面错层）
                Mesh quadSubdiv = AssetDatabase.LoadAssetAtPath<Mesh>(MatDir + "/QuadSubdiv32.asset");
                Transform bgT = ctrl.musicStageRoot.transform.Find("GPU_AmbientBackdrop");
                if (bgT != null)
                {
                    RawImage bgImg = bgT.GetComponent<RawImage>();
                    if (bgImg != null)
                    {
                        bgImg.texture = ambCurr;
                        bgImg.material = backdropMat;
                        ctrl.flatBackdropImage = bgImg;
                    }
                }
                Transform cardT = ctrl.musicStageRoot.transform.Find("GPU_AlbumCoverCard");
                if (cardT != null)
                {
                    RawImage cardImg = cardT.GetComponent<RawImage>();
                    if (cardImg != null)
                    {
                        cardImg.texture = cover512;
                        cardImg.material = cardMat;
                        ctrl.flatCoverImage = cardImg;
                    }
                }

                Transform divT = ctrl.musicStageRoot.transform.Find("Divider_Vertical");
                if (divT != null && ctrl.curvedTextMat != null)
                {
                    Image divImg = divT.GetComponent<Image>();
                    if (divImg != null) divImg.material = ctrl.curvedTextMat;
                }

                if (quadSubdiv != null)
                {
                    float zScale = Mathf.Max(0.0001f, Mathf.Abs(ctrl.musicStageRoot.transform.lossyScale.z));
                    float coverLocalZ = -0.003f / zScale;
                    ctrl.curvedBackdropRenderer = EnsureCurvedQuadMesh(ctrl.musicStageRoot.transform, "CurvedBackdropMesh", quadSubdiv, backdropMat, 0f);
                    ctrl.curvedCoverRenderer = EnsureCurvedQuadMesh(ctrl.musicStageRoot.transform, "CurvedCoverMesh", quadSubdiv, cardMat, coverLocalZ);
                }
            }

            // 4. All-in-One 胶囊控制栏升级为液体玻璃 + CanvasGroup 缓动 + 主题切换按钮
            if (isAllInOne)
            {
                SleepPlayerUIController uiCtrl = root.GetComponentInChildren<SleepPlayerUIController>(true);
                if (uiCtrl != null)
                {
                    uiCtrl.themeController = themeCtrl;

                    Transform mainUIT = uiCtrl.transform.parent;
                    if (mainUIT != null)
                    {
                        Image capImg = mainUIT.GetComponent<Image>();
                        if (capImg != null) capImg.material = glassCapsuleMat;
                        CanvasGroup rootCg = mainUIT.GetComponent<CanvasGroup>();
                        if (rootCg == null) rootCg = mainUIT.gameObject.AddComponent<CanvasGroup>();
                        uiCtrl.hudRootGroup = rootCg;
                    }

                    if (uiCtrl.urlInputRow != null)
                    {
                        CanvasGroup cg = uiCtrl.urlInputRow.GetComponent<CanvasGroup>();
                        if (cg == null) cg = uiCtrl.urlInputRow.AddComponent<CanvasGroup>();
                        uiCtrl.urlInputRowGroup = cg;
                        Image urlImg = uiCtrl.urlInputRow.GetComponentInChildren<Image>(true);
                        if (urlImg != null) urlImg.material = glassPillMat;
                    }

                    if (uiCtrl.settingsRow != null)
                    {
                        CanvasGroup cg = uiCtrl.settingsRow.GetComponent<CanvasGroup>();
                        if (cg == null) cg = uiCtrl.settingsRow.AddComponent<CanvasGroup>();
                        uiCtrl.settingsRowGroup = cg;
                        Image srImg = uiCtrl.settingsRow.GetComponent<Image>();
                        if (srImg != null)
                        {
                            srImg.sprite = null;
                            srImg.type = Image.Type.Simple;
                            srImg.material = glassPillMat;
                            srImg.color = Color.white;
                        }

                        ConfigureSettingsRowLayout(uiCtrl.settingsRow.transform);

                        // 在设置行内添加主题切换按钮
                        EnsureThemeButton(uiCtrl, fontAsset, metaTmpMat, glassThemeBtnMat);
                    }

                    if (uiCtrl.playlistRoot != null)
                    {
                        CanvasGroup cg = uiCtrl.playlistRoot.GetComponent<CanvasGroup>();
                        if (cg == null) cg = uiCtrl.playlistRoot.AddComponent<CanvasGroup>();
                        uiCtrl.playlistGroup = cg;
                        Image plImg = uiCtrl.playlistRoot.GetComponentInChildren<Image>(true);
                        if (plImg != null) plImg.material = glassPanelMat;
                    }

                    SyncUdonProxy(uiCtrl);
                }
            }

            SyncUdonProxy(themeCtrl);
            SyncUdonProxy(ctrl);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static TMP_Text UpgradeOrRefreshTMP(Text legacy, TMP_Text existingTmp, TMP_FontAsset fontAsset, Material mat, TextAlignmentOptions defaultAlign)
    {
        if (legacy == null)
        {
            if (existingTmp != null)
            {
                existingTmp.font = fontAsset;
                if (mat != null) existingTmp.fontSharedMaterial = mat;
                return existingTmp;
            }
            return null;
        }
        return ReplaceLegacyTextWithTMP(legacy, fontAsset, mat, defaultAlign);
    }

    private static TMP_Text ReplaceLegacyTextWithTMP(Text legacy, TMP_FontAsset fontAsset, Material mat, TextAlignmentOptions defaultAlign)
    {
        if (legacy == null) return null;

        GameObject go = legacy.gameObject;
        TMP_Text existing = go.GetComponent<TextMeshProUGUI>();
        if (existing != null)
        {
            existing.font = fontAsset;
            if (mat != null) existing.fontSharedMaterial = mat;
            return existing;
        }

        string textStr = legacy.text;
        Color col = legacy.color;
        int fSize = legacy.fontSize;
        bool bestFit = legacy.resizeTextForBestFit;
        int minSize = legacy.resizeTextMinSize;
        int maxSize = legacy.resizeTextMaxSize;
        bool raycast = legacy.raycastTarget;
        TextAnchor anchor = legacy.alignment;

        Object.DestroyImmediate(legacy);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = fontAsset;
        if (mat != null) tmp.fontSharedMaterial = mat;
        tmp.text = textStr;
        tmp.color = col;
        tmp.fontSize = fSize;
        tmp.enableAutoSizing = bestFit;
        if (bestFit)
        {
            tmp.fontSizeMin = Mathf.Max(12, minSize);
            tmp.fontSizeMax = Mathf.Max(tmp.fontSizeMin, maxSize);
        }
        tmp.raycastTarget = raycast;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.alignment = ConvertAnchor(anchor, defaultAlign);
        return tmp;
    }

    private static TextAlignmentOptions ConvertAnchor(TextAnchor a, TextAlignmentOptions fallback)
    {
        switch (a)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
            case TextAnchor.MiddleCenter: return TextAlignmentOptions.Center;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return fallback;
        }
    }

    private static void ConfigureSettingsRowLayout(Transform sr)
    {
        if (sr == null) return;

        HorizontalLayoutGroup hlg = sr.GetComponent<HorizontalLayoutGroup>();
        if (hlg != null)
        {
            hlg.padding = new RectOffset(22, 22, 10, 10);
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
        }

        Transform layoutT = sr.Find("Layout");
        if (layoutT != null)
        {
            RectTransform lrt = layoutT.GetComponent<RectTransform>();
            if (lrt != null) lrt.sizeDelta = new Vector2(336f, 58f);
            SetAnchoredX(layoutT.Find("Repeat Button Off"), 29.5f);
            SetAnchoredX(layoutT.Find("Shuffle Button Off"), 69.5f);
            SetAnchoredX(layoutT.Find("Bar"), 95.0f);
            SetAnchoredX(layoutT.Find("Delay Panel"), 213.5f);
            SetAnchoredPos(layoutT.Find("Speed Panel"), 213.5f, -40.5f);
        }

        Transform langT = sr.Find("Language Select");
        if (langT != null)
        {
            RectTransform langRt = langT.GetComponent<RectTransform>();
            if (langRt != null) langRt.sizeDelta = new Vector2(270f, 48f);

            Transform ddT = langT.Find("Dropdown Button");
            if (ddT != null)
            {
                RectTransform ddRt = ddT.GetComponent<RectTransform>();
                if (ddRt != null)
                {
                    ddRt.sizeDelta = new Vector2(220f, 33f);
                    ddRt.anchoredPosition = new Vector2(160f, -24f);
                }

                Transform ddTextT = ddT.Find("Text");
                if (ddTextT != null)
                {
                    RectTransform dtRt = ddTextT.GetComponent<RectTransform>();
                    if (dtRt != null)
                    {
                        dtRt.sizeDelta = new Vector2(220f, 33f);
                        dtRt.anchoredPosition = new Vector2(110f, -16.5f);
                    }
                }

                Transform scrollT = ddT.Find("Scroll View");
                if (scrollT != null)
                {
                    RectTransform scRt = scrollT.GetComponent<RectTransform>();
                    if (scRt != null) scRt.sizeDelta = new Vector2(220f, 168f);
                }
            }
        }

        Transform lumT = sr.Find("Luminance");
        if (lumT != null)
        {
            RectTransform lumRt = lumT.GetComponent<RectTransform>();
            if (lumRt != null) lumRt.sizeDelta = new Vector2(300f, 44f);

            Transform sliderT = lumT.Find("Luminance Slider");
            if (sliderT != null)
            {
                RectTransform slRt = sliderT.GetComponent<RectTransform>();
                if (slRt != null)
                {
                    slRt.sizeDelta = new Vector2(250f, 15f);
                    slRt.anchoredPosition = new Vector2(175f, -22f);
                }
            }
        }
    }

    private static void SetAnchoredX(Transform t, float x)
    {
        if (t == null) return;
        RectTransform rt = t.GetComponent<RectTransform>();
        if (rt == null) return;
        Vector2 p = rt.anchoredPosition;
        p.x = x;
        rt.anchoredPosition = p;
    }

    private static void SetAnchoredPos(Transform t, float x, float y)
    {
        if (t == null) return;
        RectTransform rt = t.GetComponent<RectTransform>();
        if (rt == null) return;
        rt.anchoredPosition = new Vector2(x, y);
    }

    private static void EnsureThemeButton(SleepPlayerUIController uiCtrl, TMP_FontAsset fontAsset, Material metaTmpMat, Material glassThemeBtnMat)
    {
        Transform sr = uiCtrl.settingsRow.transform;
        Transform existing = sr.Find("ThemeSwitch_Button");
        GameObject btnGo = existing != null ? existing.gameObject : new GameObject("ThemeSwitch_Button", typeof(RectTransform), typeof(Image), typeof(Button));
        if (existing == null)
        {
            btnGo.transform.SetParent(sr, false);
        }
        btnGo.transform.SetAsLastSibling();

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(145f, 0f);
        rt.sizeDelta = new Vector2(210f, 48f);

        Image bg = btnGo.GetComponent<Image>();
        bg.sprite = null;
        bg.type = Image.Type.Simple;
        bg.material = glassThemeBtnMat;
        bg.color = Color.white;

        Transform lblT = btnGo.transform.Find("Label");
        GameObject lblGo = lblT != null ? lblT.gameObject : new GameObject("Label", typeof(RectTransform));
        if (lblT == null) lblGo.transform.SetParent(btnGo.transform, false);

        RectTransform lrt = lblGo.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;

        TextMeshProUGUI lblTmp = lblGo.GetComponent<TextMeshProUGUI>();
        if (lblTmp == null) lblTmp = lblGo.AddComponent<TextMeshProUGUI>();
        lblTmp.font = fontAsset;
        if (metaTmpMat != null) lblTmp.fontSharedMaterial = metaTmpMat;
        lblTmp.fontSize = 21f;
        lblTmp.alignment = TextAlignmentOptions.Center;
        lblTmp.color = new Color(0.98f, 0.88f, 0.72f, 1f);
        lblTmp.text = "主题·眠境暗夜";
        lblTmp.raycastTarget = false;

        uiCtrl.themeButtonLabel = lblTmp;

        Button btn = btnGo.GetComponent<Button>();
        UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(uiCtrl);
        if (btn != null && backing != null)
        {
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.88f, 0.90f, 0.94f, 1f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.68f, 0.72f, 0.78f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;
            while (btn.onClick.GetPersistentEventCount() > 0)
            {
                UnityEventTools.RemovePersistentListener(btn.onClick, 0);
            }
            UnityEventTools.AddStringPersistentListener(btn.onClick, backing.SendCustomEvent, "CycleVisualTheme");
        }
    }

    private static SleepPlayerUIController BuildPreviewGlassControlBar(
        GameObject stageCanvasRoot,
        SleepMusicThemeController themeCtrl,
        SleepVisualPreviewDriver driver,
        bool placeAtTop)
    {
        if (stageCanvasRoot == null) return null;

        TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        Material metaTmpMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Mat_LyricTMP_Meta.mat");
        RenderTexture ambCurr = AssetDatabase.LoadAssetAtPath<RenderTexture>(MatDir + "/RT_AmbientCurr_64.renderTexture");
        RenderTexture ambPrev = AssetDatabase.LoadAssetAtPath<RenderTexture>(MatDir + "/RT_AmbientPrev_64.renderTexture");
        Material glassBarMat = CreateOrUpdateMaterial(MatDir + "/Mat_LiquidGlassPreviewBar.mat", "SleepSanctuary/GPU/LiquidGlassUI");
        if (glassBarMat != null) ConfigureGlassMat(glassBarMat, new Vector4(1140f, 92f, 42f, 0f), ambCurr, ambPrev);
        Material glassBtnMat = CreateOrUpdateMaterial(MatDir + "/Mat_LiquidGlassPreviewBtn.mat", "SleepSanctuary/GPU/LiquidGlassUI");
        if (glassBtnMat != null) ConfigureGlassMat(glassBtnMat, new Vector4(240f, 62f, 24f, 0f), ambCurr, ambPrev);

        GameObject barGo = new GameObject("AppleMusic_PreviewGlassBar", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        barGo.transform.SetParent(stageCanvasRoot.transform, false);

        RectTransform barRt = barGo.GetComponent<RectTransform>();
        barRt.anchorMin = new Vector2(0.5f, 0.5f);
        barRt.anchorMax = new Vector2(0.5f, 0.5f);
        barRt.pivot = new Vector2(0.5f, 0.5f);
        barRt.anchoredPosition = placeAtTop ? new Vector2(0f, 535f) : new Vector2(0f, -605f);
        barRt.sizeDelta = new Vector2(1140f, 92f);

        Image barImg = barGo.GetComponent<Image>();
        barImg.material = glassBarMat;
        barImg.color = Color.white;
        barImg.raycastTarget = false;

        CanvasGroup cg = barGo.GetComponent<CanvasGroup>();
        SleepPlayerUIController uiCtrl = barGo.AddUdonSharpComponent<SleepPlayerUIController>();
        uiCtrl.hudRootGroup = cg;
        uiCtrl.themeController = themeCtrl;
        uiCtrl.enableAutoHideHud = false;

        if (themeCtrl != null)
        {
            List<Material> mergedGlass = new List<Material>();
            if (themeCtrl.liquidGlassMats != null)
            {
                for (int i = 0; i < themeCtrl.liquidGlassMats.Length; i++)
                {
                    Material m = themeCtrl.liquidGlassMats[i];
                    if (m != null && !mergedGlass.Contains(m)) mergedGlass.Add(m);
                }
            }
            if (glassBarMat != null && !mergedGlass.Contains(glassBarMat)) mergedGlass.Add(glassBarMat);
            if (glassBtnMat != null && !mergedGlass.Contains(glassBtnMat)) mergedGlass.Add(glassBtnMat);
            themeCtrl.liquidGlassMats = mergedGlass.ToArray();
        }

        UdonBehaviour uiBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(uiCtrl);
        UdonBehaviour driverBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);

        TMP_Text themeLbl = CreatePreviewCapsuleButton(barGo.transform, "Btn_Theme", new Vector2(-390f, 0f), new Vector2(260f, 62f), "主题·眠境暗夜", fontAsset, metaTmpMat, glassBtnMat, uiBacking, "CycleVisualTheme");
        uiCtrl.themeButtonLabel = themeLbl;
        CreatePreviewCapsuleButton(barGo.transform, "Btn_Cover", new Vector2(-120f, 0f), new Vector2(220f, 62f), "切换测试封面", fontAsset, metaTmpMat, glassBtnMat, driverBacking, "CycleCover");
        CreatePreviewCapsuleButton(barGo.transform, "Btn_PlayPause", new Vector2(130f, 0f), new Vector2(220f, 62f), "播放 / 暂停", fontAsset, metaTmpMat, glassBtnMat, driverBacking, "TogglePlayPause");
        CreatePreviewCapsuleButton(barGo.transform, "Btn_Curve", new Vector2(380f, 0f), new Vector2(220f, 62f), "平面 / 曲面", fontAsset, metaTmpMat, glassBtnMat, driverBacking, "ToggleCurve");

        return uiCtrl;
    }

    private static TMP_Text CreatePreviewCapsuleButton(
        Transform parent,
        string name,
        Vector2 pos,
        Vector2 size,
        string text,
        TMP_FontAsset fontAsset,
        Material labelMat,
        Material glassBtnMat,
        UdonBehaviour targetUdon,
        string customEvent)
    {
        GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parent, false);

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = btnGo.GetComponent<Image>();
        img.material = glassBtnMat;
        img.color = Color.white;

        GameObject lblGo = new GameObject("Label", typeof(RectTransform));
        lblGo.transform.SetParent(btnGo.transform, false);
        RectTransform lrt = lblGo.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;

        TextMeshProUGUI lbl = lblGo.AddComponent<TextMeshProUGUI>();
        if (fontAsset != null) lbl.font = fontAsset;
        if (labelMat != null) lbl.fontSharedMaterial = labelMat;
        lbl.fontSize = 26f;
        lbl.alignment = TextAlignmentOptions.Center;
        lbl.color = new Color(0.98f, 0.94f, 0.88f, 1f);
        lbl.text = text;
        lbl.raycastTarget = false;

        Button btn = btnGo.GetComponent<Button>();
        if (btn != null)
        {
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.88f, 0.90f, 0.94f, 1f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.68f, 0.72f, 0.78f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;
            if (targetUdon != null && !string.IsNullOrEmpty(customEvent))
            {
                UnityEventTools.AddStringPersistentListener(btn.onClick, targetUdon.SendCustomEvent, customEvent);
            }
        }
        return lbl;
    }

    private static MeshRenderer EnsureCurvedQuadMesh(Transform parent, string name, Mesh mesh, Material mat, float localZ)
    {
        Transform existing = parent.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        if (existing == null) go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, localZ);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        MeshFilter mf = go.GetComponent<MeshFilter>();
        if (mf == null) mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr == null) mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.SetActive(false);
        return mr;
    }

    private static int CountMissingScripts(GameObject root)
    {
        if (root == null) return 0;
        int missing = 0;
        Component[] allComps = root.GetComponentsInChildren<Component>(true);
        for (int i = 0; i < allComps.Length; i++)
        {
            if (allComps[i] == null) missing++;
        }
        return missing;
    }

    private static void EncapsulateRectCorners(ref Bounds b, RectTransform rt)
    {
        if (rt == null || rt.rect.width < 1f || rt.rect.height < 1f) return;
        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        for (int i = 0; i < 4; i++) b.Encapsulate(corners[i]);
    }

    private static Bounds ComputeStageWorldBounds(Transform stageT)
    {
        Transform bgT = stageT.Find("GPU_AmbientBackdrop");
        RectTransform rt = bgT != null ? bgT.GetComponent<RectTransform>() : null;
        if (rt == null || rt.rect.height < 10f)
        {
            Canvas canvas = stageT.GetComponentInParent<Canvas>();
            if (canvas != null) rt = canvas.GetComponent<RectTransform>();
        }
        if (rt != null)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Bounds b = new Bounds(corners[0], Vector3.zero);
            for (int i = 1; i < 4; i++) b.Encapsulate(corners[i]);
            if (b.size.y > 0.05f) return b;
        }
        return new Bounds(stageT.position, new Vector3(3.84f, 2.16f, 0.1f));
    }

    private static void SyncUdonProxy(UdonSharpBehaviour proxy)
    {
        if (proxy == null) return;
        UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(proxy);
        if (backing == null) return;
        UdonSharpEditorUtility.CopyProxyToUdon(proxy);
        EditorUtility.SetDirty(backing);
        EditorUtility.SetDirty(proxy);
    }
}
