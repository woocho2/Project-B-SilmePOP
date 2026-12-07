using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 게임 화면 패널 (GamePanel에 붙임): 3, 2, 1 카운트다운, 남은 시간, 막혔을 때 안내.
// 목표 합은 뽑기 화면에서 날아온 슬라임(Game_ReadyPanel)이 시간 글자 위에서, 내 점수는 실시간 순위(Game_RankPanel)가 보여 줌.
// 아이템 3칸과 단축키(A, S, D)는 SkillManager가 맡음. 켜고 끄는 것은 UIManager_Game.
// 비워 둔 글자는 이름으로 찾음 (Txt_Number = 카운트다운, Txt_Warning = 안내). 나머지는 없으면 건너뜀.
public class Game_GamePanel : MonoBehaviour
{
    [Header("Start Countdown")]
    [Tooltip("3, 2, 1 글자. 비우면 이름 Txt_Number")]
    [SerializeField] private TMP_Text txt_countdown;
    [Tooltip("GAME START! 배너 이미지 (비우면 이름 Img_StartBanner, 없으면 Txt_Number로 표시)")]
    [SerializeField] private Image img_startBanner;
    [Tooltip("TIME UP! 배너 이미지 (비우면 이름 Img_TimeUpBanner, 없으면 Txt_Number로 표시)")]
    [SerializeField] private Image img_timeUpBanner;
    [SerializeField] private bool styleCountdownText = true;
    [SerializeField, Min(0.1f)] private float countdownInterval = 1f;
    [SerializeField, Min(0.1f)] private float gameStartDuration = 0.85f;

    [Header("선택 사항")]
    [Tooltip("남은 시간 글자. 비우면 이름 Txt_Timer. 목표 점수 슬라임이 이 위로 날아와 앉음")]
    [SerializeField] private TMP_Text txt_timer;
    [Tooltip("막혔을 때 안내 글자. 비우면 이름 Txt_Warning")]
    [SerializeField] private TMP_Text txt_warning;

    [Header("목표 합 · 시간 카드 HUD")]
    [Tooltip("뽑기에서 날아온 목표 슬라임이 안착할 둥지. 비우면 이름 TargetSlimeDock, 없으면 TimerRect 위")]
    [SerializeField] private RectTransform targetSlimeAnchor;
    [Tooltip("목표 슬라임이 날아오기 전·직접 씬 테스트 시 숫자 표시 (비우면 이름 Txt_TargetFallback)")]
    [SerializeField] private TMP_Text txt_targetFallback;
    [Tooltip("남은 시간 진행 바 (비우면 이름 Img_TimerFill)")]
    [SerializeField] private Image timerFill;
    [SerializeField] private Color normalFillColor = new Color(0.40f, 0.78f, 0.94f, 1f);
    [SerializeField] private Color midFillColor = new Color(0.97f, 0.72f, 0.30f, 1f);
    [SerializeField] private Color warningFillColor = new Color(0.93f, 0.34f, 0.36f, 1f);

    [Header("마지막 몇 초")]
    [Tooltip("남은 시간이 이 초 이하면 시간 글자가 빨개지고 1초마다 톡 튐")]
    [SerializeField, Min(0)] private int warningSeconds = 10;
    [Tooltip("이 초 이하부터는 째깍 소리도")]
    [SerializeField, Min(0)] private int tickSoundSeconds = 5;
    [SerializeField] private Color warningColor = new Color(0.95f, 0.2f, 0.2f);

    [Header("TIME UP")]
    [SerializeField] private string timeUpText = "TIME UP!";
    [Tooltip("TIME UP 글자를 보여 주는 시간 (그 뒤 결과 화면)")]
    [SerializeField, Min(0f)] private float timeUpHold = 1.2f;

    private Sequence countdownTween;
    private Sequence warningTween;
    private Vector2 warningHomePosition;
    private Color timerColor;
    private Vector3 countdownScale = Vector3.one;
    private Vector3 startBannerScale = Vector3.one;
    private Vector3 timeUpBannerScale = Vector3.one;
    private Material countdownMat;

    // 목표 점수 슬라임이 앉을 자리
    public RectTransform TimerRect => txt_timer != null ? txt_timer.rectTransform : null;
    public RectTransform TargetAnchor => targetSlimeAnchor != null ? targetSlimeAnchor : TimerRect;
    public bool HasDedicatedTargetDock => targetSlimeAnchor != null;

    private bool targetSlimeDocked;

