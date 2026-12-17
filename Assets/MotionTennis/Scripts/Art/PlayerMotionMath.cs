using UnityEngine;

namespace MotionTennis.Presentation
{
    public static class PlayerMotionMath
    {
        public static float Response(float seconds, float response) => 1-Mathf.Exp(-Mathf.Max(0,seconds)/Mathf.Max(.001f,response));
        public static float Smooth01(float value) { value = Mathf.Clamp01(value); return value*value*(3-2*value); }
        // Smooth anticipation / strike / recovery; deliberately has no contact decision callback.
        public static void StrokeWeights(float normalizedTime, out float windup, out float strike)
        {
            windup = Smooth01(normalizedTime/.34f) * (1-Smooth01((normalizedTime-.34f)/.22f));
            strike = Smooth01((normalizedTime-.34f)/.22f) * (1-Smooth01((normalizedTime-.66f)/.34f));
        }
        public static Vector3 SwingFoot(Vector3 from, Vector3 landing, float progress, float height)
        {
            float t = Mathf.Clamp01(progress);
            return Vector3.Lerp(from,landing,Smooth01(t)) + Vector3.up*(Mathf.Sin(t*Mathf.PI)*Mathf.Max(0,height));
        }
        public static Vector3 KneeTarget(Vector3 hip, Vector3 ankle, float upper, float lower, Vector3 bendForward)
        {
            var delta = ankle-hip;
            float distance = Mathf.Clamp(delta.magnitude,Mathf.Abs(upper-lower)+.0001f,upper+lower-.0001f);
            var direction = delta.sqrMagnitude > .000001f ? delta.normalized : Vector3.down;
            var bend = Vector3.ProjectOnPlane(bendForward,direction);
            if (bend.sqrMagnitude < .000001f) bend = Vector3.ProjectOnPlane(Vector3.forward,direction);
            if (bend.sqrMagnitude < .000001f) bend = Vector3.right;
            float along = (upper*upper-lower*lower+distance*distance)/(2*distance);
            return hip + direction*along + bend.normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
        }
    }
}
