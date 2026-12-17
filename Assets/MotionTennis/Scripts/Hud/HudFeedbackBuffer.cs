using System;
using System.Collections.Generic;

namespace MotionTennis.Presentation
{
    public sealed class HudFeedbackBuffer
    {
        private sealed class Channel
        {
            public readonly Queue<string> Pending = new Queue<string>();
            public string Text = "";
            public double Until;
            public void Step(double now)
            {
                if (!string.IsNullOrEmpty(Text) && now < Until) return;
                Text = Pending.Count > 0 ? Pending.Dequeue() : ""; Until = now + 1.4;
            }
            public void Clear() { Pending.Clear(); Text = ""; Until = 0; }
        }
        private readonly VisualEventHistory history = new VisualEventHistory(2048);
        private readonly Channel point = new Channel(), teamA = new Channel(), teamB = new Channel();
        private string scenario;
        private Guid session;
        private ulong epoch;
        public int AcceptedEvents { get; private set; }
        public bool Backlog { get; private set; }
        public string PointText => point.Text;
        public string TeamAText => teamA.Text;
        public string TeamBText => teamB.Text;
        public void Present(PresentationFrame frame, double now)
        {
            if (frame == null) { point.Clear(); teamA.Clear(); teamB.Clear(); return; }
            if (frame.Snapshot.GameSessionId != session || frame.WriterEpoch != epoch)
            {
                history.Clear(); AcceptedEvents = 0; Backlog = false;
                point.Clear(); teamA.Clear(); teamB.Clear();
                session = frame.Snapshot.GameSessionId; epoch = frame.WriterEpoch;
            }
            string nextScenario = frame.Hud?.Scenario ?? "Provider state";
            if (nextScenario != scenario) { point.Clear(); teamA.Clear(); teamB.Clear(); scenario = nextScenario; }
            foreach (var item in frame.OrderedEvents)
            {
                string text = item.Kind == RuleEventKind.ServeFault ? "Fault" : item.Kind == RuleEventKind.ServeLet ? "Let" :
                    item.Kind == RuleEventKind.PointAwarded && item.Team.HasValue ? "Point Team " + item.Team.Value : null;
                if (text != null && history.TryRemember(item.Key)) Enqueue(point, text);
            }
            if (frame.Hud != null) foreach (var item in frame.Hud.TimingEvents)
                if (history.TryRemember(item.Key)) Enqueue((int)item.Slot <= 2 ? teamA : teamB, item.Slot + " / " + HudText.Timing(item.Result));
            point.Step(now); teamA.Step(now); teamB.Step(now);
        }
        private void Enqueue(Channel channel, string message)
        {
            if (channel.Pending.Count >= 256) { Backlog = true; return; }
            channel.Pending.Enqueue(message); AcceptedEvents++;
        }
    }
}
