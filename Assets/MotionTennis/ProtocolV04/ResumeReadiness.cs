using System;
using System.Globalization;
using System.Linq;

namespace MotionTennis.Protocol.V04
{
    // One readiness predicate for admission, operator feedback and the diagnostic UI.
    public static class ResumeReadiness
    {
        // Diagnostic presentation tolerance, never an input-age or hit-eligibility extension.
        public const ulong PreviewReadinessGraceUs=1000000;
        public static bool AllowsPreviewGrace(bool warningsOnly,bool reportedLoss,ulong now,ulong firstInvalidUs) =>
            warningsOnly&&!reportedLoss&&(firstInvalidUs==0||now>=firstInvalidUs&&now-firstInvalidUs<PreviewReadinessGraceUs);
        public static bool HasReportedLoss(WireMessage roster,WireMessage status)
        {
            if(roster==null)return true;
            if(status==null)return false;
            var camera=status.M("camera");
            if(camera==null||camera.U("state")!=3||!camera.Flag("timing_valid"))return true;
            foreach(var binding in roster.Messages("players"))
            {
                var c=status.Messages("controllers").FirstOrDefault(v=>v.U("controller_id")==binding.U("controller_id"));
                if(c==null||c.U("link_state")!=3||!ProtocolContract.Same(c.B("controller_session_id"),binding.B("controller_session_id"))||
                    c.U("calibration_id")!=binding.U("calibration_id")||c.M("health")?.U("association_version")!=binding.U("association_version")||
                    !ProtocolContract.Same(camera.B("tracking_session_id"),binding.B("tracking_session_id"))||
                    !camera.Items("person_ids").Any(v=>Convert.ToUInt64(v)==binding.U("person_id")))return true;
            }
            return false;
        }
        public static string Check(bool controlAttached,bool dataAttached,WireMessage roster,WireMessage status,
            UnityClockMapping mapping,ulong now,ulong lastControl,ulong lastStatus)
        {
            if(!controlAttached)return "Control stream is not attached.";
            if(!dataAttached)return "Data stream is not attached.";
            if(roster==null)return "Install the confirmed MOCK roster first.";
            if(roster.Messages("players").Count()!=4)return "The MOCK fixture requires four confirmed player bindings.";
            if(status==null)return "Waiting for a Pi device-status snapshot.";
            if(now<lastControl||now-lastControl>1000000)return "Pi control liveness is older than 1000 ms.";
            if(now<lastStatus||now-lastStatus>1000000)return "Pi device-status snapshot is older than 1000 ms.";
            if(status.U("roster_revision")!=roster.U("roster_revision"))return "Waiting for device status with installed roster revision "+roster.U("roster_revision")+"; received "+status.U("roster_revision")+".";
            if(status.U("ready_slot_mask")!=15)return "Pi ready_slot_mask="+status.U("ready_slot_mask")+"; expected 15 for A1/A2/B1/B2.";
            if(mapping==null||mapping.Value==null)return "No Unity clock map has been accepted.";
            if(!mapping.TryMap(now,out var piNow,out var uncertainty))return "Clock map "+mapping.Value.U("mapping_id")+" is unusable: mapped Pi us="+piNow+", uncertainty us="+
                uncertainty.ToString("F1",CultureInfo.InvariantCulture)+", valid-until Pi us="+mapping.Value.U("valid_until_pi_us")+".";
            var camera=status.M("camera");
            if(camera==null)return "Camera status is missing.";
            if(camera.U("state")!=3)return "Camera is not ready; state="+camera.U("state")+".";
            if(!camera.Flag("timing_valid"))return "Camera capture timing is unavailable.";
            string age=Freshness(piNow,camera.U("last_frame_received_pi_us"),1000000,uncertainty);
            if(age!=null)return "Camera last new frame: "+age;
            foreach(var binding in roster.Messages("players"))
            {
                ulong id=binding.U("controller_id");
                var c=status.Messages("controllers").FirstOrDefault(item=>item.U("controller_id")==id);
                string prefix="Controller "+id+": ";
                if(c==null)return prefix+"missing from device status.";
                if(!ProtocolContract.Same(c.B("controller_session_id"),binding.B("controller_session_id")))return prefix+"boot session changed; reinstall binding.";
                if(c.U("link_state")!=3)return prefix+"not ready; link state="+c.U("link_state")+".";
                if(c.U("calibration_id")!=binding.U("calibration_id"))return prefix+"calibration changed; reinstall binding.";
                if(c.M("health")==null||c.M("health").U("association_version")!=binding.U("association_version"))return prefix+"association acknowledgement/version mismatch.";
                if(!ProtocolContract.Same(camera.B("tracking_session_id"),binding.B("tracking_session_id"))||!camera.Items("person_ids").Any(v=>Convert.ToUInt64(v)==binding.U("person_id")))return prefix+"bound tracker/person is unavailable.";
                age=Freshness(piNow,c.U("last_seen_pi_us"),1000000,uncertainty);
                if(age!=null)return prefix+age;
            }
            return string.Empty;
        }
        private static string Freshness(ulong now,ulong capture,double maximum,double bound)
        {
            if(capture==0)return "source timestamp is unavailable.";
            if(capture>now)return capture-now<=bound?null:"source timestamp is "+(capture-now)+" us in the future, beyond the clock bound.";
            double age=now-capture;
            return age+bound<=maximum?null:"source age="+(age/1000).ToString("F1",CultureInfo.InvariantCulture)+" ms plus clock uncertainty exceeds 1000 ms.";
        }
    }
}
