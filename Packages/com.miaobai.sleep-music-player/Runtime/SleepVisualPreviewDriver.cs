using UdonSharp;
using UnityEngine;

/// <summary>
/// Apple Music 视觉离线预览驱动器：无需连接真实后端，在 Unity Play Mode 或 ClientSim 中
/// 一键模拟切歌封面、三套主题、逐字扫光歌词、间奏呼吸点、暂停呼吸缩放与曲面屏弯曲。
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class SleepVisualPreviewDriver : UdonSharpBehaviour
{
    #region Inspector 配置

    [Header("目标控制器")]
    public SleepMusicLyricsController lyricsController;
    public SleepMusicThemeController themeController;
    public SleepPlayerUIController uiController;

    [Header("启动自动演示")]
    public bool autoPlayOnStart = true;
    [Range(0, 4)]
    public int initialCoverPreset = 0;

    [Header("Editor 调试窗传参")]
    public float inspectorCurveDeg;
    public float inspectorSeekSec;

    #endregion

    #region 演示数据

    private Texture2D[] _coverTextures;
    private int _currentCoverIdx;
    private bool _isPlaying = true;
    private bool _isInstrumental;
    private bool _isCurved;

    private string[] _demoLines;
    private string[] _demoTrans;
    private float[] _demoTimes;

    #endregion

    private void Start()
    {
        if (lyricsController == null) lyricsController = GetComponent<SleepMusicLyricsController>();
        if (themeController == null) themeController = GetComponentInChildren<SleepMusicThemeController>(true);
        if (uiController == null) uiController = GetComponentInChildren<SleepPlayerUIController>(true);

        BuildProceduralTestCovers();
        BuildDemoLyrics();

        if (autoPlayOnStart)
        {
            LoadDemoTrack(initialCoverPreset);
        }
    }

    private void BuildDemoLyrics()
    {
        _demoLines = new string[]
        {
            "潮汐轻吻着夜幕的边缘",
            "星光穿过玻璃在房间漫延",
            "把所有喧嚣都放进梦里面",
            "听风穿过云层写下的诗篇",
            "此刻世界安静得像一张唱片轻轻旋转在深夜的微光里面",
            "微光里我们慢慢闭上双眼"
        };

        _demoTrans = new string[]
        {
            "Tides softly kiss the edge of night",
            "Starlight drifts across the quiet glass",
            "Leave every noise behind inside our dreams",
            "Listen to the breeze writing poems in the clouds",
            "Now the world falls still like a spinning vinyl",
            "In warm amber glow we gently close our eyes"
        };

        // 0~3.0s 前奏（测试呼吸三点），3~18s 逐句演唱，18~24s 间奏尾奏（再次测试呼吸三点）
        _demoTimes = new float[] { 3.0f, 6.2f, 9.4f, 12.6f, 15.8f, 19.0f };
    }

    private void BuildProceduralTestCovers()
    {
        _coverTextures = new Texture2D[4];
        _coverTextures[0] = CreateSunsetCover(128);
        _coverTextures[1] = CreateAuroraCover(128);
        _coverTextures[2] = CreateHighContrastTextTestCover(128);
        _coverTextures[3] = CreateVividBerryCover(128);
    }

    private Texture2D CreateSunsetCover(int size)
    {
        Texture2D tex = new Texture2D(size, size);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / (size - 1);
                float sun = Mathf.Exp(-((u - 0.62f) * (u - 0.62f) + (v - 0.58f) * (v - 0.58f)) * 9.0f);
                Color baseCol = Color.Lerp(new Color(0.14f, 0.11f, 0.24f), new Color(0.86f, 0.42f, 0.24f), v * 0.85f + u * 0.15f);
                Color col = Color.Lerp(baseCol, new Color(1.0f, 0.84f, 0.52f), sun * 0.85f);
                px[y * size + x] = col;
            }
        }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    private Texture2D CreateAuroraCover(int size)
    {
        Texture2D tex = new Texture2D(size, size);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / (size - 1);
                float ribbon = Mathf.Exp(-Mathf.Pow((v - 0.52f - 0.16f * Mathf.Sin(u * 5.0f)), 2f) * 26.0f);
                Color sky = Color.Lerp(new Color(0.05f, 0.08f, 0.18f), new Color(0.10f, 0.24f, 0.48f), v);
                Color aurora = Color.Lerp(new Color(0.18f, 0.88f, 0.72f), new Color(0.45f, 0.58f, 1.0f), u);
                px[y * size + x] = Color.Lerp(sky, aurora, ribbon * 0.88f);
            }
        }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // 专测高对比带字封面：确认背景绝对无叠字重影，同时左侧封面卡片 Mip0 极度锐利
    private Texture2D CreateHighContrastTextTestCover(int size)
    {
        Texture2D tex = new Texture2D(size, size);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / (size - 1);
                Color bg = Color.Lerp(new Color(0.08f, 0.14f, 0.22f), new Color(0.72f, 0.24f, 0.36f), u * 0.7f + v * 0.3f);

                // 模拟封面中部大号纯白文字块与细网格，检验 64x64 预滤波是否完全消除重影
                bool whiteBar = (v > 0.43f && v < 0.57f && u > 0.14f && u < 0.86f) && (((x / 6) % 2) == 0 || y % 12 < 4);
                bool frame = (u > 0.08f && u < 0.92f && v > 0.08f && v < 0.92f) &&
                             (u < 0.10f || u > 0.90f || v < 0.10f || v > 0.90f);
                px[y * size + x] = (whiteBar || frame) ? new Color(0.98f, 0.98f, 0.98f) : bg;
            }
        }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    private Texture2D CreateVividBerryCover(int size)
    {
        Texture2D tex = new Texture2D(size, size);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / (size - 1);
                float orb1 = Mathf.Exp(-((u - 0.30f) * (u - 0.30f) + (v - 0.70f) * (v - 0.70f)) * 7.0f);
                float orb2 = Mathf.Exp(-((u - 0.76f) * (u - 0.76f) + (v - 0.28f) * (v - 0.28f)) * 7.5f);
                Color c = new Color(0.24f, 0.09f, 0.34f);
                c = Color.Lerp(c, new Color(0.98f, 0.32f, 0.58f), orb1 * 0.95f);
                c = Color.Lerp(c, new Color(0.36f, 0.72f, 1.0f), orb2 * 0.90f);
                px[y * size + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    /// <summary>加载离线演示曲目与指定预设封面（4 = 无封面黑胶模式）。</summary>
    public void LoadDemoTrack(int coverPreset)
    {
        if (lyricsController == null) return;
        _currentCoverIdx = ((coverPreset % 5) + 5) % 5;

        Texture cover = (_currentCoverIdx < 4 && _coverTextures != null) ? _coverTextures[_currentCoverIdx] : null;
        string title = "眠境夜曲 · Midnight Glow";
        string artist = "SleepSanctuary · Apple Music Preview";
        if (_currentCoverIdx == 1) title = "极光之海 · Indigo Aurora";
        else if (_currentCoverIdx == 2) title = "文字封面防重影测试 · Sharp Cover";
        else if (_currentCoverIdx == 3) title = "果味霓虹 · Berry Bloom";
        else if (_currentCoverIdx == 4) title = "黑胶静夜 · Vinyl Idle";

        lyricsController.LoadPreviewTrack(title, artist, _demoLines, _demoTrans, _demoTimes, cover, _isInstrumental, 24.0f);
        lyricsController.SetPreviewPlayback(0f, _isPlaying);
    }

    /// <summary>仅切换封面与背景融色（用于验收切歌 Crossfade）。</summary>
    public void SwitchCover(int coverPreset)
    {
        if (lyricsController == null) return;
        _currentCoverIdx = ((coverPreset % 5) + 5) % 5;
        Texture cover = (_currentCoverIdx < 4 && _coverTextures != null) ? _coverTextures[_currentCoverIdx] : null;
        lyricsController.ApplyPreviewCover(cover);
    }

    /// <summary>循环切换下一个预设封面。</summary>
    public void CycleCover()
    {
        SwitchCover((_currentCoverIdx + 1) % 5);
    }

    /// <summary>切换主题。</summary>
    public void SetTheme(int idx)
    {
        if (themeController != null)
        {
            themeController.SetTheme(idx);
            if (uiController != null && uiController.themeButtonLabel != null)
            {
                uiController.themeButtonLabel.text = "主题·" + themeController.GetThemeName();
            }
        }
    }

    public void SetThemeDark() { SetTheme(0); }
    public void SetThemeVivid() { SetTheme(1); }
    public void SetThemeAdaptive() { SetTheme(2); }
    public void SetThemeSleep() { SetTheme(3); }
    public void TogglePerformanceMode()
    {
        if (themeController != null) themeController.TogglePerformanceMode();
    }
    public void LoadCover0() { LoadDemoTrack(0); }
    public void LoadCover1() { LoadDemoTrack(1); }
    public void LoadCover2() { LoadDemoTrack(2); }
    public void LoadCover3() { LoadDemoTrack(3); }
    public void LoadCover4() { LoadDemoTrack(4); }
    public void SeekIntroDots() { SeekDemoTime(0.5f); }
    public void SeekChorus() { SeekDemoTime(9.5f); }
    public void ApplyInspectorCurve() { SetCurveDegrees(inspectorCurveDeg); }
    public void ApplyInspectorSeek() { SeekDemoTime(inspectorSeekSec); }

    /// <summary>循环切换三套视觉主题。</summary>
    public void CycleTheme()
    {
        if (uiController != null) uiController.CycleVisualTheme();
        else if (themeController != null) themeController.CycleTheme();
    }

    /// <summary>切换播放/暂停以验收封面缩放与黑胶停止。</summary>
    public void TogglePlayPause()
    {
        _isPlaying = !_isPlaying;
        if (lyricsController != null) lyricsController.SetPreviewPlaying(_isPlaying);
    }

    /// <summary>切换纯音乐黑胶居中模式。</summary>
    public void ToggleInstrumental()
    {
        _isInstrumental = !_isInstrumental;
        LoadDemoTrack(_currentCoverIdx);
    }

    /// <summary>设置曲面屏弧度以测试全景兼容。</summary>
    public void SetCurveDegrees(float deg)
    {
        if (lyricsController != null)
        {
            lyricsController.screenCurveDegrees = deg;
            lyricsController.ApplyScreenCurvature();
        }
    }

    /// <summary>在平面 (0°) 与曲面 (28°) 之间切换。</summary>
    public void ToggleCurve()
    {
        _isCurved = !_isCurved;
        SetCurveDegrees(_isCurved ? 28f : 0f);
    }

    /// <summary>跳转到演示指定秒数（例如 0.5s 测试前奏呼吸点，8.0s 测试居中歌词）。</summary>
    public void SeekDemoTime(float sec)
    {
        if (lyricsController != null) lyricsController.SetPreviewPlayback(sec, _isPlaying);
    }
}
