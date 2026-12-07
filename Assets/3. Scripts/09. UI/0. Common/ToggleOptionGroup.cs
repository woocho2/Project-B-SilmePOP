using System;
using TMPro;
using UnityEngine.UI;

// 여러 토글 중 하나만 선택되게 묶고, 라벨에서 숫자(또는 랜덤=0)를 읽는 공용 도우미.
public static class ToggleOptionGroup
{
    public const int Unselected = -1;

    public static void BindExclusive(Toggle[] group, Action onChanged)
    {
        if (group == null) return;
        foreach (Toggle toggle in group)
        {
            if (toggle == null) continue;
            toggle.onValueChanged.RemoveAllListeners();
            toggle.onValueChanged.AddListener(isOn =>
            {
                if (isOn)
                {
                    foreach (Toggle other in group)
                    {
                        if (other != null && other != toggle) other.SetIsOnWithoutNotify(false);
                    }
                }
                onChanged?.Invoke();
            });
        }
    }

    public static void SelectByValue(Toggle[] group, int targetValue)
    {
        if (group == null) return;
        foreach (Toggle toggle in group)
        {
            if (toggle == null) continue;
            bool match = targetValue != Unselected && ReadValue(toggle) == targetValue;
            toggle.SetIsOnWithoutNotify(match);
        }
    }

    public static int SelectedValue(Toggle[] group)
    {
        if (group == null) return Unselected;
        foreach (Toggle toggle in group)
        {
            if (toggle == null || !toggle.isOn) continue;
            return ReadValue(toggle);
        }
        return Unselected;
    }

    public static int ReadValue(Toggle toggle)
    {
        TMP_Text label = toggle != null ? toggle.GetComponentInChildren<TMP_Text>(true) : null;
        if (label == null || string.IsNullOrWhiteSpace(label.text)) return Unselected;

        int number = 0;
        bool hasDigit = false;
        foreach (char c in label.text)
        {
            if (char.IsDigit(c))
            {
                number = number * 10 + (c - '0');
                hasDigit = true;
            }
        }
        return hasDigit ? number : GameRules.RandomTargetSum;
    }
}
