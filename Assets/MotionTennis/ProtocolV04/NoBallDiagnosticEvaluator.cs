using System.Collections.Generic;
using static MotionTennis.Protocol.V04.ProtocolContract;

namespace MotionTennis.Protocol.V04
{
    // Managed-only fixture, exclusively owned by DiagnosticExchangeLoop. Never touches Unity objects.
    // There is no ball or physics here; this is not a production match evaluator.
    public sealed class NoBallDiagnosticEvaluator : IRacketInputEvaluator
    {
        private readonly Dictionary<ulong,ulong> gestureSeen=new Dictionary<ulong,ulong>();
        private readonly List<ulong> expired=new List<ulong>();

        public WireMessage Evaluate(WireMessage input,ulong tick,ulong evaluatedPiUs,ulong mappingId)
        {
            var serve=input.M("serve"); ulong gesture=serve.U("gesture_id"),serveDisposition=0;
            if(gesture>0)
            {
                expired.Clear();
                foreach(var entry in gestureSeen)
                    if(evaluatedPiUs>=entry.Value&&evaluatedPiUs-entry.Value>2000000)expired.Add(entry.Key);
                foreach(var key in expired)gestureSeen.Remove(key);
                if(gestureSeen.ContainsKey(gesture))serveDisposition=6;
                else
                {
                    ulong observed=serve.U("observed_pi_us");
                    serveDisposition=observed>evaluatedPiUs||evaluatedPiUs-observed+input.U("time_uncertainty_us")>250000?5UL:3UL;
                    Require(gestureSeen.Count<2048,9,"Diagnostic gesture retention full.");
                    gestureSeen.Add(gesture,evaluatedPiUs);
                }
            }
            // Valid input still means NO_CONTACT; a gesture cannot invent a serve/hit/cue.
            return Message("InputResult","transaction",input.M("transaction"),"sample_id",input.U("sample_id"),"player_slot",input.U("player_slot"),
                "disposition",1UL,"simulation_tick",tick,"evaluated_pi_us",evaluatedPiUs,"unity_mapping_id",mappingId,
                "gesture_id",gesture,"serve_disposition",serveDisposition,"cue",Message("Cue"));
        }
    }
}
