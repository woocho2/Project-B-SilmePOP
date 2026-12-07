using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 게임 화면 상단의 실시간 레이싱 순위표 (RankPanel).
/// 판 생성 시 계산한 예상 최대 점수(GameManager.EstimatedMaxScore)를 결승선(100%)으로 삼아
/// 참가자별 슬라임이 트랙을 따라 왼쪽(출발선)에서 오른쪽(체커 깃발)으로 통통 튀며 전진한다.
/// 점수가 비슷하거나 동점일 때는 최소 간격을 유지해 1등~4등이 겹치지 않고 구분된다.
/// </summary>
public class Game_RankPanel : MonoBehaviour
{
    [Header("레이싱 트랙 연결")]
    [SerializeField] private RectTransform rankBar;
    [Tooltip("트랙 출발 기준점 (RankBar 자식 TrackStart)")]
    [SerializeField] private RectTransform trackStartAnchor;
    [Tooltip("트랙 결승 기준점 (RankBar 자식 TrackFinish)")]
    [SerializeField] private RectTransform trackFinishAnchor;
    [Tooltip("결승 깃발 아래 예상 최대 점수 표시 글자 (Txt_GoalScore)")]
    [SerializeField] private TMP_Text txt_goalScore;
    [Tooltip("본보기 슬라임 (RankBar 자식 Slime)")]
    [SerializeField] private RectTransform slimeTemplate;

    [Header("레이서 꾸미기 스프라이트")]
    [SerializeField] private Sprite pillSprite;
    [SerializeField] private Sprite crownSprite;

    [Header("이름·점수 색상 및 크기")]
    [SerializeField] private float nameFontSize = 14f;
    [SerializeField] private float scoreFontSize = 18f;
    [SerializeField] private Color myNameColor = new Color(0.11f, 0.34f, 0.78f);
    [SerializeField] private Color otherTextColor = new Color(0.18039216f, 0.11764706f, 0.23137255f);
    [SerializeField] private string scoreUnit = "<size=72%>점</size>";

    [Header("레이싱 위치 · 이동")]
    [SerializeField] private float fallbackStartX = 200f;
    [SerializeField] private float fallbackFinishX = 1200f;
    [SerializeField, Min(40f)] private float minRacerSpacing = 126f;
    [SerializeField] private float[] slotLaneOffsetsY = { 7f, 2f, -3f, -8f };
    [SerializeField, Min(0.1f)] private float moveDuration = 0.65f;
    [SerializeField] private float jumpPower = 24f;

    [Header("점수 획득 반짝임")]
    [SerializeField] private Color flashColor = new Color(0.95f, 0.55f, 0.12f, 1f);
    [SerializeField, Min(0.1f)] private float glowPulseDuration = 0.85f;

    private static readonly Color[] RankBadgeColors =
    {
        new Color(1.00f, 0.87f, 0.38f, 1f), // 1등 금빛
        new Color(0.86f, 0.90f, 1.00f, 1f), // 2등 은빛
        new Color(1.00f, 0.84f, 0.72f, 1f), // 3등 동빛
        new Color(0.93f, 0.91f, 0.87f, 1f), // 4등 아이보리
    };

    private static readonly Color[] RankBadgeTextColors =
    {
        new Color(0.45f, 0.25f, 0.00f, 1f),
        new Color(0.22f, 0.28f, 0.46f, 1f),
        new Color(0.48f, 0.25f, 0.10f, 1f),
        new Color(0.35f, 0.31f, 0.38f, 1f),
    };

    private sealed class Row
    {
        public int slot;
        public RectTransform root;
        public SlimeTint tint;
        public Image cardBg;
        public Image rankBadgeBg;
        public TMP_Text rankBadgeText;
        public GameObject crownIcon;
        public GameObject meBadge;
        public TMP_Text name;
        public TMP_Text score;
        public Sequence pulse;
        public Color baseScoreColor;
        public bool isMe;
        public int rank = -1;
        public int shownScore = -1;
        public Vector2 targetPos;
        public bool hasPlaced;
    }

