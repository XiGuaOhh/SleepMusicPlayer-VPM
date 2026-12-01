using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

/// <summary>
/// 眠境音乐视觉主题控制器：管理「眠境暗夜 / 鲜艳果味 / 封面自适应 / 极暗微光」四套 Apple Music 质感主题、
/// 一次性 64x64 氛围预滤波、切歌 Crossfade 融色、AudioLink 律动、Quest/省电降载与 PlayerData 本地持久化。
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class SleepMusicThemeController : UdonSharpBehaviour
{
    #region 常量

    public const int ThemeSleepDark = 0;
    public const int ThemeAppleVivid = 1;
    public const int ThemeCoverAdaptive = 2;
    public const int ThemeMidnightSleep = 3;
    public const int ThemeCount = 4;

    private const string KeySavedTheme = "SleepMusic_ThemeIndex";
    private const string KeySavedPerfMode = "SleepMusic_PerfMode";

    private int _idMainTex;
    private int _idPrevTex;
    private int _idAmbientTex;
    private int _idPrevAmbientTex;
    private int _idThemeTex;
    private int _idPrevThemeTex;
    private int _idCrossfade;
    private int _idHasCover;
    private int _idDimFactor;
    private int _idSatBoost;
    private int _idBrightLift;
    private int _idGlowIntensity;
    private int _idBacklightIntensity;
    private int _idSpecularIntensity;
    private int _idUseCoverRim;
    private int _idRimColor;
    private int _idActiveColor;
    private int _idIdleColor;
    private int _idGlowColor;
    private int _idUseCoverAccent;
    private int _idTintColor;
    private int _idBorderColor;
    private int _idHighlightColor;
    private int _idAudioLinkIntensity;
    private int _idPerformanceMode;
    private bool _shaderIdsReady;

    #endregion

    #region Inspector 配置

    [Header("视觉主题预设（0=眠境暗夜, 1=鲜艳果味, 2=封面自适应, 3=极暗微光）")]
    [Range(0, 3)]
    public int themeIndex = ThemeSleepDark;

    [Header("AudioLink 律动、性能降载与本地持久化")]
    [Tooltip("零依赖读取 _AudioTexture 驱动氛围光斑与背光呼吸，0 为关闭")]
    [Range(0f, 1.5f)]
    public float audioLinkIntensity = 0.55f;

    [Tooltip("Quest / 省电模式：跳过 IGN 抖动、高光辉光并将背景流体缩减至 2 层")]
    public bool performanceMode = false;

    [Tooltip("通过 VRChat PlayerData 自动记忆本地玩家的主题与省电模式偏好")]
    public bool enablePersistence = true;

    [Tooltip("主题切换平滑过渡速度")]
    public float transitionSpeed = 2.5f;

    [Tooltip("切歌背景融色时长（秒）")]
    public float crossfadeDuration = 0.95f;

    [Header("氛围预滤波与 Crossfade 渲染目标")]
    public Material prefilterMat;
    public RenderTexture ambientCurrRT;
    public RenderTexture ambientPrevRT;

    [Header("舞台核心材质")]
    public Material ambientBackdropMat;
    public Material albumCardMat;
    public Material[] lyricSlotMats;
    public Material metaTextMat;

    [Header("液体玻璃 UI 材质与点缀图标（可选）")]
    public Material[] liquidGlassMats;
    public Image[] accentImages;

    #endregion

    #region 运行时插值状态

    private bool _hasCoverYet;
    private float _crossfadeT = 1f;
    private float _themeT = 1f;
    private bool _isPlayingVisual = true;
    private bool _isInstrumentalVisual;

    // 当前插值值
    private float _curDim = 0.38f;
    private float _curSat = 1.35f;
    private float _curBright = 0.08f;
    private float _curGlow = 0.22f;
    private float _curBacklight = 0.85f;
    private float _curSpecular = 0.22f;
    private float _curCoverRim;
    private float _curCoverAccent;
    private Color _curActiveCol = new Color(0.98f, 0.78f, 0.50f, 1f);
    private Color _curIdleCol = new Color(0.88f, 0.86f, 0.83f, 0.76f);
    private Color _curGlowCol = new Color(1.0f, 0.88f, 0.68f, 1f);
    private Color _curRimCol = new Color(0.95f, 0.74f, 0.48f, 0.55f);
    private Color _curGlassTint = new Color(0.08f, 0.09f, 0.12f, 0.76f);
    private Color _curGlassBorder = new Color(1.0f, 0.96f, 0.92f, 0.24f);
    private Color _curGlassHighlight = new Color(1.0f, 0.98f, 0.95f, 0.42f);

    // 起始插值值
    private float _startDim;
    private float _startSat;
    private float _startBright;
    private float _startGlow;
    private float _startBacklight;
    private float _startSpecular;
    private float _startCoverRim;
    private float _startCoverAccent;
    private Color _startActiveCol;
    private Color _startIdleCol;
    private Color _startGlowCol;
    private Color _startRimCol;
    private Color _startGlassTint;
    private Color _startGlassBorder;
    private Color _startGlassHighlight;

    // 目标主题值
    private float _tgtDim = 0.38f;
    private float _tgtSat = 1.35f;
    private float _tgtBright = 0.08f;
    private float _tgtGlow = 0.22f;
    private float _tgtBacklight = 0.85f;
    private float _tgtSpecular = 0.22f;
    private float _tgtCoverRim;
    private float _tgtCoverAccent;
    private Color _tgtActiveCol = new Color(0.98f, 0.78f, 0.50f, 1f);
    private Color _tgtIdleCol = new Color(0.88f, 0.86f, 0.83f, 0.76f);
    private Color _tgtGlowCol = new Color(1.0f, 0.88f, 0.68f, 1f);
    private Color _tgtRimCol = new Color(0.95f, 0.74f, 0.48f, 0.55f);
    private Color _tgtGlassTint = new Color(0.08f, 0.09f, 0.12f, 0.76f);
    private Color _tgtGlassBorder = new Color(1.0f, 0.96f, 0.92f, 0.24f);
    private Color _tgtGlassHighlight = new Color(1.0f, 0.98f, 0.95f, 0.42f);

    private bool _initialized;

    #endregion

    #region 生命周期

    private void Start()
    {
        EnsureInitialized();
    }

    private void EnsureShaderIds()
    {
        if (_shaderIdsReady) return;
        _shaderIdsReady = true;
        _idMainTex = VRCShader.PropertyToID("_MainTex");
        _idPrevTex = VRCShader.PropertyToID("_PrevTex");
        _idAmbientTex = VRCShader.PropertyToID("_AmbientTex");
        _idPrevAmbientTex = VRCShader.PropertyToID("_PrevAmbientTex");
        _idThemeTex = VRCShader.PropertyToID("_ThemeTex");
        _idPrevThemeTex = VRCShader.PropertyToID("_PrevThemeTex");
        _idCrossfade = VRCShader.PropertyToID("_Crossfade");
        _idHasCover = VRCShader.PropertyToID("_HasCover");
        _idDimFactor = VRCShader.PropertyToID("_DimFactor");
        _idSatBoost = VRCShader.PropertyToID("_SatBoost");
        _idBrightLift = VRCShader.PropertyToID("_BrightLift");
        _idGlowIntensity = VRCShader.PropertyToID("_GlowIntensity");
        _idBacklightIntensity = VRCShader.PropertyToID("_BacklightIntensity");
        _idSpecularIntensity = VRCShader.PropertyToID("_SpecularIntensity");
        _idUseCoverRim = VRCShader.PropertyToID("_UseCoverRim");
        _idRimColor = VRCShader.PropertyToID("_RimColor");
        _idActiveColor = VRCShader.PropertyToID("_ActiveColor");
        _idIdleColor = VRCShader.PropertyToID("_IdleColor");
        _idGlowColor = VRCShader.PropertyToID("_GlowColor");
        _idUseCoverAccent = VRCShader.PropertyToID("_UseCoverAccent");
        _idTintColor = VRCShader.PropertyToID("_TintColor");
        _idBorderColor = VRCShader.PropertyToID("_BorderColor");
        _idHighlightColor = VRCShader.PropertyToID("_HighlightColor");
        _idAudioLinkIntensity = VRCShader.PropertyToID("_AudioLinkIntensity");
        _idPerformanceMode = VRCShader.PropertyToID("_PerformanceMode");
    }

    private void EnsureInitialized()
    {
        EnsureShaderIds();
        if (_initialized) return;
        _initialized = true;

        if (ambientCurrRT != null && !ambientCurrRT.IsCreated()) ambientCurrRT.Create();
        if (ambientPrevRT != null && !ambientPrevRT.IsCreated()) ambientPrevRT.Create();

        BindAmbientTextures();
        ComputeThemeTargets(themeIndex);
        SnapCurrentToTarget();
        PushAllMaterialProperties();
        PushPerformanceAndAudioLink();
        PushCrossfade(1f);
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!enablePersistence || !Utilities.IsValid(player) || !player.isLocal) return;
        EnsureInitialized();

        int savedTheme;
        if (PlayerData.TryGetInt(player, KeySavedTheme, out savedTheme))
        {
            ApplyThemeInternal(savedTheme, false);
        }

        bool savedPerf;
        if (PlayerData.TryGetBool(player, KeySavedPerfMode, out savedPerf))
        {
            performanceMode = savedPerf;
            PushPerformanceAndAudioLink();
        }
    }

    private void SavePreferences()
    {
        if (!enablePersistence) return;
        VRCPlayerApi local = Networking.LocalPlayer;
        if (!Utilities.IsValid(local)) return;
        PlayerData.SetInt(KeySavedTheme, themeIndex);
        PlayerData.SetBool(KeySavedPerfMode, performanceMode);
    }

    private void Update()
    {
        if (_crossfadeT < 1f)
        {
            float dur = Mathf.Max(0.1f, crossfadeDuration);
            _crossfadeT = Mathf.MoveTowards(_crossfadeT, 1f, Time.deltaTime / dur);
            PushCrossfade(_crossfadeT);
        }

        if (_themeT < 1f)
        {
            _themeT = Mathf.MoveTowards(_themeT, 1f, Time.deltaTime * Mathf.Max(0.5f, transitionSpeed));
            float ease = _themeT * _themeT * (3f - 2f * _themeT);
            InterpolateCurrent(ease);
            PushAllMaterialProperties();
        }
    }

    #endregion

    #region 公开接口

    /// <summary>切换视觉主题（0=眠境暗夜, 1=鲜艳果味, 2=封面自适应, 3=极暗微光），带平滑色彩过渡与持久化。</summary>
    public void SetTheme(int index)
    {
        ApplyThemeInternal(index, true);
    }

    private void ApplyThemeInternal(int index, bool persist)
    {
        EnsureInitialized();
        int clamped = ((index % ThemeCount) + ThemeCount) % ThemeCount;
        themeIndex = clamped;

        SnapshotStartFromCurrent();
        ComputeThemeTargets(themeIndex);
        _themeT = 0f;
        if (persist) SavePreferences();
    }

    /// <summary>循环切换下一套视觉主题。</summary>
    public void CycleTheme()
    {
        SetTheme((themeIndex + 1) % ThemeCount);
    }

    /// <summary>切换 Quest / 省电降载模式并持久化。</summary>
    public void SetPerformanceMode(bool enabled)
    {
        EnsureInitialized();
        performanceMode = enabled;
        PushPerformanceAndAudioLink();
        SavePreferences();
    }

    /// <summary>翻转 Quest / 省电降载模式。</summary>
    public void TogglePerformanceMode()
    {
        SetPerformanceMode(!performanceMode);
    }

    /// <summary>获取当前主题中文名称。</summary>
    public string GetThemeName()
    {
        if (themeIndex == ThemeAppleVivid) return "鲜艳果味";
        if (themeIndex == ThemeCoverAdaptive) return "封面自适应";
        if (themeIndex == ThemeMidnightSleep) return "极暗微光";
        return "眠境暗夜";
    }

    /// <summary>当新封面解码完成后调用：一次性降采样至 64x64 并启动切歌平滑融色。</summary>
    public void OnCoverDecoded(Texture decodedCover)
    {
        EnsureInitialized();
        if (decodedCover == null) return;

        if (ambientCurrRT != null && ambientPrevRT != null && prefilterMat != null)
        {
            if (_hasCoverYet)
            {
                VRCGraphics.Blit(ambientCurrRT, ambientPrevRT);
            }
            else
            {
                VRCGraphics.Blit(decodedCover, ambientPrevRT, prefilterMat);
            }

            VRCGraphics.Blit(decodedCover, ambientCurrRT, prefilterMat);
            BindAmbientTextures();

            _crossfadeT = _hasCoverYet ? 0f : 1f;
            _hasCoverYet = true;
            PushCrossfade(_crossfadeT);
        }
        else if (ambientBackdropMat != null)
        {
            ambientBackdropMat.SetTexture(_idMainTex, decodedCover);
        }
    }

    /// <summary>清空封面状态。</summary>
    public void ClearCover()
    {
        _hasCoverYet = false;
        _crossfadeT = 1f;
        PushCrossfade(1f);
    }

    /// <summary>根据播放/暂停与纯音乐状态微调氛围光斑和背光呼吸感。</summary>
    public void SetPlaybackVisualState(bool isPlaying, bool isInstrumental)
    {
        if (_isPlayingVisual == isPlaying && _isInstrumentalVisual == isInstrumental) return;
        _isPlayingVisual = isPlaying;
        _isInstrumentalVisual = isInstrumental;

        SnapshotStartFromCurrent();
        ComputeThemeTargets(themeIndex);
        _themeT = 0f;
    }

    /// <summary>同步当前封面可见淡入权重，使自适应歌词与外围液体玻璃在切至无封面黑胶时同步平滑淡出。</summary>
    public void SetCoverBlend(float value)
    {
        EnsureShaderIds();
        if (lyricSlotMats != null)
        {
            for (int i = 0; i < lyricSlotMats.Length; i++)
            {
                if (lyricSlotMats[i] != null) lyricSlotMats[i].SetFloat(_idHasCover, value);
            }
        }

        if (metaTextMat != null) metaTextMat.SetFloat(_idHasCover, value);

        if (liquidGlassMats != null)
        {
            for (int i = 0; i < liquidGlassMats.Length; i++)
            {
                if (liquidGlassMats[i] != null) liquidGlassMats[i].SetFloat(_idHasCover, value);
            }
        }
    }

    #endregion

    #region 内部主题参数与材质同步

    private void BindAmbientTextures()
    {
        if (ambientCurrRT == null) return;

        if (ambientBackdropMat != null)
        {
            ambientBackdropMat.SetTexture(_idMainTex, ambientCurrRT);
            if (ambientPrevRT != null) ambientBackdropMat.SetTexture(_idPrevTex, ambientPrevRT);
        }

        if (albumCardMat != null)
        {
            albumCardMat.SetTexture(_idAmbientTex, ambientCurrRT);
            if (ambientPrevRT != null) albumCardMat.SetTexture(_idPrevAmbientTex, ambientPrevRT);
        }

        if (lyricSlotMats != null)
        {
            for (int i = 0; i < lyricSlotMats.Length; i++)
            {
                Material m = lyricSlotMats[i];
                if (m == null) continue;
                m.SetTexture(_idThemeTex, ambientCurrRT);
                if (ambientPrevRT != null) m.SetTexture(_idPrevThemeTex, ambientPrevRT);
            }
        }

        if (metaTextMat != null)
        {
            metaTextMat.SetTexture(_idThemeTex, ambientCurrRT);
            if (ambientPrevRT != null) metaTextMat.SetTexture(_idPrevThemeTex, ambientPrevRT);
        }

        if (liquidGlassMats != null)
        {
            for (int i = 0; i < liquidGlassMats.Length; i++)
            {
                Material g = liquidGlassMats[i];
                if (g == null) continue;
                g.SetTexture(_idThemeTex, ambientCurrRT);
                if (ambientPrevRT != null) g.SetTexture(_idPrevThemeTex, ambientPrevRT);
            }
        }
    }

    private void PushCrossfade(float value)
    {
        if (ambientBackdropMat != null) ambientBackdropMat.SetFloat(_idCrossfade, value);
        if (albumCardMat != null) albumCardMat.SetFloat(_idCrossfade, value);

        if (lyricSlotMats != null)
        {
            for (int i = 0; i < lyricSlotMats.Length; i++)
            {
                if (lyricSlotMats[i] != null) lyricSlotMats[i].SetFloat(_idCrossfade, value);
            }
        }

        if (metaTextMat != null) metaTextMat.SetFloat(_idCrossfade, value);

        if (liquidGlassMats != null)
        {
            for (int i = 0; i < liquidGlassMats.Length; i++)
            {
                if (liquidGlassMats[i] != null) liquidGlassMats[i].SetFloat(_idCrossfade, value);
            }
        }
    }

    private void ComputeThemeTargets(int idx)
    {
        float playMul = _isPlayingVisual ? 1.0f : 0.72f;

        if (idx == ThemeAppleVivid)
        {
            // 1. 鲜艳果味：Apple Music 原生通透光感 + 纯白高亮
            _tgtDim = 0.68f;
            _tgtSat = 1.72f;
            _tgtBright = 0.14f;
            _tgtGlow = 0.34f * playMul;
            _tgtBacklight = 1.05f * playMul;
            _tgtSpecular = 0.28f;
            _tgtCoverRim = 0.45f;
            _tgtCoverAccent = 0.0f;

            _tgtActiveCol = new Color(1.0f, 1.0f, 1.0f, 1f);
            _tgtIdleCol = new Color(0.95f, 0.96f, 0.99f, 0.62f);
            _tgtGlowCol = new Color(1.0f, 0.98f, 0.96f, 1f);
            _tgtRimCol = new Color(1.0f, 1.0f, 1.0f, 0.48f);

            _tgtGlassTint = new Color(0.12f, 0.13f, 0.17f, 0.62f);
            _tgtGlassBorder = new Color(1.0f, 1.0f, 1.0f, 0.34f);
            _tgtGlassHighlight = new Color(1.0f, 1.0f, 1.0f, 0.56f);
        }
        else if (idx == ThemeCoverAdaptive)
        {
            // 2. 封面自适应：所有高亮色、卡片细边与玻璃折射跟随专辑主色实时融合
            _tgtDim = 0.52f;
            _tgtSat = 1.56f;
            _tgtBright = 0.10f;
            _tgtGlow = 0.28f * playMul;
            _tgtBacklight = 1.15f * playMul;
            _tgtSpecular = 0.26f;
            _tgtCoverRim = 1.0f;
            _tgtCoverAccent = 1.0f;

            _tgtActiveCol = new Color(0.98f, 0.88f, 0.72f, 1f);
            _tgtIdleCol = new Color(0.92f, 0.92f, 0.94f, 0.66f);
            _tgtGlowCol = new Color(1.0f, 0.96f, 0.90f, 1f);
            _tgtRimCol = new Color(0.98f, 0.92f, 0.85f, 0.62f);

            _tgtGlassTint = new Color(0.09f, 0.10f, 0.13f, 0.68f);
            _tgtGlassBorder = new Color(1.0f, 0.98f, 0.96f, 0.30f);
            _tgtGlassHighlight = new Color(1.0f, 0.98f, 0.95f, 0.50f);
        }
        else if (idx == ThemeMidnightSleep)
        {
            // 3. 极暗微光：深宵熄屏级低亮度 + 微光柔和月白青字，专为 VR 极暗睡眠场景设计
            _tgtDim = 0.14f;
            _tgtSat = 1.05f;
            _tgtBright = 0.02f;
            _tgtGlow = 0.09f * playMul;
            _tgtBacklight = 0.36f * playMul;
            _tgtSpecular = 0.10f;
            _tgtCoverRim = 0.15f;
            _tgtCoverAccent = 0.0f;

            _tgtActiveCol = new Color(0.74f, 0.80f, 0.90f, 0.94f);
            _tgtIdleCol = new Color(0.56f, 0.60f, 0.68f, 0.52f);
            _tgtGlowCol = new Color(0.70f, 0.78f, 0.92f, 0.75f);
            _tgtRimCol = new Color(0.55f, 0.64f, 0.78f, 0.34f);

            _tgtGlassTint = new Color(0.05f, 0.06f, 0.08f, 0.84f);
            _tgtGlassBorder = new Color(0.82f, 0.86f, 0.94f, 0.16f);
            _tgtGlassHighlight = new Color(0.84f, 0.88f, 0.96f, 0.24f);
        }
        else
        {
            // 0. 眠境暗夜：适合 VR 睡眠房的护眼柔和暗夜 + 暖金逐字扫光
            _tgtDim = 0.38f;
            _tgtSat = 1.35f;
            _tgtBright = 0.08f;
            _tgtGlow = 0.22f * playMul;
            _tgtBacklight = 0.85f * playMul;
            _tgtSpecular = 0.22f;
            _tgtCoverRim = 0.0f;
            _tgtCoverAccent = 0.0f;

            _tgtActiveCol = new Color(0.98f, 0.78f, 0.50f, 1f);
            _tgtIdleCol = new Color(0.88f, 0.86f, 0.83f, 0.76f);
            _tgtGlowCol = new Color(1.0f, 0.88f, 0.68f, 1f);
            _tgtRimCol = new Color(0.95f, 0.74f, 0.48f, 0.55f);

            _tgtGlassTint = new Color(0.08f, 0.09f, 0.12f, 0.76f);
            _tgtGlassBorder = new Color(1.0f, 0.96f, 0.90f, 0.24f);
            _tgtGlassHighlight = new Color(1.0f, 0.95f, 0.88f, 0.42f);
        }
    }

    private void SnapshotStartFromCurrent()
    {
        _startDim = _curDim;
        _startSat = _curSat;
        _startBright = _curBright;
        _startGlow = _curGlow;
        _startBacklight = _curBacklight;
        _startSpecular = _curSpecular;
        _startCoverRim = _curCoverRim;
        _startCoverAccent = _curCoverAccent;
        _startActiveCol = _curActiveCol;
        _startIdleCol = _curIdleCol;
        _startGlowCol = _curGlowCol;
        _startRimCol = _curRimCol;
        _startGlassTint = _curGlassTint;
        _startGlassBorder = _curGlassBorder;
        _startGlassHighlight = _curGlassHighlight;
    }

    private void SnapCurrentToTarget()
    {
        _curDim = _tgtDim;
        _curSat = _tgtSat;
        _curBright = _tgtBright;
        _curGlow = _tgtGlow;
        _curBacklight = _tgtBacklight;
        _curSpecular = _tgtSpecular;
        _curCoverRim = _tgtCoverRim;
        _curCoverAccent = _tgtCoverAccent;
        _curActiveCol = _tgtActiveCol;
        _curIdleCol = _tgtIdleCol;
        _curGlowCol = _tgtGlowCol;
        _curRimCol = _tgtRimCol;
        _curGlassTint = _tgtGlassTint;
        _curGlassBorder = _tgtGlassBorder;
        _curGlassHighlight = _tgtGlassHighlight;
    }

    private void InterpolateCurrent(float t)
    {
        _curDim = Mathf.Lerp(_startDim, _tgtDim, t);
        _curSat = Mathf.Lerp(_startSat, _tgtSat, t);
        _curBright = Mathf.Lerp(_startBright, _tgtBright, t);
        _curGlow = Mathf.Lerp(_startGlow, _tgtGlow, t);
        _curBacklight = Mathf.Lerp(_startBacklight, _tgtBacklight, t);
        _curSpecular = Mathf.Lerp(_startSpecular, _tgtSpecular, t);
        _curCoverRim = Mathf.Lerp(_startCoverRim, _tgtCoverRim, t);
        _curCoverAccent = Mathf.Lerp(_startCoverAccent, _tgtCoverAccent, t);

        _curActiveCol = Color.Lerp(_startActiveCol, _tgtActiveCol, t);
        _curIdleCol = Color.Lerp(_startIdleCol, _tgtIdleCol, t);
        _curGlowCol = Color.Lerp(_startGlowCol, _tgtGlowCol, t);
        _curRimCol = Color.Lerp(_startRimCol, _tgtRimCol, t);
        _curGlassTint = Color.Lerp(_startGlassTint, _tgtGlassTint, t);
        _curGlassBorder = Color.Lerp(_startGlassBorder, _tgtGlassBorder, t);
        _curGlassHighlight = Color.Lerp(_startGlassHighlight, _tgtGlassHighlight, t);
    }

    private void PushAllMaterialProperties()
    {
        if (ambientBackdropMat != null)
        {
            ambientBackdropMat.SetFloat(_idDimFactor, _curDim);
            ambientBackdropMat.SetFloat(_idSatBoost, _curSat);
            ambientBackdropMat.SetFloat(_idBrightLift, _curBright);
            ambientBackdropMat.SetFloat(_idGlowIntensity, _curGlow);
        }

        if (albumCardMat != null)
        {
            albumCardMat.SetFloat(_idBacklightIntensity, _curBacklight);
            albumCardMat.SetFloat(_idSpecularIntensity, _curSpecular);
            albumCardMat.SetFloat(_idUseCoverRim, _curCoverRim);
            albumCardMat.SetColor(_idRimColor, _curRimCol);
        }

        if (lyricSlotMats != null)
        {
            for (int i = 0; i < lyricSlotMats.Length; i++)
            {
                Material m = lyricSlotMats[i];
                if (m == null) continue;
                m.SetColor(_idActiveColor, _curActiveCol);
                m.SetColor(_idIdleColor, _curIdleCol);
                m.SetColor(_idGlowColor, _curGlowCol);
                m.SetFloat(_idUseCoverAccent, _curCoverAccent);
            }
        }

        if (metaTextMat != null)
        {
            metaTextMat.SetColor(_idActiveColor, _curActiveCol);
            metaTextMat.SetColor(_idIdleColor, _curIdleCol);
            metaTextMat.SetFloat(_idUseCoverAccent, _curCoverAccent * 0.5f);
        }

        if (liquidGlassMats != null)
        {
            for (int i = 0; i < liquidGlassMats.Length; i++)
            {
                Material g = liquidGlassMats[i];
                if (g == null) continue;
                g.SetColor(_idTintColor, _curGlassTint);
                g.SetColor(_idBorderColor, _curGlassBorder);
                g.SetColor(_idHighlightColor, _curGlassHighlight);
                g.SetFloat(_idUseCoverAccent, _curCoverAccent * 0.65f);
            }
        }

        if (accentImages != null)
        {
            for (int i = 0; i < accentImages.Length; i++)
            {
                if (accentImages[i] != null) accentImages[i].color = _curActiveCol;
            }
        }
    }

    private void PushPerformanceAndAudioLink()
    {
        EnsureShaderIds();
        float perfVal = performanceMode ? 1f : 0f;
        float audioVal = Mathf.Clamp(audioLinkIntensity, 0f, 1.5f);

        if (ambientBackdropMat != null)
        {
            ambientBackdropMat.SetFloat(_idPerformanceMode, perfVal);
            ambientBackdropMat.SetFloat(_idAudioLinkIntensity, audioVal);
        }
        if (albumCardMat != null)
        {
            albumCardMat.SetFloat(_idPerformanceMode, perfVal);
            albumCardMat.SetFloat(_idAudioLinkIntensity, audioVal);
        }
        if (lyricSlotMats != null)
        {
            for (int i = 0; i < lyricSlotMats.Length; i++)
            {
                if (lyricSlotMats[i] != null) lyricSlotMats[i].SetFloat(_idPerformanceMode, perfVal);
            }
        }
        if (metaTextMat != null) metaTextMat.SetFloat(_idPerformanceMode, perfVal);
    }

    #endregion
}
