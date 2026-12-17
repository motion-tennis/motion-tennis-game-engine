using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MotionTennis.Protocol.V04
{
    public readonly struct PiRosterBinding
    {
        public readonly uint Slot,ControllerId,PersonId,AssociationVersion,CalibrationId;
        public readonly Guid BootSession,TrackingSession;
        public readonly bool RightHand;
        public PiRosterBinding(uint slot,uint controller,Guid boot,Guid tracker,uint person,uint association,uint calibration,bool right)
        { Slot=slot;ControllerId=controller;BootSession=boot;TrackingSession=tracker;PersonId=person;AssociationVersion=association;CalibrationId=calibration;RightHand=right; }
        internal WireMessage ToWire() => ProtocolContract.Message("PlayerBinding","player_slot",(ulong)Slot,"controller_id",(ulong)ControllerId,
            "controller_session_id",BootSession.ToByteArray(),"tracking_session_id",TrackingSession.ToByteArray(),"person_id",(ulong)PersonId,
            "association_version",(ulong)AssociationVersion,"calibration_id",(ulong)CalibrationId,"hand",RightHand?1UL:2UL);
        internal static PiRosterBinding FromWire(WireMessage b) => new PiRosterBinding((uint)b.U("player_slot"),(uint)b.U("controller_id"),
            new Guid(b.B("controller_session_id")),new Guid(b.B("tracking_session_id")),(uint)b.U("person_id"),(uint)b.U("association_version"),(uint)b.U("calibration_id"),b.U("hand")==1);
    }
    public readonly struct PiControllerInfo
    {
        public readonly uint Id,CalibrationId,AssociationVersion,LinkState;
        public readonly Guid Boot;
        public readonly bool RecentlySeen;
        public PiControllerInfo(uint id,Guid boot,uint calibration,uint association,uint link,bool recent)
        { Id=id;Boot=boot;CalibrationId=calibration;AssociationVersion=association;LinkState=link;RecentlySeen=recent; }
        internal PiControllerInfo(WireMessage b,bool recent)
        { Id=(uint)b.U("controller_id");CalibrationId=(uint)b.U("calibration_id");AssociationVersion=(uint)(b.M("health")?.U("association_version")??0);LinkState=(uint)b.U("link_state");Boot=new Guid(b.B("controller_session_id"));RecentlySeen=recent; }
    }
    // One immutable, validated transport/status read for the lobby. Detection is not readiness.
    public sealed class PiLobbyFrame
    {
        public readonly Guid Source,Game,Tracking;
        public readonly bool Attached,StatusFresh,ClockValid,CameraReady,Pending,Suspended,Active;
        public readonly bool PreviewContinuing;
        public readonly uint InstalledRevision;
        public readonly string BlockReason,Detail;
        public readonly ReadOnlyCollection<PiControllerInfo> Controllers;
        public readonly ReadOnlyCollection<uint> Persons;
        public readonly ReadOnlyCollection<PiRosterBinding> Installed;
        public PiLobbyFrame(Guid source,Guid game,Guid tracking,bool attached,bool fresh,bool clock,bool camera,bool pending,bool suspended,bool active,
            uint revision,string reason,string detail,List<PiControllerInfo> controllers,List<uint> persons,List<PiRosterBinding> installed,bool previewContinuing=false)
        { Source=source;Game=game;Tracking=tracking;Attached=attached;StatusFresh=fresh;ClockValid=clock;CameraReady=camera;Pending=pending;Suspended=suspended;Active=active;
            PreviewContinuing=previewContinuing;InstalledRevision=revision;BlockReason=reason;Detail=detail;Controllers=new List<PiControllerInfo>(controllers).AsReadOnly();Persons=new List<uint>(persons).AsReadOnly();Installed=new List<PiRosterBinding>(installed).AsReadOnly(); }
    }
}