    private void Awake()
    {
        if (txt_countdown == null) txt_countdown = FindChild("Txt_Countdown") ?? FindChild("Txt_Number");
        if (img_startBanner == null) img_startBanner = FindComponent<Image>("Img_StartBanner");
        if (img_timeUpBanner == null) img_timeUpBanner = FindComponent<Image>("Img_TimeUpBanner");
        if (txt_warning == null) txt_warning = FindChild("Txt_Warning");
        if (txt_timer == null) txt_timer = FindChild("Txt_Timer");
        if (targetSlimeAnchor == null) targetSlimeAnchor = FindComponent<RectTransform>("TargetSlimeDock");
        if (txt_targetFallback == null) txt_targetFallback = FindChild("Txt_TargetFallback");
        if (timerFill == null) timerFill = FindComponent<Image>("Img_TimerFill");

        if (txt_countdown != null)
        {
            countdownScale = txt_countdown.rectTransform.localScale;
            txt_countdown.raycastTarget = false;
            if (styleCountdownText) ApplyCountdownStyle(txt_countdown);
            txt_countdown.gameObject.SetActive(false);
        }
        if (img_startBanner != null)
        {
            startBannerScale = img_startBanner.rectTransform.localScale;
            img_startBanner.raycastTarget = false;
            img_startBanner.gameObject.SetActive(false);
        }
        if (img_timeUpBanner != null)
        {
            timeUpBannerScale = img_timeUpBanner.rectTransform.localScale;
            img_timeUpBanner.raycastTarget = false;
            img_timeUpBanner.gameObject.SetActive(false);
        }
        if (txt_timer != null) timerColor = txt_timer.color;
        if (txt_warning != null)
        {
            warningHomePosition = txt_warning.rectTransform.anchoredPosition;
            txt_warning.gameObject.SetActive(false);
        }
    }

    private void Start()
    {
        GameManager game = GameManager.Instance;
        if (game == null) return;

        game.OnTimerUpdated += ShowTimer;
        game.NoMoreMoves += OnNoMoreMoves;
        game.MatchCreated += OnMatchCreated;
        game.TargetSumChanged += ShowTargetFallback;
        ShowTimer(game.CurrentTime);
        ShowTargetFallback(game.TargetSum);
    }

    private void OnDestroy()
    {
        countdownTween?.Kill();
        warningTween?.Kill();
        if (countdownMat != null) Destroy(countdownMat);
        if (txt_timer != null) txt_timer.rectTransform.DOKill();
        if (timerFill != null) DOTween.Kill(timerFill);
        if (targetSlimeAnchor != null) targetSlimeAnchor.DOKill();

        GameManager game = GameManager.Instance;
        if (game == null) return;
        game.OnTimerUpdated -= ShowTimer;
        game.NoMoreMoves -= OnNoMoreMoves;
        game.MatchCreated -= OnMatchCreated;
        game.TargetSumChanged -= ShowTargetFallback;
    }

    /// <summary>목표 합 슬라임이 도크에 안착했을 때 호출</summary>
    public void NotifyTargetSlimeDocked()
    {
        targetSlimeDocked = true;
        if (txt_targetFallback != null) txt_targetFallback.gameObject.SetActive(false);
        if (targetSlimeAnchor != null)
        {
            targetSlimeAnchor.DOKill(true);
            targetSlimeAnchor.DOPunchScale(Vector3.one * 0.14f, 0.35f, 4, 0.5f).SetUpdate(true);
        }
    }

    private void OnMatchCreated()
    {
        targetSlimeDocked = false;
        if (GameManager.Instance != null) ShowTargetFallback(GameManager.Instance.TargetSum);
    }

    private void ShowTargetFallback(int targetSum)
    {
        if (txt_targetFallback == null) return;
        txt_targetFallback.gameObject.SetActive(!targetSlimeDocked);
        if (!targetSlimeDocked) txt_targetFallback.text = targetSum > 0 ? targetSum.ToString() : "?";
    }

