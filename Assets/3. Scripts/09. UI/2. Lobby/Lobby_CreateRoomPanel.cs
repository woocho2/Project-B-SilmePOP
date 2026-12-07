using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 방 만들기 패널: 제목, 인원 토글, 목표 합 토글(랜덤 / 10~15), 생성하기, 닫기. CreatePanel에 붙임.
// 열릴 때마다 제목을 비우고 인원 토글을 끄며 목표 합은 기본값(랜덤)으로 맞춤.
public class Lobby_CreateRoomPanel : MonoBehaviour
{
    [SerializeField] private TMP_InputField input_roomName;
    [Tooltip("인원수 토글 Player1 ~ 4. 토글(또는 자식)의 글자에 적힌 숫자가 방 최대 인원이 됨")]
    [SerializeField] private Toggle[] toggles_maxPlayers = new Toggle[0];
    [Tooltip("목표 합 토글 TargetSumRandom + TargetSum10 ~ 15. 숫자가 없으면 랜덤(0)")]
    [SerializeField] private Toggle[] toggles_targetSum = new Toggle[0];
    [SerializeField] private Button btn_createRoomConfirm;
    [Tooltip("방을 만들지 않고 메뉴로 돌아감")]
    [SerializeField] private Button btn_createRoomClose;

    private void Awake()
    {
        UIButtons.Bind(btn_createRoomConfirm, SubmitCreateRoom);
        UIButtons.Bind(btn_createRoomClose, () => UIManager_Lobby.Instance.ShowMainMenu());
        if (input_roomName != null) input_roomName.onValueChanged.AddListener(_ => UpdateCreateButton());

        ToggleOptionGroup.BindExclusive(toggles_maxPlayers, UpdateCreateButton);
        ToggleOptionGroup.BindExclusive(toggles_targetSum, UpdateCreateButton);
    }

    private void OnEnable()
    {
        if (input_roomName != null) input_roomName.SetTextWithoutNotify(string.Empty);
        ToggleOptionGroup.SelectByValue(toggles_maxPlayers, ToggleOptionGroup.Unselected);
        ToggleOptionGroup.SelectByValue(toggles_targetSum, GameRules.RandomTargetSum);
        UpdateCreateButton();
    }

    private void UpdateCreateButton()
    {
        int maxPlayers = ToggleOptionGroup.SelectedValue(toggles_maxPlayers);
        int targetSum = ToggleOptionGroup.SelectedValue(toggles_targetSum);
        bool ready = !string.IsNullOrWhiteSpace(RoomNameInput())
            && maxPlayers > 0
            && GameRules.IsValidRoomTargetSum(targetSum);
        UIButtons.SetInteractable(btn_createRoomConfirm, ready);
    }

    private string RoomNameInput()
    {
        return input_roomName != null ? input_roomName.text : string.Empty;
    }

    private void SubmitCreateRoom()
    {
        NetworkManager network = NetworkManager.SignedIn(this);
        if (network == null) return;

        string roomName = RoomNameInput();
        int maxPlayers = ToggleOptionGroup.SelectedValue(toggles_maxPlayers);
        int targetSum = ToggleOptionGroup.SelectedValue(toggles_targetSum);
        if (string.IsNullOrWhiteSpace(roomName) || maxPlayers <= 0 || !GameRules.IsValidRoomTargetSum(targetSum)) return;

        UIButtons.SetInteractable(btn_createRoomConfirm, false);
        network.CreateRoom(roomName, maxPlayers, targetSum, room =>
        {
            if (this == null) return;   // 응답이 오기 전에 씬이 바뀜
            UpdateCreateButton();
            if (room != null) UIManager_Lobby.Instance.GoToRoomScene();   // 실패 사유는 NetworkManager.ErrorOccurred로 옴
        });
    }
}
