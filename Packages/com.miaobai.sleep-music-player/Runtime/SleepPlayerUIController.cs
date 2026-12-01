using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 眠境播放器胶囊 UI 控制器：负责音量抽屉展开、设置栏缓动折叠、播放列表淡入淡出、
/// 视觉主题切换与无人操作 HUD 自动隐身。
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class SleepPlayerUIController : UdonSharpBehaviour
{
    #region Inspector 配置

    [Header("第一行：进度条自适应与音量抽屉")]
    public RectTransform progressRect;
    public RectTransform volumeDrawerRect;
    public CanvasGroup volumeDrawerGroup;
    public Image volumeToggleIcon;

    public float progressWideX = -205f;
    public float progressWideW = 670f;
    public float progressCompactX = -345f;
    public float progressCompactW = 390f;
    public float volumeExpandedW = 245f;
    public float animSpeed = 10f;

    [Header("第二行：输入框与高级设置切换")]
    public GameObject urlInputRow;
    public GameObject settingsRow;
    public CanvasGroup urlInputRowGroup;
    public CanvasGroup settingsRowGroup;
    public Image settingsGearIcon;
    public float autoCollapseDelay = 2.5f;

    [Header("右侧播放列表开关")]
    public GameObject playlistRoot;
    public CanvasGroup playlistGroup;

    [Header("Apple Music 沉浸 HUD 与主题联动")]
    public CanvasGroup hudRootGroup;
    public SleepMusicThemeController themeController;
    public TMP_Text themeButtonLabel;
    public bool enableAutoHideHud = true;
    public float hudIdleHideDelay = 6.0f;
    public float hudFadeSpeed = 5.0f;

    #endregion

    #region 运行时状态

    private bool _volumeOpen;
    private float _volT;
    private bool _settingsOpen;
    private float _settingsT;
    private int _settingsHoverCount;
    private float _settingsExitTimer;

    private bool _playlistOpen;
    private float _playlistT;

    private int _hudHoverCount;
    private float _hudIdleTimer;
    private float _hudAlpha = 1f;

    private readonly Color _colIdle = new Color(0.96f, 0.94f, 0.91f, 1f);
    private readonly Color _colActive = new Color(0.95f, 0.72f, 0.44f, 1f);

    #endregion

    #region 生命周期

    private void Start()
    {
        _volumeOpen = false;
        _volT = 0f;
        ApplyVolumeLayout(0f);

        _settingsOpen = false;
        _settingsT = 0f;
        _settingsHoverCount = 0;
        _settingsExitTimer = 0f;
        ApplySettingsLayout(0f);

        _playlistOpen = playlistRoot != null && playlistRoot.activeSelf;
        _playlistT = _playlistOpen ? 1f : 0f;
        ApplyPlaylistLayout(_playlistT);

        _hudAlpha = 1f;
        _hudIdleTimer = 0f;
        if (hudRootGroup != null) hudRootGroup.alpha = 1f;

        RefreshThemeLabel();
    }

    private void Update()
    {
        UpdateVolumeDrawerAnimation();
        UpdateSettingsDrawerAnimation();
        UpdateSettingsAutoCollapse();
        UpdatePlaylistAnimation();
        UpdateHudAutoHide();
    }

    #endregion

    #region 内部布局与动画

    // 平滑插值进度条宽度与音量抽屉显隐
    private void UpdateVolumeDrawerAnimation()
    {
        float target = _volumeOpen ? 1f : 0f;
        if (Mathf.Abs(_volT - target) <= 0.001f) return;

        _volT = Mathf.MoveTowards(_volT, target, Time.deltaTime * animSpeed);
        float ease = _volT * _volT * (3f - 2f * _volT);
        ApplyVolumeLayout(ease);
    }

    private void UpdateSettingsDrawerAnimation()
    {
        float target = _settingsOpen ? 1f : 0f;
        if (Mathf.Abs(_settingsT - target) <= 0.001f) return;

        _settingsT = Mathf.MoveTowards(_settingsT, target, Time.deltaTime * animSpeed);
        float ease = _settingsT * _settingsT * (3f - 2f * _settingsT);
        ApplySettingsLayout(ease);
    }

    private void UpdatePlaylistAnimation()
    {
        float target = _playlistOpen ? 1f : 0f;
        if (Mathf.Abs(_playlistT - target) <= 0.001f) return;

        _playlistT = Mathf.MoveTowards(_playlistT, target, Time.deltaTime * animSpeed);
        float ease = _playlistT * _playlistT * (3f - 2f * _playlistT);
        ApplyPlaylistLayout(ease);
    }

    // 指针移出设置区后延迟自动收起，防止误触闪烁
    private void UpdateSettingsAutoCollapse()
    {
        if (!_settingsOpen) return;

        if (_settingsHoverCount > 0)
        {
            _settingsExitTimer = 0f;
            return;
        }

        _settingsExitTimer += Time.deltaTime;
        if (_settingsExitTimer >= autoCollapseDelay)
        {
            _settingsOpen = false;
            _settingsExitTimer = 0f;
        }
    }

    // 无人操作一段时间后优雅隐身底部控制栏，射线靠近时立刻浮现
    private void UpdateHudAutoHide()
    {
        if (hudRootGroup == null) return;

        bool keepVisible = !enableAutoHideHud || _hudHoverCount > 0 || _settingsOpen || _volumeOpen || _playlistOpen;
        if (keepVisible)
        {
            _hudIdleTimer = 0f;
        }
        else
        {
            _hudIdleTimer += Time.deltaTime;
        }

        float target = (keepVisible || _hudIdleTimer < hudIdleHideDelay) ? 1f : 0f;
        if (Mathf.Abs(_hudAlpha - target) > 0.002f)
        {
            _hudAlpha = Mathf.MoveTowards(_hudAlpha, target, Time.deltaTime * hudFadeSpeed);
            hudRootGroup.alpha = _hudAlpha;
            hudRootGroup.interactable = _hudAlpha > 0.25f;
            hudRootGroup.blocksRaycasts = _hudAlpha > 0.1f;
        }
    }

    private void ApplyVolumeLayout(float t)
    {
        if (progressRect != null)
        {
            Vector2 pos = progressRect.anchoredPosition;
            pos.x = Mathf.Lerp(progressWideX, progressCompactX, t);
            progressRect.anchoredPosition = pos;

            Vector2 size = progressRect.sizeDelta;
            size.x = Mathf.Lerp(progressWideW, progressCompactW, t);
            progressRect.sizeDelta = size;
        }

        if (volumeDrawerRect != null)
        {
            Vector2 size = volumeDrawerRect.sizeDelta;
            size.x = Mathf.Lerp(0f, volumeExpandedW, t);
            volumeDrawerRect.sizeDelta = size;
            volumeDrawerRect.gameObject.SetActive(t > 0.02f);
        }

        if (volumeDrawerGroup != null)
        {
            volumeDrawerGroup.alpha = t;
            volumeDrawerGroup.interactable = t > 0.5f;
            volumeDrawerGroup.blocksRaycasts = t > 0.5f;
        }

        if (volumeToggleIcon != null) volumeToggleIcon.color = _volumeOpen ? _colActive : _colIdle;
    }

    private void ApplySettingsLayout(float t)
    {
        bool hasGroups = urlInputRowGroup != null && settingsRowGroup != null;
        if (hasGroups)
        {
            if (urlInputRow != null) urlInputRow.SetActive(t < 0.98f);
            if (settingsRow != null) settingsRow.SetActive(t > 0.02f);

            urlInputRowGroup.alpha = 1f - t;
            urlInputRowGroup.interactable = t < 0.4f;
            urlInputRowGroup.blocksRaycasts = t < 0.4f;

            settingsRowGroup.alpha = t;
            settingsRowGroup.interactable = t > 0.6f;
            settingsRowGroup.blocksRaycasts = t > 0.6f;
        }
        else
        {
            bool open = t > 0.5f;
            if (urlInputRow != null) urlInputRow.SetActive(!open);
            if (settingsRow != null) settingsRow.SetActive(open);
        }

        if (settingsGearIcon != null) settingsGearIcon.color = _settingsOpen ? _colActive : _colIdle;
    }

    private void ApplyPlaylistLayout(float t)
    {
        if (playlistRoot == null) return;
        if (playlistGroup != null)
        {
            playlistRoot.SetActive(t > 0.02f);
            playlistGroup.alpha = t;
            playlistGroup.interactable = t > 0.5f;
            playlistGroup.blocksRaycasts = t > 0.5f;
        }
        else
        {
            playlistRoot.SetActive(t > 0.5f);
        }
    }

    private void RefreshThemeLabel()
    {
        if (themeButtonLabel != null && themeController != null)
        {
            themeButtonLabel.text = "主题·" + themeController.GetThemeName();
        }
    }

    #endregion

    #region UI 交互事件

    /// <summary>切换音量滑块抽屉展开状态。</summary>
    public void ToggleVolumeDrawer()
    {
        WakeHud();
        _volumeOpen = !_volumeOpen;
        if (volumeToggleIcon != null) volumeToggleIcon.color = _volumeOpen ? _colActive : _colIdle;
    }

    /// <summary>在链接输入框与高级设置行之间切换。</summary>
    public void ToggleSettingsDrawer()
    {
        WakeHud();
        _settingsOpen = !_settingsOpen;
        _settingsExitTimer = 0f;
        if (settingsRowGroup == null) ApplySettingsLayout(_settingsOpen ? 1f : 0f);
    }

    /// <summary>指针进入设置区时重置收起计时。</summary>
    public void OnSettingsPointerEnter()
    {
        WakeHud();
        _settingsHoverCount++;
        _settingsExitTimer = 0f;
    }

    /// <summary>指针离开设置区时开始防抖倒计时。</summary>
    public void OnSettingsPointerExit()
    {
        _settingsHoverCount = Mathf.Max(0, _settingsHoverCount - 1);
    }

    /// <summary>开关右侧播放列表面板。</summary>
    public void TogglePlaylist()
    {
        WakeHud();
        _playlistOpen = !_playlistOpen;
        if (playlistGroup == null && playlistRoot != null) playlistRoot.SetActive(_playlistOpen);
    }

    /// <summary>切换 Apple Music 视觉主题预设（眠境暗夜 / 鲜艳果味 / 封面自适应）。</summary>
    public void CycleVisualTheme()
    {
        WakeHud();
        if (themeController != null)
        {
            themeController.CycleTheme();
            RefreshThemeLabel();
        }
    }

    /// <summary>唤醒自动隐身的控制栏。</summary>
    public void WakeHud()
    {
        _hudIdleTimer = 0f;
    }

    /// <summary>指针进入底部 HUD 区域。</summary>
    public void OnHudPointerEnter()
    {
        _hudHoverCount++;
        _hudIdleTimer = 0f;
    }

    /// <summary>指针离开底部 HUD 区域。</summary>
    public void OnHudPointerExit()
    {
        _hudHoverCount = Mathf.Max(0, _hudHoverCount - 1);
    }

    /// <summary>设置是否开启无人操作自动隐身。</summary>
    public void SetAutoHideHud(bool enabled)
    {
        enableAutoHideHud = enabled;
        WakeHud();
    }

    #endregion
}
