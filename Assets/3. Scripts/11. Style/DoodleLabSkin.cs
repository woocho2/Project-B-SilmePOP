using UnityEngine;

// 판 위 슬라임의 색을 정하고, 프리팹에 연결된 그림에 적용한다.
public static class DoodleLabSkin
{
    private static readonly Color[] Palette =
    {
        new Color(0.72f, 0.95f, 0.34f), new Color(0.76f, 0.97f, 0.39f),
        new Color(0.69f, 0.92f, 0.31f), new Color(0.79f, 0.97f, 0.43f)
    };

    public static Color SlimeColor(Color selected, int number, SlimeType type = SlimeType.Basic)
    {
        switch (type)
        {
            case SlimeType.Merged: return new Color(0.30f, 0.50f, 0.95f);
        }
        if (!StyleSettings.UseDoodlePalette) return selected;
        return Palette[Mathf.Max(0, number - 1) % Palette.Length];
    }

    public static void ApplySlime(SlimeController slime)
    {
        if (slime == null) return;
        Color color = SlimeColor(StyleSettings.SelectedColor, slime.CurrentNumber, slime.CurrentType);
        slime.ApplyVisualSkin(color);
    }
}