    // 3, 2, 1, GAME START! 를 보여 준 뒤 onDone. 글자·배너가 없으면 바로 onDone.
    public void PlayCountdown(Action onDone)
    {
        StopCountdown();
        if (txt_countdown == null && img_startBanner == null)
        {
            onDone?.Invoke();
            return;
        }

        countdownTween = DOTween.Sequence().SetUpdate(true);
        if (txt_countdown != null)
        {
            for (int count = GameRules.CountdownFrom; count >= 1; count--)
            {
                string text = count.ToString();
                countdownTween.AppendCallback(() =>
                {
                    if (img_startBanner != null) img_startBanner.gameObject.SetActive(false);
                    txt_countdown.text = text;
                    ActivateOverlay(txt_countdown);
                    txt_countdown.rectTransform.DOKill();
                    txt_countdown.rectTransform.localScale = countdownScale * 1.45f;
                    txt_countdown.rectTransform.DOScale(countdownScale, Mathf.Min(0.32f, countdownInterval * 0.5f))
                        .SetEase(Ease.OutBack)
                        .SetUpdate(true);
                    SoundManager.Play(SoundEffect.Countdown);
                });
                countdownTween.AppendInterval(countdownInterval);
            }
        }

        countdownTween.AppendCallback(() =>
        {
            if (img_startBanner != null)
            {
                if (txt_countdown != null) txt_countdown.gameObject.SetActive(false);
                RectTransform bannerRect = img_startBanner.rectTransform;
                bannerRect.DOKill();
                bannerRect.localScale = startBannerScale * 0.4f;
                ActivateOverlay(img_startBanner);
                bannerRect.DOScale(startBannerScale, 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
            }
            else if (txt_countdown != null)
            {
                txt_countdown.text = "GAME START!!";
                ActivateOverlay(txt_countdown);
                txt_countdown.rectTransform.DOKill();
                txt_countdown.rectTransform.localScale = countdownScale * 0.5f;
                txt_countdown.rectTransform.DOScale(countdownScale, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
            }
            SoundManager.Play(SoundEffect.GameStart);
        });
        countdownTween.AppendInterval(gameStartDuration);
        countdownTween.OnComplete(() =>
        {
            countdownTween = null;
            ResetCountdownVisuals();
            onDone?.Invoke();
        });
    }

    // 3, 2, 1이나 TIME UP을 멈춤 (onDone은 부르지 않음)
    public void StopCountdown()
    {
        countdownTween?.Kill();
        countdownTween = null;
        ResetCountdownVisuals();
    }

    // 시간 끝: TIME UP! 배너(또는 글자)가 크게 쿵 찍히고 잠깐 머문 뒤 onDone (결과 화면)
    public void PlayTimeUp(Action onDone)
    {
        StopCountdown();
        if (img_timeUpBanner == null && txt_countdown == null)
        {
            onDone?.Invoke();
            return;
        }

        RectTransform target = img_timeUpBanner != null ? img_timeUpBanner.rectTransform : txt_countdown.rectTransform;
        Vector3 baseScale = img_timeUpBanner != null ? timeUpBannerScale : countdownScale;
        if (img_timeUpBanner != null)
        {
            ActivateOverlay(img_timeUpBanner);
        }
        else
        {
            txt_countdown.text = timeUpText;
            ActivateOverlay(txt_countdown);
        }

        target.DOKill();
        target.localScale = baseScale * 1.9f;
        target.localEulerAngles = new Vector3(0f, 0f, -4f);
        countdownTween = DOTween.Sequence().SetUpdate(true)
            .Append(target.DOScale(baseScale, 0.36f).SetEase(Ease.OutBack))
            .Join(target.DOLocalRotate(Vector3.zero, 0.36f).SetEase(Ease.OutBack))
            .AppendInterval(timeUpHold)
            .OnComplete(() =>
            {
                countdownTween = null;
                ResetCountdownVisuals();
                onDone?.Invoke();
            });
    }

    private void ResetCountdownVisuals()
    {
        if (txt_countdown != null)
        {
            txt_countdown.rectTransform.DOKill();
            txt_countdown.rectTransform.localScale = countdownScale;
            txt_countdown.rectTransform.localEulerAngles = Vector3.zero;
            txt_countdown.gameObject.SetActive(false);
        }
        if (img_startBanner != null)
        {
            img_startBanner.rectTransform.DOKill();
            img_startBanner.rectTransform.localScale = startBannerScale;
            img_startBanner.gameObject.SetActive(false);
        }
        if (img_timeUpBanner != null)
        {
            img_timeUpBanner.rectTransform.DOKill();
            img_timeUpBanner.rectTransform.localScale = timeUpBannerScale;
            img_timeUpBanner.rectTransform.localEulerAngles = Vector3.zero;
            img_timeUpBanner.gameObject.SetActive(false);
        }
    }

    private static void ActivateOverlay(Component target)
    {
        if (target == null) return;
        target.gameObject.SetActive(true);
        Canvas overlay = target.GetComponent<Canvas>();
        if (overlay != null)
        {
            overlay.overrideSorting = true;
            overlay.sortingLayerName = "Warning";
            overlay.sortingOrder = 5;
        }
    }

    private void ApplyCountdownStyle(TMP_Text text)
    {
        text.fontStyle |= FontStyles.Bold;
        text.color = Color.white;
        text.enableVertexGradient = true;
        text.colorGradient = new VertexGradient(
            new Color(1f, 0.96f, 0.62f, 1f),
            new Color(1f, 0.96f, 0.62f, 1f),
            new Color(0.42f, 0.89f, 0.65f, 1f),
            new Color(0.42f, 0.89f, 0.65f, 1f));

        countdownMat = new Material(text.fontSharedMaterial);
        countdownMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.18039216f, 0.11764706f, 0.23137255f, 1f));
        countdownMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
        countdownMat.EnableKeyword(ShaderUtilities.Keyword_Outline);
        countdownMat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        countdownMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.18f, 0.12f, 0.23f, 0.32f));
        countdownMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
        countdownMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
        countdownMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.2f);
        countdownMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
        text.fontMaterial = countdownMat;
        text.extraPadding = true;
        text.UpdateMeshPadding();
    }

    // 마지막 warningSeconds초는 빨갛게, 1초마다 톡. tickSoundSeconds초부터는 째깍 소리도
    private void ShowTimer(float remainingTime)
    {
        if (txt_timer == null) return;

        int seconds = Mathf.CeilToInt(remainingTime);
        txt_timer.text = seconds.ToString();

        GameManager game = GameManager.Instance;
        bool warning = seconds > 0 && seconds <= warningSeconds && game != null && game.IsPlaying;
        txt_timer.color = warning ? warningColor : timerColor;

        if (timerFill != null)
        {
            float maxTime = game != null && game.MaxGameTime > 0f ? game.MaxGameTime : GameRules.MatchDuration;
            float ratio = Mathf.Clamp01(remainingTime / Mathf.Max(1f, maxTime));
            Color fillTarget = warning ? warningFillColor : (ratio <= 0.25f ? midFillColor : normalFillColor);
            DOTween.Kill(timerFill);
            if (game != null && game.IsPlaying && remainingTime > 0f)
            {
                float nextRatio = Mathf.Clamp01(Mathf.Max(0f, remainingTime - 1f) / Mathf.Max(1f, maxTime));
                timerFill.fillAmount = ratio;
                DOTween.To(() => timerFill.fillAmount, v => timerFill.fillAmount = v, nextRatio, 0.95f)
                    .SetEase(Ease.Linear)
                    .SetTarget(timerFill);
            }
            else
            {
                timerFill.fillAmount = ratio;
            }
            timerFill.color = fillTarget;
        }

        if (!warning) return;

        txt_timer.rectTransform.DOKill(true);
        txt_timer.rectTransform.DOPunchScale(Vector3.one * 0.3f, 0.4f, 6, 0.6f);
        if (seconds <= tickSoundSeconds) SoundManager.Play(SoundEffect.Countdown);
    }


    // 막혀도 판은 끝나지 않음. 남은 스킬이 있으면 아이템 칸을 반짝여 알려 줌.
    private void OnNoMoreMoves()
    {
        SkillManager skills = SkillManager.Instance;
        if (skills != null && skills.HasAnySkillLeft)
        {
            ShowWarning("더 이상 만들 수 있는 수가 없습니다!\n아이템을 사용하세요");
            skills.HighlightAvailableSkills();
        }
        else
        {
            ShowWarning("더 이상 만들 수 있는 수가 없습니다!");
        }
    }

    // 안내 글자가 떠오르며 나타났다가 더 떠오르며 사라짐
    public void ShowWarning(string message)
    {
        if (txt_warning == null) return;

        const float rise = 30f;          // 한 번에 올라가는 거리 (픽셀)
        const float fadeDuration = 1f;
        const float pauseDuration = 0.8f;

        warningTween?.Kill();
        txt_warning.text = message;
        txt_warning.gameObject.SetActive(true);

        RectTransform rect = txt_warning.rectTransform;
        rect.anchoredPosition = warningHomePosition;
        Color transparent = txt_warning.color;
        transparent.a = 0f;
        txt_warning.color = transparent;

        warningTween = DOTween.Sequence()
            .Append(rect.DOAnchorPos(warningHomePosition + Vector2.up * rise, fadeDuration).SetEase(Ease.Linear))
            .Join(FadeWarning(1f, fadeDuration))
            .AppendInterval(pauseDuration)
            .Append(rect.DOAnchorPos(warningHomePosition + Vector2.up * rise * 2f, fadeDuration).SetEase(Ease.Linear))
            .Join(FadeWarning(0f, fadeDuration))
            .OnComplete(() =>
            {
                txt_warning.gameObject.SetActive(false);
                rect.anchoredPosition = warningHomePosition;
                warningTween = null;
            });
    }

    // TMP 페이드는 DOTween Pro 기능이라 무료 버전의 범용 트윈으로 함.
    private Tween FadeWarning(float alpha, float duration)
    {
        return DOTween.ToAlpha(() => txt_warning.color, color => txt_warning.color = color, alpha, duration).SetEase(Ease.Linear);
    }

    private TMP_Text FindChild(string childName) => FindComponent<TMP_Text>(childName);

    private T FindComponent<T>(string childName) where T : Component
    {
        foreach (T component in GetComponentsInChildren<T>(true))
        {
            if (component.name == childName) return component;
        }
        return null;
    }
}
