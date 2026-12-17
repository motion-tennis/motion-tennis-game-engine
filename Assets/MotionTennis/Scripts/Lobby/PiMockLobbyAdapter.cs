using System;
using System.Collections.Generic;
using System.Linq;
using MotionTennis.PhysicsUdp;
using UnityEngine;

namespace MotionTennis.Presentation
{
    [Serializable]
    public sealed class MockRacketSuggestion
    {
        public PlayerSlot Slot;public uint ControllerId,MockPersonId;
        public MockRacketSuggestion(PlayerSlot slot,uint controller,uint person) { Slot=slot;ControllerId=controller;MockPersonId=person; }
    }
    // Historical component name retained for scene references. Local preview readiness
    // never claims a remote ACK, camera identity verification or clock synchronization.
    public sealed class PiMockLobbyAdapter : MonoBehaviour,ILobbyStatusControlAdapter
    {
        private sealed class Reservation
        {
            internal PhysicsIdentity Identity;
            internal Guid Token=Guid.NewGuid();
            internal bool Confirmed,Rejected;
        }
        private readonly Reservation[] reserved=new Reservation[4];
        private readonly bool[] right={true,true,true,true};
        private PiMockExchange exchange;
        private LobbyCoordinator coordinator;
        private PhysicsPeerFrame frame;
        private LobbySnapshot published;
        private ulong revision;
        private uint rosterRevision;
        private bool applied;
        private string signature="";
        private readonly Guid localGame=Guid.NewGuid();
        public bool IsMock => true;
        public bool IsRawDiagnosticMode => exchange?.RawUdpDiagnosticMode==true;
        public string DisplayName => IsRawDiagnosticMode?"RAW UDP DIAGNOSTICS / no controller assignment":"LOCAL PREVIEW / Physics UDP rackets / keyboard ball contacts";
        public string UnavailableReason => "Start pi_node or Tools/PiMock/pi_mock.py with the physics UDP contract.";
        public string RecoveryNotice { get; private set; }="Paused / waiting for the four reserved Pi UDP rackets.";
        public string MatchWarning { get; private set; }="";
        public bool CanContinueMatch => applied&&Enumerable.Range(0,4).All(Ready);
        public void Configure(PiMockExchange value,LobbyCoordinator lobby,MockRacketSuggestion[] ignoredLegacySuggestions=null)
        { exchange=value;coordinator=lobby; }
        public void ResetSourceBindings()
        {
            // An explicit source switch cannot inherit confirmations from the previous peer.
            Array.Clear(reserved,0,reserved.Length);applied=false;frame=null;
            rosterRevision++;published=null;signature="";
            RecoveryNotice="Input source changed. Assign and confirm the four reported controllers again.";
            MatchWarning="";
        }
        public uint SuggestedId(PlayerSlot slot) => frame?.ForSlot((int)slot-1).Input?.Identity.Controller??(uint)slot;
        public string DescribeSlot(PlayerSlot slot)
        {
            var sample=frame?.ForSlot((int)slot-1).Input;
            if(sample==null)return "No current Pi input available.";
            var id=sample.Identity;
            return "Reported: controller "+id.Controller+" / Pi slot "+(PlayerSlot)id.Slot+"\nPi session "+id.PiSession+
                " / controller boot "+id.Boot+"\nRun "+id.Run+" / association "+id.Association+" / calibration "+id.Calibration+
                "\nCamera person: "+(sample.Person==0?"unavailable":sample.Person.ToString())+
                " / "+(sample.PositionValid?"grip position available":"IMU only / no measured grip position");
        }
        public bool Accepts(PlayerSlot slot,PhysicsIdentity identity) => applied&&reserved[(int)slot-1]?.Confirmed==true&&
            reserved[(int)slot-1].Identity.SameBinding(identity);
        private bool Matches(int i) => frame!=null&&reserved[i]!=null&&frame.ForSlot(i).Input!=null&&
            reserved[i].Identity.SameBinding(frame.ForSlot(i).Input.Identity);
        private bool Ready(int i) => reserved[i]?.Confirmed==true&&Matches(i)&&frame.SlotFresh(i);
        // Tags for the local snapshot model, NOT wire UUIDs or tracking-session proofs.
        private static Guid LocalTag(ulong first,ulong second)
        {
            byte[] data=new byte[16];for(int i=0;i<8;i++) { data[i]=(byte)(first>>(8*i));data[i+8]=(byte)(second>>(8*i)); }
            if(data.All(b=>b==0))data[0]=1;return new Guid(data);
        }
        private LobbyCandidate Candidate(PhysicsInput input) => new LobbyCandidate("Racket "+input.Identity.Controller+" / Pi slot "+
            (PlayerSlot)input.Identity.Slot+" / "+(input.Person==0?"person unavailable":"reported person "+input.Person),input.Identity.Controller,
            LocalTag(input.Identity.PiSession,input.Identity.Boot),LocalTag(input.Identity.PiSession,input.Identity.Run),
            input.Person==0?input.Identity.Slot:input.Person);
        public bool TryGetSnapshot(out LobbySnapshot snapshot)
        {
            frame=exchange?.Frame;var slots=new List<LobbySlot>();var candidates=new List<LobbyCandidate>();
            MatchWarning="";RecoveryNotice="Paused / waiting for current samples from the same four confirmed Pi bindings.";
            for(int i=0;i<4;i++)
            {
                var input=frame?.ForSlot(i).Input;if(input!=null&&frame.SlotFresh(i))candidates.Add(Candidate(input));
                var r=reserved[i];var slot=(PlayerSlot)(i+1);
                if(r==null) { slots.Add(new LobbySlot(slot,rightHand:right[i]));continue; }
                bool matches=Matches(i),fresh=matches&&frame.SlotFresh(i);
                var stage=!matches||!fresh?LobbyStage.Disconnected:r.Rejected?LobbyStage.Error:
                    !r.Confirmed?LobbyStage.AwaitingConfirmation:applied?LobbyStage.Ready:LobbyStage.AwaitingResume;
                string reason=!matches?"Pi identity/configuration changed. Return to the lobby, Retry and confirm the reserved controller.":
                    !fresh?"No current input for this reserved Pi slot; waiting for reconnection.":r.Rejected?"Local confirmation rejected. Retry to review again.":
                    !r.Confirmed?"Confirm this reported Pi binding locally. No remote installation ACK exists.":
                    !applied?"Confirm all four slots, then Apply Preview Setup.":"Ready for local preview / no clock or hardware-readiness proof.";
                var candidate=matches?Candidate(input):new LobbyCandidate("Reserved racket "+r.Identity.Controller,
                    r.Identity.Controller,LocalTag(r.Identity.PiSession,r.Identity.Boot),LocalTag(r.Identity.PiSession,r.Identity.Run),r.Identity.Slot);
                slots.Add(new LobbySlot(slot,"Racket "+r.Identity.Controller,right[i],LobbyInput.PhysicsPreview,stage,candidate,r.Token,
                    associationVersion:r.Identity.Association,calibrationId:r.Identity.Calibration,confirmed:r.Confirmed,
                    reason:reason,localPreviewEvidence:applied&&r.Confirmed&&fresh));
                if(stage==LobbyStage.Disconnected)RecoveryNotice=slot+": "+reason;
                if(fresh&&frame.CapturedUs-frame.ForSlot(i).ReceivedUs>150000)MatchWarning="Brief input gap / retaining the last visual pose.";
                if(fresh&&!input.PositionValid)MatchWarning="Tracking unavailable / orientation-only preview; grip is a retained visual estimate.";
            }
            if(frame!=null&&frame.Session!=0&&!frame.StatusFresh&&string.IsNullOrEmpty(MatchWarning))
                MatchWarning="PiStatus unavailable or stale / samples are evaluated separately.";
            string notice=exchange!=null&&!string.IsNullOrEmpty(exchange.Error)?exchange.Error:
                exchange?.RawUdpDiagnosticMode==true?"RAW UDP DIAGNOSTICS / all packets are received and ACKed. Open Pi UDP details for raw RX and capture. "+
                    "Arbitrary payloads cannot identify a controller. Disable Raw Udp Diagnostics before PlayMode to use the Physics protocol.":
                frame==null||frame.Session==0?UnavailableReason:
                "PHYSICS UDP / slot assignment comes from Pi configuration, not discovery order. Confirm each binding, then Apply Preview Setup. "+
                "Hand selection affects the local visual only; match --controller ...:R/L on the Pi. Contacts: F/G/K/L. No setup ACK/clock sync.";
            string next=applied+"|"+rosterRevision+"|"+notice+"|"+string.Join(";",slots.Select(s=>s.Slot+":"+s.Identity?.ControllerId+":"+
                s.BindingToken+":"+s.RightHand+":"+s.Stage+":"+s.Reason+":"+s.LocalPreviewEvidence))+"|"+
                string.Join(";",candidates.Select(c=>c.Label+":"+c.BootSession));
            if(published==null||next!=signature)
            { signature=next;published=new LobbySnapshot(++revision,slots,candidates,applied,notice,localGame,rosterRevision,true); }
            snapshot=published;return true;
        }
        public bool Submit(LobbyCommand command,out string reason)
        {
            TryGetSnapshot(out var current);reason="";
            if(command.ExpectedRevision!=current.Revision) { reason="Lobby changed; review its current binding.";return false; }
            if(coordinator!=null&&!coordinator.SafeToEdit) { reason="Return to lobby setup before changing bindings.";return false; }
            int i=(int)command.Slot-1;
            if(i<0||i>3) { reason="Choose a valid slot.";return false; }
            if(command.Kind==LobbyCommandKind.Discover) { if(exchange!=null&&!exchange.Running)exchange.StartServer();return true; }
            if(command.Kind==LobbyCommandKind.ReleaseReservation) { reserved[i]=null;applied=false;return true; }
            if(command.Kind==LobbyCommandKind.InstallRoster)
            {
                if(!Enumerable.Range(0,4).All(Ready)) { reason="Four current, distinct, locally confirmed Pi bindings are required.";return false; }
                if(reserved.Select(r=>r.Identity.Controller).Distinct().Count()!=4) { reason="Duplicate controller assignment.";return false; }
                applied=true;rosterRevision++;return true;
            }
            var input=frame?.ForSlot(i).Input;
            if(command.Kind==LobbyCommandKind.ReserveCandidate||command.Kind==LobbyCommandKind.Retry)
            {
                if(input==null||!frame.SlotFresh(i)) { reason="Wait for input addressed by the Pi to "+command.Slot+".";return false; }
                uint requested=command.Kind==LobbyCommandKind.Retry?reserved[i]?.Identity.Controller??0:command.CandidateControllerId;
                if(requested!=input.Identity.Controller)
                { reason="This racket is not configured for "+command.Slot+" on the Pi. Change pi_node --controller mapping there.";return false; }
                if(command.Kind==LobbyCommandKind.ReserveCandidate&&reserved[i]!=null) { reason="Slot occupied. Use Retry to revalidate.";return false; }
                if(reserved.Where((r,index)=>index!=i).Any(r=>r!=null&&r.Identity.Controller==requested)) { reason="Controller already reserved.";return false; }
                reserved[i]=new Reservation{Identity=input.Identity};applied=false;
            }
            else if(command.Kind==LobbyCommandKind.Confirm||command.Kind==LobbyCommandKind.Reject)
            {
                var r=reserved[i];
                if(r==null||r.Token!=command.BindingToken||!Matches(i)||!frame.SlotFresh(i)) { reason="Binding changed; Retry before confirming.";return false; }
                r.Confirmed=command.Kind==LobbyCommandKind.Confirm;r.Rejected=!r.Confirmed;applied=false;
            }
            else if(command.Kind==LobbyCommandKind.ChangeHand)
            { right[i]=!right[i];applied=false;if(reserved[i]!=null) { reserved[i].Confirmed=false;reserved[i].Rejected=false;reserved[i].Token=Guid.NewGuid(); } }
            else { reason="Pi UDP has no setup/control channel. Change team/slot assignment in pi_node configuration.";return false; }
            return true;
        }
    }
}
