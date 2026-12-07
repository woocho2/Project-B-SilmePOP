using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 대기실 방장 전용 방 설정 수정 팝업: 제목, 인원(1~4), 목표 합(랜덤 / 10~15) 변경.
public class Room_EditPanel : MonoBehaviour
{
    [SerializeField] private TMP_InputField input_roomName;
    [SerializeField] private Toggle[] toggles_maxPlayers = new Toggle[0];
    [SerializeField] private Toggle[] toggles_targetSum = new Toggle[0];
    [SerializeField] private Button btn_apply;
    [SerializeField] private Button btn_close;

    private void Awake()
    {
        UIButtons.Bind(btn_apply, SubmitChanges);
        UIButtons.Bind(btn_close, Close);
        if (input_roomName != null) input_roomName.onValueChanged.AddListener(_ => UpdateApplyButton());

        ToggleOptionGroup.BindExclusive(toggles_maxPlayers, UpdateApplyButton);
        ToggleOptionGroup.BindExclusive(toggles_targetSum, UpdateApplyButton);
    }

    public void Open(RoomInfo room)
    {
        if (room == null) return;

        if (input_roomName != null) input_roomName.SetTextWithoutNotify(room.roomName ?? string.Empty);
        ToggleOptionGroup.SelectByValue(toggles_maxPlayers, room.maxPlayers);
        ToggleOptionGroup.SelectByValue(toggles_targetSum, room.IsRandomTargetSum ? GameRules.RandomTargetSum : room.targetSum);
        UpdateApplyButton();
        PanelTransition.Show(gameObject);
    }

    public void Close()
    {
        PanelTransition.Hide(gameObject);
    }

    public void CloseImmediate()
    {
        PanelTransition.SetImmediate(gameObject, false);
    }

    private void UpdateApplyButton()
    {
        int maxPlayers = ToggleOptionGroup.SelectedValue(toggles_maxPlayers);
        int targetSum = ToggleOptionGroup.SelectedValue(toggles_targetSum);
        bool ready = !string.IsNullOrWhiteSpace(RoomNameInput())
            && maxPlayers > 0
            && GameRules.IsValidRoomTargetSum(targetSum);
        UIButtons.SetInteractable(btn_apply, ready);
    }

    private string RoomNameInput()
    {
        return input_roomName != null ? input_roomName.text : string.Empty;
    }

    private void SubmitChanges()
    {
        NetworkManager network = NetworkManager.Instance;
        if (network == null || !network.IsHost) return;

        string roomName = RoomNameInput();
        int maxPlayers = ToggleOptionGroup.SelectedValue(toggles_maxPlayers);
        int targetSum = ToggleOptionGroup.SelectedValue(toggles_targetSum);
        if (string.IsNullOrWhiteSpace(roomName) || maxPlayers <= 0 || !GameRules.IsValidRoomTargetSum(targetSum)) return;

        UIButtons.SetInteractable(btn_apply, false);
        network.UpdateRoomSettings(roomName, maxPlayers, targetSum, ok =>
        {
            if (this == null) return;
            UpdateApplyButton();
            if (ok) Close();
        });
    }
}
