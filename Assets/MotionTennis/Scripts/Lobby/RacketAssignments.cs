using System;
using System.Collections.Generic;
using System.Linq;
using MotionTennis.Protocol.V04;

namespace MotionTennis.Presentation
{
    public sealed class RacketReservation
    {
        public readonly PlayerSlot Slot;
        public readonly LobbyCandidate Identity;
        public readonly Guid Source,Game,Token;
        public readonly uint Calibration,Association;
        public readonly bool RightHand,Confirmed,Rejected;
        internal RacketReservation(PlayerSlot slot,LobbyCandidate id,Guid source,Guid game,uint calibration,uint association,bool right,
            Guid token,bool confirmed=false,bool rejected=false)
        { Slot=slot;Identity=id;Source=source;Game=game;Calibration=calibration;Association=association;RightHand=right;Token=token;Confirmed=confirmed;Rejected=rejected; }
        public PiRosterBinding ToBinding() => new PiRosterBinding((uint)Slot,Identity.ControllerId,Identity.BootSession,Identity.TrackingSession,
            Identity.PersonId,Association,Calibration,RightHand);
    }
    // Explicit destinations only. Source arrival order never chooses a team/person.
    public sealed class RacketAssignments
    {
        private readonly RacketReservation[] slots=new RacketReservation[4];
        private readonly bool[] hands={true,true,true,true};
        public RacketReservation At(PlayerSlot slot) { int i=(int)slot-1;return i>=0&&i<4?slots[i]:null; }
        public bool Hand(PlayerSlot slot) => hands[(int)slot-1];
        public bool AllConfirmed => slots.All(s=>s!=null&&s.Confirmed);
        public PiRosterBinding[] Bindings => AllConfirmed?slots.Select(s=>s.ToBinding()).ToArray():Array.Empty<PiRosterBinding>();
        public bool Reserve(PlayerSlot slot,LobbyCandidate id,Guid source,Guid game,uint calibration,uint association,out string reason)
        {
            reason="";int i=(int)slot-1;
            if(i<0||i>3||id==null||id.ControllerId==0||id.PersonId==0||id.BootSession==Guid.Empty||id.TrackingSession==Guid.Empty||source==Guid.Empty||game==Guid.Empty)
            { reason="An explicit slot, detected controller and configured MOCK person are required.";return false; }
            if(slots[i]!=null) { reason=slot+" is occupied. Reassign or retry its reserved identity.";return false; }
            if(slots.Any(s=>s!=null&&s.Identity.ControllerId==id.ControllerId)) { reason="Controller already assigned to another slot.";return false; }
            if(slots.Any(s=>s!=null&&s.Identity.TrackingSession==id.TrackingSession&&s.Identity.PersonId==id.PersonId)) { reason="Person already assigned to another slot.";return false; }
            slots[i]=new RacketReservation(slot,id,source,game,calibration,association,hands[i],Guid.NewGuid());return true;
        }
        public bool Confirm(PlayerSlot slot,Guid token,bool accept,out string reason)
        {
            var s=At(slot);reason="No matching reviewed assignment is pending.";
            if(s==null||s.Token!=token||s.Confirmed||s.Rejected)return false;
            slots[(int)slot-1]=new RacketReservation(slot,s.Identity,s.Source,s.Game,s.Calibration,s.Association,s.RightHand,s.Token,accept,!accept);
            reason="";return true;
        }
        public void ChangeHand(PlayerSlot slot)
        {
            int i=(int)slot-1;hands[i]=!hands[i];var s=slots[i];
            if(s!=null)slots[i]=new RacketReservation(slot,s.Identity,s.Source,s.Game,s.Calibration,s.Association,hands[i],Guid.NewGuid());
        }
        public bool Reassign(PlayerSlot source,PlayerSlot target,out string reason)
        {
            int t=(int)target-1;var s=At(source);reason="Choose an occupied source and an empty destination.";
            if(s==null||t<0||t>3||slots[t]!=null)return false;
            slots[(int)source-1]=null;hands[t]=s.RightHand;
            slots[t]=new RacketReservation(target,s.Identity,s.Source,s.Game,s.Calibration,s.Association,s.RightHand,Guid.NewGuid());reason="";return true;
        }
        public bool Revalidate(PlayerSlot slot,LobbyCandidate current,Guid source,Guid game,uint calibration,uint association,out string reason)
        {
            var reserved=At(slot);reason="Reconnect must preserve the reserved controller ID.";
            if(reserved==null||current==null||reserved.Identity.ControllerId!=current.ControllerId)return false;
            slots[(int)slot-1]=null;
            if(Reserve(slot,current,source,game,calibration,association,out reason))return true;
            slots[(int)slot-1]=reserved;return false;
        }
        // Explicit mock-only recovery policy: reuse the operator-reviewed controller/person/hand
        // selection, but refresh synthetic process/boot/tracker identities atomically. This is
        // not physical-person identification and never supplies installation/resume evidence.
        public bool TryRestoreMockBindings(PiLobbyFrame frame,IReadOnlyList<PiRosterBinding> reviewed,out string reason)
        {
            reason="Paused / waiting for both Pi channels, fresh devices, camera and valid clocks.";
            if(frame==null||!frame.Attached||!frame.StatusFresh||!frame.ClockValid||!frame.CameraReady||frame.Pending||!frame.Suspended||
                frame.Source==Guid.Empty||frame.Tracking==Guid.Empty||reviewed==null||reviewed.Count!=4||!AllConfirmed)return false;
            var restored=new RacketReservation[4];var controllers=new System.Collections.Generic.HashSet<uint>();var people=new System.Collections.Generic.HashSet<uint>();
            for(int i=0;i<4;i++)
            {
                var previous=slots[i];var binding=reviewed[i];
                reason="Paused / the reviewed mock roster changed. Return to the lobby to confirm it.";
                if(binding.Slot!=(uint)i+1||previous.Game!=frame.Game||previous.Identity.ControllerId!=binding.ControllerId||
                    previous.Identity.PersonId!=binding.PersonId||previous.RightHand!=binding.RightHand||
                    !controllers.Add(binding.ControllerId)||!people.Add(binding.PersonId))return false;
                reason="Paused / waiting for reserved racket "+binding.ControllerId+" and MOCK person "+binding.PersonId+". No replacement is selected.";
                var current=frame.Controllers.FirstOrDefault(c=>c.Id==binding.ControllerId);
                if(current.Id==0||current.Boot==Guid.Empty||current.LinkState!=3||!current.RecentlySeen||current.CalibrationId==0||
                    current.AssociationVersion==0||!frame.Persons.Contains(binding.PersonId))return false;
                var identity=new LobbyCandidate(previous.Identity.Label,current.Id,current.Boot,frame.Tracking,binding.PersonId);
                restored[i]=new RacketReservation((PlayerSlot)(i+1),identity,frame.Source,frame.Game,current.CalibrationId,current.AssociationVersion,
                    binding.RightHand,Guid.NewGuid(),confirmed:true);
            }
            Array.Copy(restored,slots,4);reason="";return true;
        }
        public bool InstalledMatches(PiLobbyFrame frame,uint expected,Guid source,Guid game)
        {
            if(frame==null||expected==0||frame.InstalledRevision!=expected||frame.Source!=source||frame.Game!=game||frame.Installed.Count!=4||!AllConfirmed)return false;
            var seen=new System.Collections.Generic.HashSet<uint>();
            foreach(var b in frame.Installed)
            {
                if(b.Slot<1||b.Slot>4||!seen.Add(b.Slot))return false;var s=At((PlayerSlot)b.Slot);
                if(s==null||s.Source!=frame.Source||s.Game!=frame.Game||b.ControllerId!=s.Identity.ControllerId||b.BootSession!=s.Identity.BootSession||b.TrackingSession!=s.Identity.TrackingSession||
                    b.PersonId!=s.Identity.PersonId||b.CalibrationId!=s.Calibration||b.AssociationVersion!=s.Association||b.RightHand!=s.RightHand)return false;
            }
            return true;
        }
        public bool ReadyProof(PiLobbyFrame frame,uint expected,Guid source,Guid game) => InstalledMatches(frame,expected,source,game)&&
            frame.Active&&frame.Attached&&frame.StatusFresh&&frame.ClockValid&&frame.CameraReady&&!frame.Pending&&!frame.Suspended&&slots.All(s=>
                s.Calibration>0&&s.Association>0&&s.Identity.TrackingSession==frame.Tracking&&frame.Persons.Contains(s.Identity.PersonId)&&frame.Controllers.Any(c=>c.Id==s.Identity.ControllerId&&
                    c.Boot==s.Identity.BootSession&&c.CalibrationId==s.Calibration&&c.AssociationVersion==s.Association&&c.LinkState==3&&c.RecentlySeen));
        // Only a previously resumed, exact roster may use the endpoint's bounded diagnostic
        // grace. This cannot prepare a new lobby or turn a late input into a valid hit.
        public bool MayContinueMockPreview(PiLobbyFrame frame,uint expected,Guid source,Guid game) =>
            ReadyProof(frame,expected,source,game)||frame!=null&&frame.PreviewContinuing&&frame.Attached&&!frame.Pending&&!frame.Suspended&&
                InstalledMatches(frame,expected,source,game);
    }
}
