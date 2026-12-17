using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    public sealed class LobbySlotCard : MonoBehaviour
    {
        public PlayerSlot Slot;
        public TMP_Text SlotLabel, PlayerName, HandInput, Connection, Calibration, Readiness;
        public Button Select, ChangeHand, Retry, Details;
        public Image SelectedBorder;
        public RectTransform RacketPreview;
        public void Bind(LobbySlot state, bool mock, bool safe, bool selected, MotionTennisTheme theme,bool network=false)
        {
            state = state ?? new LobbySlot(Slot);
            SlotLabel.text = Slot.ToString(); PlayerName.text = "Player name: " + state.Name;
            string source = state.Input == LobbyInput.Keyboard ? "Keyboard [" + PlayerSlotView.KeyFor(Slot) + "]" :
                state.Input == LobbyInput.PhysicsPreview ? "Pi UDP racket "+state.Identity?.ControllerId+" / key "+PlayerSlotView.KeyFor(Slot) :
                state.Input == LobbyInput.MockController ? (network?"Pi Mock racket "+state.Identity?.ControllerId+" / swing key ":"Mock controller / preview key ") + PlayerSlotView.KeyFor(Slot) :
                state.Input == LobbyInput.RealController ? "Controller" : "No input assigned";
            HandInput.text = (state.RightHand ? "Right" : "Left") + " hand   /   " + source;
            Connection.text = "Connection: " + (network&&state.Occupied&&state.Stage!=LobbyStage.Disconnected?"Detected via Pi / ID "+state.Identity?.ControllerId:state.Input == LobbyInput.Keyboard ? "Assigned locally" : StageLabel(state.Stage));
            Calibration.text = "Calibration: " + (state.Input == LobbyInput.Keyboard ? "Not required / keyboard" :
                state.Input == LobbyInput.PhysicsPreview ? "Pi ID "+state.CalibrationId+" / not verified" :
                state.CalibrationValid ? (mock ? "Valid (Mock)" : "Valid") : state.Occupied ? "Pending / revalidation required" : "Not started");
            bool ready = state.Stage == LobbyStage.Ready && (mock && (state.Input == LobbyInput.Keyboard || state.HasLocalPreviewEvidence) ||
                state.HasValidBarriers && (mock || state.Input == LobbyInput.RealController));
            Readiness.text = ready ? state.Input == LobbyInput.Keyboard ? "Ready / LOCAL KEYBOARD" :
                state.Input == LobbyInput.PhysicsPreview ? "Ready / LOCAL UDP PREVIEW" : mock ? "Ready / MOCK barriers accepted" : "Ready / CONNECTED evidence" : "Not ready / " + StageLabel(state.Stage);
            Readiness.color = ready ? state.Input == LobbyInput.MockController ? MotionTennisTheme.Hex("98452F") : theme.Ready : theme.MutedInk;
            SelectedBorder.enabled = selected;
            ChangeHand.interactable = safe; Retry.interactable = safe && state.Occupied && state.Input != LobbyInput.Keyboard;
            Details.interactable = true; Select.interactable = true;
            var p = RacketPreview.anchoredPosition; p.x = state.RightHand ? 82 : -2; RacketPreview.anchoredPosition = p;
        }
        public static string StageLabel(LobbyStage stage) => stage == LobbyStage.AwaitingConfirmation ? "Awaiting confirmation" :
            stage == LobbyStage.AwaitingInstallAck ? "Awaiting installation ACK" : stage == LobbyStage.AwaitingResume ? "Awaiting resume" :
            stage == LobbyStage.Empty ? "Waiting for player" : stage.ToString();
    }
}
