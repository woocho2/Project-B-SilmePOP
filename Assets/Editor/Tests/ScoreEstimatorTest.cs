using NUnit.Framework;

public class ScoreEstimatorTest
{
    [Test]
    public void EstimateMaxScore_ReturnsPositiveAndDoesNotMutateOriginalBoard()
    {
        BoardModel board = BoardGenerator.Generate(12345);
        int estimated = ScoreEstimator.EstimateMaxScore(board, 10);

        Assert.GreaterOrEqual(estimated, 40);
        // 원본 보드의 첫 칸이 그대로 남아 있어야 함
        Assert.IsNotNull(board.GetSlimeAt(0));
    }

    [Test]
    public void EstimateMaxScore_WithJokerSkill_IncludesJokerPotential()
    {
        BoardModel board = BoardGenerator.Generate(54321);
        int withoutSkill = ScoreEstimator.EstimateMaxScore(board, 12);
        SkillSet withJoker = new SkillSet(54321, new[] { SkillType.Joker });
        int withSkillEstimate = ScoreEstimator.EstimateMaxScore(board, 12, withJoker);

        Assert.Greater(withSkillEstimate, withoutSkill);
    }

    [Test]
    public void ResolveTrackPositions_SeparatesTiedPlayersAndOrdersLeaderAhead()
    {
        int[] scores = { 0, 0, 0 };
        bool[] forfeited = { false, false, false };
        float[] xs = ScoreEstimator.ResolveTrackPositions(scores, forfeited, 200, 200f, 1200f, 120f);

        Assert.AreEqual(3, xs.Length);
        Assert.GreaterOrEqual(xs[0] - xs[1], 119.9f);
        Assert.GreaterOrEqual(xs[1] - xs[2], 119.9f);
        Assert.GreaterOrEqual(xs[2], 200f);
    }
}
