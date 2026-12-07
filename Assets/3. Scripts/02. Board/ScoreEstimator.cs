using System.Collections.Generic;

/// <summary>
/// 판의 초기 배치를 바탕으로 한 판에서 현실적으로 달성 가능한 최대 점수를 추정한다.
/// 실시간 레이싱 순위표의 결승선(100%) 기준으로 사용한다.
/// </summary>
public static class ScoreEstimator
{
    private const int MinEstimatedScore = 40;

    /// <summary>
    /// 보드를 복제해 탐욕적 최선 수만 소거하며 예상 최대 점수를 계산한다.
    /// </summary>
    public static int EstimateMaxScore(BoardModel initialBoard, int targetSum, SkillSet initialSkills = null)
    {
        if (initialBoard == null) return 150;

        BoardModel sim = initialBoard.Clone();
        int total = 0;

        for (int step = 0; step < GameRules.CellCount; step++)
        {
            List<BoardRect> candidates = MatchFinder.FindAll(sim, targetSum);
            if (candidates.Count == 0) break;

            int bestScore = int.MinValue;
            int bestCount = int.MaxValue;
            List<BoardSlime> bestSlimes = null;

            foreach (BoardRect rect in candidates)
            {
                List<BoardSlime> slimes = sim.GetSlimesInCells(rect.GetCells());
                int score = ScoreCalculator.Calculate(slimes, targetSum);
                if (score > bestScore || (score == bestScore && slimes.Count < bestCount))
                {
                    bestScore = score;
                    bestCount = slimes.Count;
                    bestSlimes = slimes;
                }
            }

            if (bestSlimes == null || bestScore <= 0) break;

            total += bestScore;
            sim.Remove(bestSlimes);
        }

        total += EstimateSkillBonus(initialSkills, targetSum);
        return total < MinEstimatedScore ? MinEstimatedScore : total;
    }

    private static int EstimateSkillBonus(SkillSet skills, int targetSum)
    {
        if (skills == null || skills.Available == null) return 0;

        int bonus = 0;
        foreach (SkillType type in skills.Available)
        {
            int uses = skills.UsesLeft(type);
            if (uses <= 0) continue;
            switch (type)
            {
                case SkillType.Joker:
                    bonus += targetSum * GameRules.JokerTargetMultiplier * uses;
                    break;
                case SkillType.Destroy:
                    bonus += 2 * uses;
                    break;
                case SkillType.Transform:
                case SkillType.Merge:
                case SkillType.NumberChange:
                    bonus += 6 * uses;
                    break;
            }
        }
        return bonus;
    }

    /// <summary>
    /// 순위 순서의 점수 목록을 [startX..finishX] 트랙 좌표로 변환하며 인접 주자 간 최소 간격을 유지한다.
    /// </summary>
    public static float[] ResolveTrackPositions(IReadOnlyList<int> scores, IReadOnlyList<bool> forfeited, int maxScore, float startX, float finishX, float minGap)
    {
        int count = scores != null ? scores.Count : 0;
        float[] xs = new float[count];
        if (count == 0) return xs;

        float safeMax = maxScore > 1 ? maxScore : 1f;
        float span = finishX > startX ? finishX - startX : 0f;
        float gap = count > 1 ? System.Math.Min(minGap, span / (count - 1)) : 0f;

        for (int i = 0; i < count; i++)
        {
            bool isForfeited = forfeited != null && i < forfeited.Count && forfeited[i];
            float progress = isForfeited ? 0f : System.Math.Max(0f, System.Math.Min(1f, scores[i] / safeMax));
            xs[i] = startX + span * progress;
        }

        for (int i = 1; i < count; i++)
        {
            xs[i] = System.Math.Min(xs[i], xs[i - 1] - gap);
        }

        if (xs[count - 1] < startX)
        {
            xs[count - 1] = startX;
            for (int i = count - 2; i >= 0; i--)
            {
                xs[i] = System.Math.Max(xs[i], xs[i + 1] + gap);
            }
        }

        if (xs[0] > finishX)
        {
            xs[0] = finishX;
            for (int i = 1; i < count; i++)
            {
                xs[i] = System.Math.Min(xs[i], xs[i - 1] - gap);
            }
        }

        return xs;
    }
}
