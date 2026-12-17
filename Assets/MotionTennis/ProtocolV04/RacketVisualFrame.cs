using System;

namespace MotionTennis.Protocol.V04
{
    // Transport-independent value copy for visual consumers. No mutable wire tree or Unity API.
    public readonly struct RacketVisualSample
    {
        public readonly bool HasPose,RightHand;
        public readonly ulong SampleId,AcceptedUnityUs,Disposition;
        public readonly float X,Y,Z,Qx,Qy,Qz,Qw;
        internal RacketVisualSample(WireMessage input,bool right,ulong accepted,ulong disposition)
        {
            HasPose=input!=null; RightHand=right; AcceptedUnityUs=accepted; Disposition=disposition;
            SampleId=input?.U("sample_id")??0;
            var pose=input?.M("pose");var p=pose?.M("position_m");var q=pose?.M("orientation");
            X=(float)(p?.D("x")??0);Y=(float)(p?.D("y")??0);Z=(float)(p?.D("z")??0);
            Qx=(float)(q?.D("x")??0);Qy=(float)(q?.D("y")??0);Qz=(float)(q?.D("z")??0);Qw=(float)(q?.D("w")??1);
        }
    }
    public sealed class RacketVisualFrame
    {
        public readonly Guid SourceSession;
        public readonly ulong RosterRevision,CapturedUnityUs;
        public readonly bool Active;
        private readonly RacketVisualSample[] samples;
        internal RacketVisualFrame(Guid source,ulong revision,ulong captured,bool active,RacketVisualSample[] values)
        { SourceSession=source;RosterRevision=revision;CapturedUnityUs=captured;Active=active;samples=values; }
        public RacketVisualSample ForSlot(int zeroBasedSlot) => samples[zeroBasedSlot];
    }
}
