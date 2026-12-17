using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MotionTennis.Presentation.Tests
{
    // User-run provider lifecycle regression. No sockets or Python process are started.
    public sealed class RallyPracticePauseTests
    {
        [UnityTest] public IEnumerator ReadinessLossPreservesTheRallyAndResumeExcludesElapsedWallTime()
        {
            yield return SceneManager.LoadSceneAsync("MotionTennisRallyPractice");
            yield return null;
            Assert.That(Application.isFocused,Is.True,"Run this PlayMode check with Unity focused.");
            var shell=Object.FindFirstObjectByType<PresentationShell>();
            var provider=Object.FindFirstObjectByType<RallyPracticeProvider>();
            Assert.That(provider,Is.Not.Null);
            var fixtureObject=new GameObject("Test / readiness only / no transport");
            var fixture=fixtureObject.AddComponent<RallyReadinessFixture>();
            Keyboard addedKeyboard=Keyboard.current==null?InputSystem.AddDevice<Keyboard>():null;
            try
            {
                shell.Bindings.LocalPreview.onClick.Invoke();
                shell.Lobby.SetLocalAdapterOverride(fixture);
                yield return null;yield return null;
                shell.Lobby.RequestStart();
                for(int i=0;i<6;i++)yield return null;
                Assert.That(provider.Active,Is.True);var simulation=provider.Simulation;
                // Put the ball in motion before interrupting the readiness proof.
                simulation.Enqueue(simulation.Server,simulation.Seconds+.02,true);
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(simulation.Phase,Is.EqualTo(PracticePhase.Toss));
                fixture.Ready=false;
                yield return null;yield return new WaitForEndOfFrame();
                Assert.That(provider.Paused,Is.True);Assert.That(shell.LastFrame.Snapshot.Phase,Is.EqualTo(MatchPhase.Paused));
                ulong tick=simulation.Tick,rally=simulation.RallyId,contact=simulation.ContactId,toss=simulation.TossId;
                double seconds=simulation.Seconds;var ball=simulation.BallPosition;var velocity=simulation.BallVelocity;
                var positions=Enumerable.Range(1,4).Select(i=>simulation.Position((PlayerSlot)i)).ToArray();
                Guid session=shell.LastFrame.Snapshot.GameSessionId;
                yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();
                Assert.That(provider.Simulation,Is.SameAs(simulation));Assert.That(simulation.Tick,Is.EqualTo(tick));
                Assert.That(simulation.BallPosition,Is.EqualTo(ball));Assert.That(simulation.BallVelocity,Is.EqualTo(velocity));
                for(int i=1;i<=4;i++)Assert.That(simulation.Position((PlayerSlot)i),Is.EqualTo(positions[i-1]));
                Assert.That(shell.TeamA.LastFrame,Is.SameAs(shell.TeamB.LastFrame));
                fixture.Ready=true;
                yield return null;yield return new WaitForEndOfFrame();
                Assert.That(provider.Paused,Is.False);Assert.That(provider.Simulation,Is.SameAs(simulation));
                Assert.That(simulation.Tick,Is.EqualTo(tick),"The resume frame must not catch up the interruption.");
                Assert.That(simulation.RallyId,Is.EqualTo(rally));Assert.That(simulation.ContactId,Is.EqualTo(contact));Assert.That(simulation.TossId,Is.EqualTo(toss));
                Assert.That(shell.LastFrame.Snapshot.GameSessionId,Is.EqualTo(session));
                Assert.That(shell.TeamA.LastFrame,Is.SameAs(shell.TeamB.LastFrame));
                yield return new WaitForSecondsRealtime(.05f);yield return new WaitForEndOfFrame();
                Assert.That(simulation.Seconds,Is.GreaterThan(seconds));
                Assert.That(simulation.Seconds-seconds,Is.LessThan(.2),"The paused wall-clock interval must stay excluded.");
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                provider.StopPractice();shell.ShowScreen(ShellScreen.Lobby);shell.Lobby.SetLocalAdapterOverride(null);
                if(addedKeyboard!=null)InputSystem.RemoveDevice(addedKeyboard);
                Object.Destroy(fixtureObject);
            }
        }
    }
    public sealed class RallyReadinessFixture : MonoBehaviour,ILobbyStatusControlAdapter
    {
        public bool Ready=true;
        private bool? previous;
        private ulong revision;
        private LobbySnapshot snapshot;
        public bool IsMock => true;
        public string DisplayName => "TEST / keyboard readiness fixture";
        public string UnavailableReason => "Test fixture unavailable.";
        public bool TryGetSnapshot(out LobbySnapshot value)
        {
            if(previous!=Ready)
            {
                previous=Ready;
                snapshot=new LobbySnapshot(++revision,MockMatchProvider.CreateFixture(MockFixture.Ready).Snapshot.Configuration.Players.Select(b=>
                    new LobbySlot(b.Slot,"Fixture "+b.Slot,b.RightHand,LobbyInput.Keyboard,Ready?LobbyStage.Ready:LobbyStage.Disconnected,
                        new LobbyCandidate("Fixture",b.ControllerId,b.ControllerSessionId,b.TrackingSessionId,b.PersonId),reason:Ready?"Ready":"Fixture offline")),
                    Array.Empty<LobbyCandidate>(),true,"TEST / readiness only");
            }
            value=snapshot;return true;
        }
        public bool Submit(LobbyCommand command,out string reason)
        { reason="Readiness fixture has no control commands.";return false; }
    }
}
