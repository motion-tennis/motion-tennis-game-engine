using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    public sealed class PlayerSlotView : MonoBehaviour
    {
        [SerializeField] private TMP_Text identity;
        [SerializeField] private TMP_Text binding;
        [SerializeField] private TMP_Text readiness;
        [SerializeField] private Image stripe;

        public void Configure(TMP_Text identityText, TMP_Text bindingText, TMP_Text readinessText, Image teamStripe)
        { identity = identityText; binding = bindingText; readiness = readinessText; stripe = teamStripe; }

        public void Bind(PlayerBinding player, MotionTennisTheme theme, bool isMock)
        {
            identity.text = player.Slot.ToString();
            binding.text = isMock
                ? $"Keyboard {KeyFor(player.Slot)}  |  {(player.RightHand ? "Right" : "Left")} hand"
                : $"Controller {player.ControllerId}  |  {(player.RightHand ? "Right" : "Left")} hand";
            readiness.text = isMock ? "Ready (mock)" : "Assigned / readiness unavailable";
            readiness.color = isMock ? theme.Ready : theme.MutedInk;
            stripe.color = player.Team == Team.A ? theme.TeamA : theme.TeamB;
        }

        public static string KeyFor(PlayerSlot slot) => slot == PlayerSlot.A1 ? "F" :
            slot == PlayerSlot.A2 ? "G" : slot == PlayerSlot.B1 ? "K" : "L";
    }
}