    private readonly Dictionary<int, Row> rows = new Dictionary<int, Row>();
    private TMP_Text textStyle;

    private void Awake()
    {
        if (rankBar == null) rankBar = FindChild<RectTransform>("RankBar");
        if (trackStartAnchor == null) trackStartAnchor = FindChild<RectTransform>("TrackStart");
        if (trackFinishAnchor == null) trackFinishAnchor = FindChild<RectTransform>("TrackFinish");
        if (txt_goalScore == null) txt_goalScore = FindChild<TMP_Text>("Txt_GoalScore");
        if (slimeTemplate != null && !slimeTemplate.gameObject.scene.IsValid()) slimeTemplate = null;
        if (slimeTemplate == null) slimeTemplate = FindChild<RectTransform>("Slime");

        if (txt_goalScore != null) textStyle = txt_goalScore;
        else textStyle = FindChild<TMP_Text>("Txt_Rank");

        if (slimeTemplate == null)
        {
            Debug.LogWarning("Game_RankPanel: 본보기 슬라임(Slime)을 찾지 못했습니다.", this);
            return;
        }
        slimeTemplate.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.MatchCreated += Rebuild;
            GameManager.Instance.LocalScoreChanged += OnLocalScoreChanged;
        }
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.ScoresChanged += OnScoresChanged;
            NetworkManager.Instance.RoomChanged += OnRoomChanged;
        }
        Rebuild();
    }

    private void OnDestroy()
    {
        foreach (Row row in rows.Values) StopTweens(row);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.MatchCreated -= Rebuild;
            GameManager.Instance.LocalScoreChanged -= OnLocalScoreChanged;
        }
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.ScoresChanged -= OnScoresChanged;
            NetworkManager.Instance.RoomChanged -= OnRoomChanged;
        }
    }

    private void OnLocalScoreChanged(int score, float time) => Refresh(false);
    private void OnScoresChanged(MatchScores scores) => Refresh(false);
    private void OnRoomChanged(RoomInfo room) => Refresh(false);

    private void Rebuild()
    {
        foreach (Row row in rows.Values) RemoveRow(row);
        rows.Clear();
        Refresh(true);
    }

    private void Refresh(bool instant)
    {
        if (slimeTemplate == null) return;

        List<ScoreEntry> ranking = CurrentRanking();
        RemoveMissingRows(ranking);

        int maxScore = GameManager.Instance != null && GameManager.Instance.EstimatedMaxScore > 0
            ? GameManager.Instance.EstimatedMaxScore
            : 150;
        if (txt_goalScore != null) txt_goalScore.text = $"{maxScore}점";

        float startX = trackStartAnchor != null ? trackStartAnchor.anchoredPosition.x : fallbackStartX;
        float finishX = trackFinishAnchor != null ? trackFinishAnchor.anchoredPosition.x : fallbackFinishX;
        float baseY = trackStartAnchor != null ? trackStartAnchor.anchoredPosition.y : slimeTemplate.anchoredPosition.y;

        float[] trackXs = ResolveTrackPositions(ranking, maxScore, startX, finishX, minRacerSpacing);

        for (int rank = 0; rank < ranking.Count && rank < GameRules.MaxPlayers; rank++)
        {
            ScoreEntry entry = ranking[rank];
            if (!rows.TryGetValue(entry.slot, out Row row))
            {
                row = CreateRow(entry.slot);
                rows[entry.slot] = row;
            }
            Draw(row, entry, rank);

            float laneY = slotLaneOffsetsY != null && entry.slot < slotLaneOffsetsY.Length
                ? slotLaneOffsetsY[entry.slot]
                : 0f;
            Vector2 targetPos = new Vector2(trackXs[rank], baseY + laneY);

            MoveTo(row, rank, targetPos, instant || !row.hasPlaced);
        }

        // 1등이 가장 앞에 보이도록 역순으로 Sibling 정렬 (출발/결승 장식 위)
        for (int rank = ranking.Count - 1; rank >= 0; rank--)
        {
            if (rows.TryGetValue(ranking[rank].slot, out Row row))
            {
                row.root.SetAsLastSibling();
            }
        }
    }

    private void RemoveMissingRows(List<ScoreEntry> ranking)
    {
        List<int> gone = new List<int>();
        foreach (int slot in rows.Keys)
        {
            if (!ranking.Exists(entry => entry.slot == slot)) gone.Add(slot);
        }
        foreach (int slot in gone)
        {
            RemoveRow(rows[slot]);
            rows.Remove(slot);
        }
    }

    /// <summary>
    /// 순위 순서의 각 참가자를 예상 최대 점수 대비 비율(0~1)에 맞춰 [startX..finishX]에 배치한다.
    /// 인접한 슬라임 간 최소 간격(minGap)을 유지해 1등~4등이 겹치지 않도록 한다.
    /// </summary>
    public static float[] ResolveTrackPositions(IReadOnlyList<ScoreEntry> ranking, int maxScore, float startX, float finishX, float minGap)
    {
        int count = ranking != null ? ranking.Count : 0;
        int[] scores = new int[count];
        bool[] forfeited = new bool[count];
        for (int i = 0; i < count; i++)
        {
            scores[i] = ranking[i].score;
            forfeited[i] = ranking[i].forfeited;
        }
        return ScoreEstimator.ResolveTrackPositions(scores, forfeited, maxScore, startX, finishX, minGap);
    }

    // 서버 점수 + 내 점수는 바로. 점수가 아직 없으면(시작 전) 방의 참가자를 0점으로. 결과 화면(Game_EndPanel)도 씀.
    public static List<ScoreEntry> CurrentRanking()
    {
        NetworkManager network = NetworkManager.Instance;
        GameManager game = GameManager.Instance;
        bool isNetworkMatch = network != null && network.CurrentMatch != null && network.CurrentRoom != null;
        int mySlot = isNetworkMatch ? network.MySlot : 0;

        Dictionary<int, ScoreEntry> bySlot = new Dictionary<int, ScoreEntry>();
        if (isNetworkMatch)
        {
            RoomInfo room = network.CurrentRoom;
            for (int slot = 0; slot < room.slots.Length; slot++)
            {
                if (room.slots[slot].kind != SlotKind.Empty) bySlot[slot] = new ScoreEntry { slot = slot };
            }
            foreach (ScoreEntry entry in network.Scores.GetRanking())
            {
                if (bySlot.ContainsKey(entry.slot)) bySlot[entry.slot] = entry.Clone();
            }
        }
        else
        {
            bySlot[0] = new ScoreEntry { slot = 0 };
        }

        if (game != null && bySlot.TryGetValue(mySlot, out ScoreEntry mine) && game.Score >= mine.score)
        {
            mine.score = game.Score;
            mine.lastScoreTime = game.LastScoreTime;
        }

        MatchScores sorter = new MatchScores();
        sorter.SetEntries(new List<ScoreEntry>(bySlot.Values));
        return sorter.GetRanking();
    }

    private Row CreateRow(int slot)
    {
        RectTransform root = Instantiate(slimeTemplate, slimeTemplate.parent);
        root.name = $"Rank_Slot{slot + 1}";
        root.sizeDelta = new Vector2(46f, 46f);
        RectTransform baseBody = FindIn<RectTransform>(root, "Base");
        if (baseBody != null) baseBody.sizeDelta = new Vector2(46f, 46f);
        root.gameObject.SetActive(true);

        bool isMe = IsMe(slot);
        Image cardBg = CreatePill(root, "RacerCardBg", new Vector2(44f, 0f), new Vector2(82f, 46f), 2.5f,
            isMe ? new Color(0.90f, 0.95f, 1.00f, 0.98f) : new Color(1.00f, 0.98f, 0.94f, 0.96f));
        cardBg.transform.SetAsFirstSibling();

        Image rankBadgeBg = CreatePill(root, "Badge_Rank", new Vector2(-1f, 26f), new Vector2(36f, 18f), 4.2f, RankBadgeColors[0]);
        TMP_Text rankBadgeText = CreateText(rankBadgeBg.rectTransform, "Txt_RankBadge", Vector2.zero, new Vector2(36f, 18f), 11f, TextAlignmentOptions.Center);

        GameObject crown = CreateCrown(root);
        GameObject meBadge = isMe ? CreateMeBadge(root) : null;

        TMP_Text nameText = CreateText(cardBg.rectTransform, "Txt_Name", new Vector2(2f, 10f), new Vector2(72f, 20f), nameFontSize, TextAlignmentOptions.Center);
        TMP_Text scoreText = CreateText(cardBg.rectTransform, "Txt_Score", new Vector2(2f, -10f), new Vector2(72f, 24f), scoreFontSize, TextAlignmentOptions.Center);

        Row row = new Row
        {
            slot = slot,
            root = root,
            tint = new SlimeTint(root.gameObject),
            cardBg = cardBg,
            rankBadgeBg = rankBadgeBg,
            rankBadgeText = rankBadgeText,
            crownIcon = crown,
            meBadge = meBadge,
            name = nameText,
            score = scoreText,
            isMe = isMe,
        };
        ApplyStyle(row);
        return row;
    }

    private static bool IsMe(int slot)
    {
        NetworkManager network = NetworkManager.Instance;
        return network == null || network.CurrentRoom == null ? slot == 0 : slot == network.MySlot;
    }

    private void RemoveRow(Row row)
    {
        StopTweens(row);
        if (row.root != null) Destroy(row.root.gameObject);
    }

    private static void StopTweens(Row row)
    {
        row.pulse?.Kill();
        if (row.root != null) row.root.DOKill();
        if (row.name != null) row.name.rectTransform.DOKill();
        if (row.score != null)
        {
            DOTween.Kill(row.score);
            row.score.rectTransform.DOKill();
        }
    }

    private void Draw(Row row, ScoreEntry entry, int rank)
    {
        NetworkManager network = NetworkManager.Instance;
        SlotInfo info = network != null && network.CurrentRoom != null && entry.slot < network.CurrentRoom.slots.Length
            ? network.CurrentRoom.slots[entry.slot] : null;

        string displayName = info != null ? TextLines.Nickname(info.displayName)
                           : network != null && network.CurrentUser != null ? network.CurrentUser.nickname : "나";
        row.name.text = displayName;

        string color = info != null ? info.slimeColor : "#" + ColorUtility.ToHtmlStringRGB(StyleSettings.SelectedColor);
        row.tint.Apply(color);

        int badgeIdx = Mathf.Clamp(rank, 0, RankBadgeColors.Length - 1);
        if (row.rankBadgeBg != null) row.rankBadgeBg.color = RankBadgeColors[badgeIdx];
        if (row.rankBadgeText != null)
        {
            row.rankBadgeText.text = $"{rank + 1}등";
            row.rankBadgeText.color = RankBadgeTextColors[badgeIdx];
        }
        if (row.crownIcon != null) row.crownIcon.SetActive(rank == 0);
        if (row.cardBg != null)
        {
            row.cardBg.color = row.isMe
                ? new Color(0.89f, 0.94f, 1.00f, 0.98f)
                : (rank == 0 ? new Color(1.00f, 0.96f, 0.84f, 0.98f) : new Color(1.00f, 0.98f, 0.94f, 0.96f));
        }

        if (entry.forfeited)
        {
            row.score.text = "기권";
            row.shownScore = -1;
        }
        else if (entry.score != row.shownScore)
        {
            bool increased = row.shownScore >= 0 && entry.score > row.shownScore;
            row.shownScore = entry.score;
            row.score.text = string.IsNullOrEmpty(scoreUnit) ? entry.score.ToString() : $"{entry.score}{scoreUnit}";
            if (increased) Flash(row);
        }
    }

    private void ApplyStyle(Row row)
    {
        foreach (TMP_Text text in new[] { row.name, row.score })
        {
            text.fontStyle |= FontStyles.Bold;
            if (row.isMe) Gradient(text, myNameColor);
            else Solid(text, otherTextColor);
        }
        row.baseScoreColor = row.score.color;

        if (row.isMe)
        {
            row.pulse = DOTween.Sequence().SetLoops(-1, LoopType.Yoyo)
                .Join(row.name.rectTransform.DOScale(1.04f, glowPulseDuration).SetEase(Ease.InOutSine));
            row.pulse.Goto(UnityEngine.Random.value * glowPulseDuration, true);
        }
    }

    private void Flash(Row row)
    {
        DOTween.Kill(row.score);
        row.score.color = flashColor;
        DOTween.To(() => row.score.color, color => row.score.color = color, row.baseScoreColor, 0.45f)
            .SetEase(Ease.OutQuad)
            .SetTarget(row.score);
        row.score.rectTransform.DOKill(true);
        row.score.rectTransform.DOPunchScale(Vector3.one * 0.28f, 0.35f, 6, 0.6f);
    }

    private static void Gradient(TMP_Text text, Color baseColor)
    {
        Color top = Color.Lerp(baseColor, Color.white, 0.35f);
        text.color = Color.white;
        text.enableVertexGradient = true;
        text.colorGradient = new VertexGradient(top, top, baseColor, baseColor);
    }

    private static void Solid(TMP_Text text, Color color)
    {
        text.enableVertexGradient = false;
        text.color = color;
    }

    private void MoveTo(Row row, int rank, Vector2 target, bool instant)
    {
        bool rankChanged = row.rank != rank;
        bool posChanged = !row.hasPlaced || Vector2.Distance(row.targetPos, target) > 1.5f;
        row.rank = rank;
        row.targetPos = target;
        row.hasPlaced = true;

        if (!rankChanged && !posChanged && !instant) return;

        row.root.DOKill();
        if (instant)
        {
            row.root.anchoredPosition = target;
            return;
        }
        row.root.DOJumpAnchorPos(target, jumpPower, 1, moveDuration).SetEase(Ease.OutCubic);
    }

    private Image CreatePill(Transform parent, string objectName, Vector2 anchoredPos, Vector2 size, float ppu, Color color)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        img.sprite = pillSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = ppu;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private GameObject CreateCrown(Transform parent)
    {
        if (crownSprite == null) return null;
        GameObject go = new GameObject("Img_Crown", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(-1f, 38f);
        rect.sizeDelta = new Vector2(24f, 20f);

        Image img = go.AddComponent<Image>();
        img.sprite = crownSprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return go;
    }

    private GameObject CreateMeBadge(Transform parent)
    {
        Image badge = CreatePill(parent, "Badge_Me", new Vector2(-16f, -18f), new Vector2(24f, 15f), 4.5f, myNameColor);
        TMP_Text label = CreateText(badge.rectTransform, "Txt_Me", Vector2.zero, new Vector2(24f, 15f), 10f, TextAlignmentOptions.Center);
        label.text = "나";
        label.fontStyle = FontStyles.Bold;
        label.color = Color.white;
        return badge.gameObject;
    }

    private TMP_Text CreateText(RectTransform parent, string textName, Vector2 anchoredPos, Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(textName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (textStyle != null)
        {
            text.font = textStyle.font;
            text.color = textStyle.color;
        }
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPos;
        return text;
    }

    private T FindChild<T>(string childName) where T : Component => FindIn<T>(transform, childName);

    private static T FindIn<T>(Transform root, string childName) where T : Component
    {
        foreach (T component in root.GetComponentsInChildren<T>(true))
        {
            if (component.name == childName) return component;
        }
        return null;
    }
}
