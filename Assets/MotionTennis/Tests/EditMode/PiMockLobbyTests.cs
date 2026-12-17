using System;
using System.Linq;
using MotionTennis.Protocol.V04;
using NUnit.Framework;
using System.Reflection;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    // User-run assignment/evidence regressions; no sockets, scenes or hardware.
    public sealed class PiMockLobbyTests
    {
        [Test] public void NetworkPreviewFocusChangesRetireKeyboardEdgesWithoutPausingOrReplacingTheSimulation()
        {
            var root=new GameObject("Focus regression / no sockets");root.SetActive(false);
            var settings=ScriptableObject.CreateInstance<RallyPracticeSettings>();
            var court=ScriptableObject.CreateInstance<CourtArtSettings>();settings.CourtArt=court;
            var provider=root.AddComponent<RallyPracticeProvider>();
            const BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
            var simulationField=typeof(RallyPracticeProvider).GetField("simulation",hidden);
            try
            {
                var shell=root.AddComponent<PresentationShell>();var lobby=root.AddComponent<LobbyCoordinator>();
                lobby.Configure(shell,null);shell.ConfigureLobby(lobby);
                var adapter=root.AddComponent<PiMockLobbyAdapter>();adapter.Configure(null,lobby);lobby.SetLocalAdapterOverride(adapter);
                typeof(RallyPracticeProvider).GetField("shell",hidden).SetValue(provider,shell);
                var simulation=new RallyPracticeSimulation(settings);simulationField.SetValue(provider,simulation);
                var focus=typeof(RallyPracticeProvider).GetMethod("OnApplicationFocus",hidden);
                Assert.That(lobby.UsesNetworkRackets,Is.True);
                simulation.Enqueue(simulation.Server,.1,true);
                focus.Invoke(provider,new object[]{false});
                Assert.That(provider.Simulation,Is.SameAs(simulation));Assert.That(provider.Paused,Is.False);
                Assert.That(provider.PauseCount,Is.Zero);Assert.That(simulation.Tick,Is.Zero);
                simulation.AdvanceTo(.2);
                Assert.That(simulation.Phase,Is.EqualTo(PracticePhase.Ready),"A queued keyboard press cannot leak through focus loss.");
                simulation.Enqueue(simulation.Server,.3,true);
                focus.Invoke(provider,new object[]{true});
                Assert.That(provider.Simulation,Is.SameAs(simulation));Assert.That(provider.Paused,Is.False);Assert.That(provider.PauseCount,Is.Zero);
                simulation.AdvanceTo(.4);
                Assert.That(simulation.Phase,Is.EqualTo(PracticePhase.Ready),"Old keyboard input is retired on focus return too.");
            }
            finally
            {
                simulationField.SetValue(provider,null);
                UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(settings);UnityEngine.Object.DestroyImmediate(court);
            }
        }
        private readonly Guid source=Guid.NewGuid(),game=Guid.NewGuid(),tracking=Guid.NewGuid();
        private LobbyCandidate Id(uint id,uint person) => new LobbyCandidate("Mock "+id,id,Guid.NewGuid(),tracking,person);
        private void Reserve(RacketAssignments model,PlayerSlot slot,LobbyCandidate id)
        { Assert.That(model.Reserve(slot,id,source,game,1,1,out var reason),Is.True,reason); }
        private void Confirm(RacketAssignments model,PlayerSlot slot)
        { Assert.That(model.Confirm(slot,model.At(slot).Token,true,out var reason),Is.True,reason); }
        private RacketAssignments Four()
        {
            var m=new RacketAssignments();for(int i=1;i<=4;i++) { Reserve(m,(PlayerSlot)i,Id((uint)(100+i),(uint)i));Confirm(m,(PlayerSlot)i); }return m;
        }
        private PiLobbyFrame Frame(RacketAssignments m,uint revision=7,bool active=true,bool clock=true,Guid? newSource=null,bool changedHand=false,bool staleController=false)
        {
            var bindings=m.Bindings.ToList();
            if(changedHand)
            { var b=bindings[0];bindings[0]=new PiRosterBinding(b.Slot,b.ControllerId,b.BootSession,b.TrackingSession,b.PersonId,b.AssociationVersion,b.CalibrationId,!b.RightHand); }
            var controllers=m.Bindings.Select(b=>new PiControllerInfo(b.ControllerId,b.BootSession,b.CalibrationId,b.AssociationVersion,3,!staleController||b.ControllerId!=101)).ToList();
            return new PiLobbyFrame(newSource??source,game,tracking,true,true,clock,true,false,!active,active,revision,"","fixture",controllers,
                new uint[]{1,2,3,4}.ToList(),bindings);
        }
        [Test] public void ArrivalOrderDoesNotChooseTeamsAndDuplicateControllerPersonOrOccupiedSlotIsRejected()
        {
            var m=new RacketAssignments();var racket=Id(104,4);Reserve(m,PlayerSlot.A1,racket);
            Assert.That(m.At(PlayerSlot.A1).Identity.ControllerId,Is.EqualTo(104));
            Assert.That(m.Reserve(PlayerSlot.B1,racket,source,game,1,1,out var reason),Is.False);Assert.That(reason,Does.Contain("Controller"));
            var duplicatePerson=new LobbyCandidate("Duplicate",103,Guid.NewGuid(),tracking,4);
            Assert.That(m.Reserve(PlayerSlot.B1,duplicatePerson,source,game,1,1,out reason),Is.False);Assert.That(reason,Does.Contain("Person"));
            Assert.That(m.Reserve(PlayerSlot.A1,Id(102,2),source,game,1,1,out reason),Is.False);Assert.That(reason,Does.Contain("occupied"));
            Assert.That(m.At(PlayerSlot.B1),Is.Null);
        }
        [Test] public void ConfirmationAloneCannotStartAndExactNetworkResumeEvidenceIsRequired()
        {
            var m=Four();Assert.That(m.AllConfirmed,Is.True);
            Assert.That(m.ReadyProof(Frame(m,revision:0),7,source,game),Is.False,"UI confirmation is not an installation ACK.");
            Assert.That(m.InstalledMatches(Frame(m,active:false),7,source,game),Is.True);
            Assert.That(m.ReadyProof(Frame(m,active:false),7,source,game),Is.False,"Installation alone is not resumed readiness.");
            Assert.That(m.ReadyProof(Frame(m,clock:false),7,source,game),Is.False);
            Assert.That(m.ReadyProof(Frame(m,changedHand:true),7,source,game),Is.False);
            Assert.That(m.ReadyProof(Frame(m,newSource:Guid.NewGuid()),7,source,game),Is.False);
            Assert.That(m.ReadyProof(Frame(m,staleController:true),7,source,game),Is.False);
            Assert.That(m.ReadyProof(Frame(m),7,source,game),Is.True);
        }
        [Test] public void ReconnectPreservesReservedIdAndRequiresNewConfirmationWithoutAcceptingOldToken()
        {
            var m=Four();var old=m.At(PlayerSlot.A1);var other=Id(105,5);
            Assert.That(m.Revalidate(PlayerSlot.A1,other,source,game,1,1,out _),Is.False);
            Assert.That(m.At(PlayerSlot.A1),Is.SameAs(old));
            var rebooted=Id(101,1);
            Assert.That(m.Revalidate(PlayerSlot.A1,rebooted,Guid.NewGuid(),game,2,1,out var reason),Is.True,reason);
            Assert.That(m.AllConfirmed,Is.False);Assert.That(m.Bindings,Is.Empty);
            Assert.That(m.At(PlayerSlot.A1).Identity.BootSession,Is.EqualTo(rebooted.BootSession));
            Assert.That(m.Confirm(PlayerSlot.A1,old.Token,true,out _),Is.False);
            Confirm(m,PlayerSlot.A1);Assert.That(m.AllConfirmed,Is.True);
        }
        [Test] public void HandChangeReassignmentAndRejectedConfirmationRequireFreshReview()
        {
            var m=new RacketAssignments();Reserve(m,PlayerSlot.A1,Id(101,1));var token=m.At(PlayerSlot.A1).Token;
            Assert.That(m.Confirm(PlayerSlot.A1,token,false,out _),Is.True);
            Assert.That(m.Confirm(PlayerSlot.A1,token,true,out _),Is.False);
            var current=m.At(PlayerSlot.A1).Identity;
            Assert.That(m.Revalidate(PlayerSlot.A1,current,source,game,1,1,out _),Is.True);Confirm(m,PlayerSlot.A1);
            m.ChangeHand(PlayerSlot.A1);Assert.That(m.At(PlayerSlot.A1).Confirmed,Is.False);Assert.That(m.At(PlayerSlot.A1).RightHand,Is.False);
            Assert.That(m.Reassign(PlayerSlot.A1,PlayerSlot.B2,out _),Is.True);
            Assert.That(m.At(PlayerSlot.A1),Is.Null);Assert.That(m.At(PlayerSlot.B2).Identity.ControllerId,Is.EqualTo(101));
            Assert.That(m.At(PlayerSlot.B2).Confirmed,Is.False);Assert.That(m.At(PlayerSlot.B2).RightHand,Is.False);
        }
        private PiLobbyFrame Restarted(RacketAssignments model,bool missing=false,bool stale=false,bool clock=true,Guid? newGame=null)
        {
            return new PiLobbyFrame(Guid.NewGuid(),newGame??game,Guid.NewGuid(),true,true,clock,true,false,true,false,0,"install roster","restart",
                model.Bindings.Where(b=>!missing||b.Slot!=4).Reverse().Select(b=>new PiControllerInfo(b.ControllerId,Guid.NewGuid(),2,3,3,!stale||b.Slot!=4)).ToList(),
                new uint[]{1,2,3,4}.ToList(),new System.Collections.Generic.List<PiRosterBinding>());
        }
        [Test] public void InMatchMockRecoveryKeepsReviewedSlotsPeopleAndHandsButRequiresNewNetworkBarriers()
        {
            var m=new RacketAssignments();uint[] ids={104,102,103,101};
            for(int i=1;i<=4;i++) { Reserve(m,(PlayerSlot)i,Id(ids[i-1],ids[i-1]-100));if(i==2)m.ChangeHand((PlayerSlot)i);Confirm(m,(PlayerSlot)i); }
            var reviewed=m.Bindings;var old=m.At(PlayerSlot.A1);var restarted=Restarted(m);
            Assert.That(m.TryRestoreMockBindings(restarted,reviewed,out var reason),Is.True,reason);
            for(int i=1;i<=4;i++)
            {
                var b=reviewed[i-1];var s=m.At((PlayerSlot)i);
                Assert.That(s.Identity.ControllerId,Is.EqualTo(b.ControllerId));Assert.That(s.Identity.PersonId,Is.EqualTo(b.PersonId));
                Assert.That(s.RightHand,Is.EqualTo(b.RightHand));Assert.That(s.Source,Is.EqualTo(restarted.Source));
                Assert.That(s.Identity.TrackingSession,Is.EqualTo(restarted.Tracking));
                Assert.That(s.Identity.BootSession,Is.EqualTo(restarted.Controllers.Single(c=>c.Id==b.ControllerId).Boot));
            }
            Assert.That(m.At(PlayerSlot.A1).Token,Is.Not.EqualTo(old.Token));
            Assert.That(m.At(PlayerSlot.A1).Identity.ControllerId,Is.EqualTo(104),"Recovery cannot derive A1 from controller 101.");
            Assert.That(m.At(PlayerSlot.A2).RightHand,Is.False);
            Assert.That(m.ReadyProof(restarted,7,restarted.Source,game),Is.False,"Refreshing a mock binding is neither an install nor a Resume ACK.");
            var installed=new PiLobbyFrame(restarted.Source,game,restarted.Tracking,true,true,true,true,false,true,false,8,"","installed",
                restarted.Controllers.ToList(),restarted.Persons.ToList(),m.Bindings.ToList());
            Assert.That(m.InstalledMatches(installed,8,restarted.Source,game),Is.True);
            Assert.That(m.ReadyProof(installed,8,restarted.Source,game),Is.False);
            var resumed=new PiLobbyFrame(restarted.Source,game,restarted.Tracking,true,true,true,true,false,false,true,8,"","resumed",
                restarted.Controllers.ToList(),restarted.Persons.ToList(),m.Bindings.ToList());
            Assert.That(m.ReadyProof(resumed,8,restarted.Source,game),Is.True);
        }
        [Test] public void MockRecoveryIsAtomicAndDoesNotReplaceMissingStaleOrChangedReviewedIdentities()
        {
            var m=Four();var reviewed=m.Bindings;var original=Enumerable.Range(1,4).Select(i=>m.At((PlayerSlot)i)).ToArray();
            foreach(var frame in new[]{Restarted(m,missing:true),Restarted(m,stale:true),Restarted(m,clock:false),Restarted(m,newGame:Guid.NewGuid())})
            {
                Assert.That(m.TryRestoreMockBindings(frame,reviewed,out _),Is.False);
                for(int i=1;i<=4;i++)Assert.That(m.At((PlayerSlot)i),Is.SameAs(original[i-1]));
            }
            var b=reviewed[0];reviewed[0]=new PiRosterBinding(b.Slot,999,b.BootSession,b.TrackingSession,b.PersonId,b.AssociationVersion,b.CalibrationId,b.RightHand);
            Assert.That(m.TryRestoreMockBindings(Restarted(m),reviewed,out _),Is.False);
            Assert.That(m.At(PlayerSlot.A1),Is.SameAs(original[0]));
        }
    }
}
