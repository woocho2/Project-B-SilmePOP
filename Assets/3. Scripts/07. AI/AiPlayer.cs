using UnityEngine;

// 방장 PC에서 AI 자리 하나를 맡아 자기 판을 풂 (기획 [5]). 화면 없이 BoardModel만 씀 (SlimeManager는 내 판만 그림).
// 모두와 같은 시드로 만든 같은 판을 풀고, 점수만 서버에 올림. 경기가 진행 중(GameManager.IsPlaying)일 때만 움직임.
// 다른 PC에서도 만들면 점수가 두 번 올라가므로 GameManager가 방장일 때만 만듦.
// 무엇을 할지는 AiAgent(순수 C#)가 정하고, 여기는 시간을 재고 보고만 함.
public class AiPlayer : MonoBehaviour
{
    private int slot;
    private AiAgent agent;
    private BoardModel board;
    private SkillSet skills;
    private int targetSum;
    private float waitLeft;
    private int score;

    // AI 자리의 번호와 판 (판이 끝나면 방장이 결과 화면용으로 올림).
    public int Slot => slot;
    public BoardModel OwnBoard => board;

    public AiDifficulty Difficulty
    {
        get => agent.Difficulty;
        set
        {
            agent.Difficulty = value;
            name = $"AI {slot + 1} ({value})";
        }
    }

    public static AiPlayer Create(int slot, AiDifficulty difficulty, MatchSettings settings)
    {
        AiPlayer ai = new GameObject().AddComponent<AiPlayer>();
        ai.slot = slot;
        ai.agent = new AiAgent(difficulty, unchecked(settings.Seed * 397 + slot));
        ai.Difficulty = difficulty;
        ai.board = BoardGenerator.Generate(settings.Seed);
        ai.skills = new SkillSet(settings.Seed, settings.Skills);   // 사람과 같은 아이템만
        ai.targetSum = settings.TargetSum;
        ai.waitLeft = ai.agent.FirstWait(ai.targetSum);
        return ai;
    }

    private void Update()
    {
        GameManager game = GameManager.Instance;
        if (game == null || !game.IsPlaying || board == null) return;

        board.Tick(Time.deltaTime);
        waitLeft -= Time.deltaTime;
        if (waitLeft > 0f) return;

        AiAction action = agent.Act(board, skills, targetSum, game.CurrentTime);
        waitLeft = action.Wait;

        if (action.Kind == AiActionKind.Move || action.Kind == AiActionKind.Skill) AddScore(game, action.Score);
    }

    private void AddScore(GameManager game, int gained)
    {
        if (gained == 0) return;
        score += gained;
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.ReportAiScore(slot, score, game.MaxGameTime - game.CurrentTime);
        }
    }
}
