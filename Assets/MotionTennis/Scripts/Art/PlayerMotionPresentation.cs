using System;
using UnityEngine;

namespace MotionTennis.Presentation
{
    // Sole live pose writer. Snapshot owns the avatar root; this component owns only visual bones.
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent]
    public sealed class PlayerMotionPresentation : MonoBehaviour
    {
        private sealed class Foot
        {
            public Transform Upper, Lower, Ankle;
            public Vector3 ReferencePosition, Plant, LiftFrom, Target;
            public Quaternion ReferenceRotation;
            public float UpperLength, LowerLength, Phase, Recovery;
            public bool Initialized, Stance, Recovering;
        }
        private sealed class ArmReference
        {
            public Vector3 UpperFromShoulders,Direction,SocketInHand;
            public Quaternion HandInBody,HandToSocket;
            public float UpperLength,LowerLength;
        }
        [SerializeField] private PlayerMotionSettings settings;
        [SerializeField] private PlayerMotionState state;
        [SerializeField] private PlayerMotionReviewPose reviewPose;
        private TennisPlayerVisual visual;
        private SharedMatchWorld world;
        private Transform avatarRoot, hips, chest, upperChest, head;
        private Transform shoulderL, shoulderR, upperL, lowerL, upperR, lowerR, handL, handR;
        private Transform[] joints;
        private Vector3[] referencePositions;
        private Quaternion[] renderedRotations;
        private Foot left, right;
        private MenuPreferences preferences;
        private PresentationShell shell;
        private readonly ContactEffectGate contactGate=new ContactEffectGate();
        private float contactAge=100;
        private PlayerSlot slot;
        private Guid session;
        private Vector3 velocity, lastVelocity, rootPosition, hipOffset;
        private Quaternion rootRotation;
        private float movingWeight, clock, swingAge = 100, phaseOffset;
        private double lastAttempt = -100;
        private float pendingAge;
        private PlayerVisualStroke stroke, pendingStroke;
        private bool pending, initialized, hasRoot, ownsSettings;
        private int renderedFrame = -1;
        private bool externalRacketRequested;
        private float externalRacketWeight;
        private Vector3 externalFace,neutralHipOffset,neutralShoulderOffset,neutralRightGrip,neutralLeftGrip;
        private bool externalGripMode;
        private Quaternion externalRotation,leftHandReference,rightHandReference;
        private ArmReference referenceLeftArm,referenceRightArm;
        public bool ExternalRacketLimited { get; private set; }
        public float ExternalRacketErrorM { get; private set; }
        public bool CanPresentExternalRacket
        {
            get { var racket=initialized?visual.Racket:null;return racket!=null&&racket.IsRacket&&racket.HasUsableBasis&&racket.FaceCenter!=null&&racket.GripOrigin!=null; }
        }
        public PlayerMotionState State => state;
        public int AppliedRenderFrame => renderedFrame;
        public PresentationFrame LastFrame { get; private set; }
        public float PresentationSeconds => clock;
        public float SmoothedSpeed => velocity.magnitude;
        public bool IsInitialized => initialized;
        public int ContactReactionCount { get; private set; }
        public float ContactReactionWeight { get; private set; }
        public void Configure(SharedMatchWorld matchWorld, PlayerSlot playerSlot, TennisPlayerVisual player)
        {
            world = matchWorld; slot = playerSlot; visual = player;
            if (!initialized) Initialize();
        }
        private void Initialize()
        {
            if (world == null || visual == null || world.AvatarRoots == null) return;
            avatarRoot = world.AvatarRoots[(int)slot-1]; visual.RestoreReferencePose();
            settings = settings != null ? settings : PlayerMotionSettings.Load();
            if (settings == null) { settings = ScriptableObject.CreateInstance<PlayerMotionSettings>(); ownsSettings = true; }
            joints = visual.Joints; referencePositions = new Vector3[joints.Length]; renderedRotations = new Quaternion[joints.Length];
            for (int i = 0; i < joints.Length; i++) { referencePositions[i] = joints[i].localPosition; renderedRotations[i] = joints[i].localRotation; }
            hips = visual.Joint("Hips"); chest = visual.Joint("Chest"); upperChest = visual.Joint("UpperChest"); head = visual.Joint("Head");
            upperL = visual.Joint("LeftUpperArm"); lowerL = visual.Joint("LeftLowerArm");
            upperR = visual.Joint("RightUpperArm"); lowerR = visual.Joint("RightLowerArm");
            shoulderL = visual.Joint("LeftShoulder"); shoulderR = visual.Joint("RightShoulder");
            handL = visual.Joint("LeftHand"); handR = visual.Joint("RightHand");
            neutralHipOffset=Quaternion.Inverse(BodyRotation)*(hips.position-avatarRoot.position);
            var shoulderMidpoint=(shoulderL.position+shoulderR.position)*.5f;
            neutralShoulderOffset=Quaternion.Inverse(BodyRotation)*(shoulderMidpoint-avatarRoot.position);
            neutralRightGrip=Quaternion.Inverse(BodyRotation)*(visual.RightGrip.position-shoulderMidpoint);
            neutralLeftGrip=Quaternion.Inverse(BodyRotation)*(visual.LeftGrip.position-shoulderMidpoint);
            referenceLeftArm=CaptureArmReference(upperL,lowerL,handL,visual.LeftGrip,shoulderMidpoint);
            referenceRightArm=CaptureArmReference(upperR,lowerR,handR,visual.RightGrip,shoulderMidpoint);
            leftHandReference=handL.localRotation;rightHandReference=handR.localRotation;
            left = BindFoot("Left",0); right = BindFoot("Right",.5f);
            preferences = FindFirstObjectByType<MenuPreferences>(); phaseOffset = (int)slot*1.73f;
            shell=FindFirstObjectByType<PresentationShell>();
            visual.MotionOwner = this; initialized = true;
        }
        private Quaternion BodyRotation => visual.transform.rotation * Quaternion.Inverse(visual.FacingCorrection);
        // Called on the main thread before this component's LateUpdate. Body-relative
        // values have already undergone CourtSpace's reflection; root motion is untouched.
        public void SetExternalRacketPose(Vector3 localFace,Quaternion localRotation)
        { externalFace=localFace;externalRotation=localRotation;externalRacketRequested=true;externalGripMode=false; }
        // Physics UDP sends a grip relative to neutral shoulders, not a string-bed centre relative to hips.
        public void SetExternalGripPose(Vector3 localGrip,Quaternion localPoseRotation)
        { externalFace=localGrip;externalRotation=localPoseRotation;externalRacketRequested=true;externalGripMode=true; }
        public Vector3 NeutralGripFromShoulders(bool rightHand) => rightHand?neutralRightGrip:neutralLeftGrip;
        private ArmReference CaptureArmReference(Transform upper,Transform lower,Transform hand,Transform socket,Vector3 shoulderMidpoint)
        {
            Quaternion bodyInverse=Quaternion.Inverse(BodyRotation);
            return new ArmReference{UpperFromShoulders=bodyInverse*(upper.position-shoulderMidpoint),
                Direction=bodyInverse*(hand.position-upper.position).normalized,HandInBody=bodyInverse*hand.rotation,
                HandToSocket=Quaternion.Inverse(hand.rotation)*socket.rotation,
                SocketInHand=Quaternion.Inverse(hand.rotation)*(socket.position-hand.position),
                UpperLength=Vector3.Distance(upper.position,lower.position),LowerLength=Vector3.Distance(lower.position,hand.position)};
        }
        // Read-only model reference: arm points down with a small elbow margin and neutral wrist.
        // Derived from the chosen hand, imported grip marker and actual mount, never a world mirror.
        public bool TryGetArmDownReference(out Pose gripPose,out Vector3 shoulder)
        {
            gripPose=default;shoulder=Vector3.zero;
            if(!CanPresentExternalRacket)return false;
            var art=visual.Racket;var arm=visual.RightHand?referenceRightArm:referenceLeftArm;
            var socket=visual.RightHand?visual.RightGrip:visual.LeftGrip;
            if(arm==null||arm.UpperLength+arm.LowerLength<.1f||arm.Direction.sqrMagnitude<.5f||art.transform.parent!=socket)return false;
            shoulder=arm.UpperFromShoulders;
            Quaternion naturalHand=Quaternion.FromToRotation(arm.Direction,Vector3.down)*arm.HandInBody;
            Quaternion naturalAsset=naturalHand*arm.HandToSocket*art.transform.localRotation;
            Quaternion naturalPose=naturalAsset*Quaternion.Inverse(RacketPoseMath.ArtToPose*art.FacingCorrection);
            Quaternion downRotation=Quaternion.FromToRotation(naturalPose*Vector3.up,Vector3.down)*naturalPose;
            Quaternion socketRotation=downRotation*RacketPoseMath.ArtToPose*art.FacingCorrection*Quaternion.Inverse(art.transform.localRotation);
            Quaternion handRotation=socketRotation*Quaternion.Inverse(arm.HandToSocket);
            float reach=Mathf.Max(.05f,arm.UpperLength+arm.LowerLength-Mathf.Max(.015f,settings.ArmReachMarginM*1.5f));
            Vector3 handTarget=shoulder+Vector3.down*reach;
            Vector3 marker=Vector3.Scale(art.transform.InverseTransformPoint(art.GripOrigin.position),art.transform.localScale);
            Vector3 gripInSocket=art.transform.localPosition+art.transform.localRotation*marker;
            Vector3 grip=handTarget+handRotation*arm.SocketInHand+socketRotation*gripInSocket;
            gripPose=new Pose(grip,downRotation.normalized);return true;
        }
        public void ClearExternalRacketPose(bool immediate=false)
        { externalRacketRequested=false;if(immediate)externalRacketWeight=0; }
        private Foot BindFoot(string side, float phase)
        {
            var foot = new Foot { Upper = visual.Joint(side+"UpperLeg"), Lower = visual.Joint(side+"LowerLeg"), Ankle = visual.Joint(side+"Foot"), Phase = phase };
            var inverse = Quaternion.Inverse(BodyRotation);
            foot.ReferencePosition = inverse*(foot.Ankle.position-avatarRoot.position);
            foot.ReferenceRotation = inverse*foot.Ankle.rotation;
            foot.UpperLength = Vector3.Distance(foot.Upper.position,foot.Lower.position);
            foot.LowerLength = Vector3.Distance(foot.Lower.position,foot.Ankle.position);
            return foot;
        }
        // Timestamp/age is visual metadata from the existing local attempt, never a new swing command.
        public void QueueLocalAttempt(double timestamp, double age, PlayerVisualStroke kind)
        {
            if (timestamp <= lastAttempt || timestamp < 0) return;
            lastAttempt = timestamp; pendingAge = Mathf.Max(0,(float)age); pendingStroke = kind; pending = true;
        }
        public void SetReviewPose(PlayerMotionReviewPose value)
        {
            if (reviewPose == value) return;
            reviewPose = value;
            if (initialized) left.Initialized = right.Initialized = false;
            if (value == PlayerMotionReviewPose.OverheadLeft) visual.SetPlayingHand(false);
            if (value == PlayerMotionReviewPose.OverheadRight) visual.SetPlayingHand(true);
        }
        private void LateUpdate()
        {
            if (!initialized) Initialize();
            if (!initialized || renderedFrame == Time.frameCount) return;
            var frame = world.LastFrame; if (frame == null) return;
            AvatarState avatar = null;
            foreach (var item in frame.Snapshot.Avatars) if (item.Slot == slot) { avatar = item; break; }
            if (avatar == null) return;
            LastFrame = frame;
            renderedFrame = Time.frameCount;
            var health = frame.Hud?.For(slot)?.Health;
            bool paused = frame.Snapshot.Phase == MatchPhase.Paused || health == InputHealth.Disconnected || health == InputHealth.Stale || health == InputHealth.TrackingLost;
            if (paused) { state = PlayerMotionState.Paused; return; }
            float dt = Mathf.Clamp(Time.unscaledDeltaTime,0,.1f); clock += dt;
            if(session!=frame.Snapshot.GameSessionId) { contactGate.Reset();contactAge=100;ContactReactionCount=0; }
            contactAge+=dt;
            if (pending) { stroke = pendingStroke; swingAge = pendingAge; pending = false; }
            else swingAge += dt;
            ReadAcceptedContacts(frame);
            bool reset = session != frame.Snapshot.GameSessionId || !hasRoot || Vector3.Distance(rootPosition,avatarRoot.position)>1.5f || Quaternion.Angle(rootRotation,BodyRotation)>35;
            var previousRoot = reset ? avatarRoot.position : rootPosition;
            var previousBody = reset ? BodyRotation : rootRotation;
            if (reset) { left.Initialized = right.Initialized = false; velocity = lastVelocity = Vector3.zero; movingWeight = 0; }
            session = frame.Snapshot.GameSessionId; rootPosition = avatarRoot.position; rootRotation = BodyRotation; hasRoot = true;
            var requested = CourtSpace.ToUnity(avatar.VelocityMps); requested.y = 0;
            if (reviewPose != PlayerMotionReviewPose.Automatic) requested = Vector3.zero;
            velocity = Vector3.Lerp(velocity,requested,PlayerMotionMath.Response(dt,settings.VelocityResponseSeconds));
            float speed = velocity.magnitude, normalized = Mathf.Clamp01(speed/settings.RunSpeedReference);
            float goal = requested.magnitude > settings.IdleSpeedThreshold ? 1 : 0;
            movingWeight = Mathf.Lerp(movingWeight,goal,PlayerMotionMath.Response(dt,settings.StartStopSeconds));
            float reduced = preferences != null && preferences.ReducedMotion ? settings.ReducedMotionIdleMultiplier : 1;
            var body = BodyRotation; var localVelocity = Quaternion.Inverse(body)*velocity;
            var acceleration = dt > .0001f ? Quaternion.Inverse(body)*(velocity-lastVelocity)/dt : Vector3.zero; lastVelocity = velocity;
            RestoreBones();
            if (reviewPose == PlayerMotionReviewPose.Reference)
            { state = PlayerMotionState.Review; CaptureRenderedRotations(); return; }
            float breath = Mathf.Sin((clock+phaseOffset)*Mathf.PI*2/settings.BreathingPeriodSeconds);
            var wantedHip = new Vector3(settings.WeightShiftM*Mathf.Sin(clock*.77f+phaseOffset)*reduced*(1-movingWeight),
                -settings.ReadyHipDropM-settings.RunHipDropM*normalized*movingWeight,0);
            hipOffset = Vector3.Lerp(hipOffset,wantedHip,PlayerMotionMath.Response(dt,settings.StartStopSeconds));
            hips.position += body*hipOffset;
            Rotate(hips,Vector3.right,Mathf.Clamp(localVelocity.z/settings.RunSpeedReference*settings.ForwardLeanDegrees+acceleration.z*.10f,-9,9)*movingWeight);
            Rotate(hips,Vector3.forward,Mathf.Clamp(-localVelocity.x/settings.RunSpeedReference*settings.SideLeanDegrees-acceleration.x*.08f,-7,7)*movingWeight);
            Rotate(chest,Vector3.right,breath*settings.BreathingDegrees*reduced);
            Rotate(shoulderL,Vector3.forward,breath*.2f*reduced); Rotate(shoulderR,Vector3.forward,-breath*.2f*reduced);
            Rotate(upperChest,Vector3.up,Mathf.Sin(clock*.43f+phaseOffset)*.5f*reduced*(1-movingWeight));
            // Ready arms, with opposite-arm/leg cadence and restrained racket-hand movement.
            Rotate(upperL,Vector3.forward,58+breath*.35f*reduced); Rotate(upperR,Vector3.forward,-58-breath*.35f*reduced);
            Rotate(lowerL,Vector3.up,35); Rotate(lowerR,Vector3.up,-35);
            float gait = Mathf.Sin(left.Phase*Mathf.PI*2)*movingWeight;
            Rotate(upperL,Vector3.right,gait*13*(1-Mathf.Abs(localVelocity.x)/(speed+.001f)*.5f));
            Rotate(upperR,Vector3.right,-gait*13*(1-Mathf.Abs(localVelocity.x)/(speed+.001f)*.5f));
            var ballDirection = Quaternion.Inverse(body)*(CourtSpace.ToUnity(frame.Snapshot.Ball.PositionM)-head.position);
            float look = ballDirection.z > .1f ? Mathf.Clamp(Mathf.Atan2(ballDirection.x,ballDirection.z)*Mathf.Rad2Deg,-settings.BallLookDegrees,settings.BallLookDegrees) : 0;
            Rotate(head,Vector3.up,look*.45f+Mathf.Sin(clock*.39f+phaseOffset)*Mathf.Sin(clock*.17f+phaseOffset)*settings.IdleHeadDegrees*reduced);
            if(!externalRacketRequested&&externalRacketWeight<.001f)ApplyStroke();
            ApplyContactReaction(reduced);
            float response = PlayerMotionMath.Response(dt,settings.PoseResponseSeconds);
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = Quaternion.Slerp(renderedRotations[i],joints[i].localRotation,response);
            // Sample the cosmetic gait in small intervals so a slow render cannot skip a stance.
            // This interpolates already-presented roots; it does not step the match simulation.
            int gaitSteps = Mathf.Max(1,Mathf.CeilToInt(dt*120));
            for (int step = 1; step <= gaitSteps; step++)
            {
                float fraction = (float)step/gaitSteps;
                var sampleRoot = Vector3.Lerp(previousRoot,avatarRoot.position,fraction);
                var sampleBody = Quaternion.Slerp(previousBody,body,fraction);
                UpdateFoot(left,-1,normalized,dt/gaitSteps,sampleBody,sampleRoot);
                UpdateFoot(right,1,normalized,dt/gaitSteps,sampleBody,sampleRoot);
            }
            SolveLeg(left,body); SolveLeg(right,body);
            ApplyExternalRacketPose(dt,body);
            CaptureRenderedRotations();
            if (reviewPose != PlayerMotionReviewPose.Automatic && reviewPose != PlayerMotionReviewPose.Ready) state = PlayerMotionState.Review;
            else if(settings.ContactReaction&&contactAge<settings.ContactReactionSeconds)state=PlayerMotionState.Contact;
            else if (swingAge < settings.SwingSeconds) state = stroke == PlayerVisualStroke.Overhead ? PlayerMotionState.Overhead :
                stroke == PlayerVisualStroke.Backhand ? PlayerMotionState.Backhand : stroke == PlayerVisualStroke.Toss ? PlayerMotionState.Toss : PlayerMotionState.Forehand;
            else state = goal > .5f ? movingWeight < .8f ? PlayerMotionState.Starting : PlayerMotionState.Moving : movingWeight > .04f ? PlayerMotionState.Stopping : PlayerMotionState.Idle;
        }
        private void RestoreBones()
        {
            visual.RestoreReferencePose();
            for (int i = 0; i < joints.Length; i++) joints[i].localPosition = referencePositions[i];
        }
        private void ReadAcceptedContacts(PresentationFrame frame)
        {
            if(shell==null||shell.World!=world||shell.Screen!=ShellScreen.Match)return;
            foreach(var effect in frame.ContactEffects)
            {
                if(effect.Kind!=ContactEffectKind.RacketContact)continue;
                var hitter=effect.Slot;
                if(!hitter.HasValue)foreach(var item in frame.OrderedEvents)
                    if(item.Key.Equals(effect.Key)&&item.Kind==RuleEventKind.LegalContact) { hitter=item.Slot;break; }
                if(hitter!=slot||!contactGate.TryAccept(frame,effect,shell.Mode,shell.HasConnectedProvider))continue;
                contactAge=0;ContactReactionCount++;
            }
        }
        private void ApplyContactReaction(float reduced)
        {
            float t=contactAge/Mathf.Max(.01f,settings.ContactReactionSeconds);
            ContactReactionWeight=settings.ContactReaction&&t>=0&&t<1?Mathf.Sin(t*Mathf.PI):0;
            float weight=ContactReactionWeight*Mathf.Lerp(.35f,1,reduced);
            if(weight<=0)return;
            float side=visual.RightHand?1:-1;
            if(stroke==PlayerVisualStroke.Backhand)side=-side;
            // The pose owner applies the torso follow-through before its external racket IK.
            // Never replace the Pi target, move the avatar root or animate another ball hit.
            Rotate(chest,Vector3.up,side*settings.ContactTorsoDegrees*weight);
            Rotate(upperChest,Vector3.right,settings.ContactLeanDegrees*weight);
            Rotate(visual.RightHand?shoulderR:shoulderL,Vector3.up,side*settings.ContactShoulderDegrees*weight);
            Rotate(visual.RightHand?upperL:upperR,Vector3.right,-settings.ContactShoulderDegrees*weight);
        }
        private void ApplyExternalRacketPose(float dt,Quaternion body)
        {
            externalRacketWeight=Mathf.Lerp(externalRacketWeight,externalRacketRequested&&CanPresentExternalRacket?1:0,
                PlayerMotionMath.Response(dt,settings.RacketPoseResponseSeconds));
            ExternalRacketLimited=false;ExternalRacketErrorM=0;
            if(externalRacketWeight<.001f||!CanPresentExternalRacket)return;
            var art=visual.Racket;bool useRight=visual.RightHand;
            var socket=useRight?visual.RightGrip:visual.LeftGrip;var hand=useRight?handR:handL;
            if(art.transform.parent!=socket)return;
            var upper=useRight?upperR:upperL;var lower=useRight?lowerR:lowerL;
            var bodyPose=new Pose(avatarRoot.position+body*(externalGripMode?neutralShoulderOffset:neutralHipOffset),body);
            var marker=externalGripMode?art.GripOrigin:art.FaceCenter;
            if(marker==null)return;
            Vector3 markerInAsset=Vector3.Scale(art.transform.InverseTransformPoint(marker.position),art.transform.localScale);
            // Both markers use the same rigid inverse mount calculation; their reference origins differ above.
            var goal=RacketPoseMath.SocketForFace(bodyPose,externalFace,externalRotation,art.FacingCorrection,
                markerInAsset,art.transform.localPosition,art.transform.localRotation);
            Quaternion handToSocket=Quaternion.Inverse(hand.rotation)*socket.rotation;
            Vector3 socketOffset=Quaternion.Inverse(hand.rotation)*(socket.position-hand.position);
            Quaternion handRotation=goal.rotation*Quaternion.Inverse(handToSocket);
            Vector3 target=Vector3.Lerp(hand.position,goal.position-handRotation*socketOffset,externalRacketWeight);
            handRotation=Quaternion.Slerp(hand.rotation,handRotation,externalRacketWeight);
            float upperLength=Vector3.Distance(upper.position,lower.position),lowerLength=Vector3.Distance(lower.position,hand.position);
            var delta=target-upper.position;
            float distance=Mathf.Clamp(delta.magnitude,Mathf.Abs(upperLength-lowerLength)+.003f,upperLength+lowerLength-settings.ArmReachMarginM);
            var clamped=upper.position+(delta.sqrMagnitude>.000001f?delta.normalized:body*Vector3.down)*distance;
            ExternalRacketLimited=Vector3.Distance(clamped,target)>.01f;
            var elbow=PlayerMotionMath.KneeTarget(upper.position,clamped,upperLength,lowerLength,
                body*new Vector3(useRight ? .35f : -.35f,-1f,-.15f));
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,clamped-lower.position)*lower.rotation;
            var localHand=Quaternion.Inverse(hand.parent.rotation)*handRotation;
            var neutral=useRight?rightHandReference:leftHandReference;
            ExternalRacketLimited|=Quaternion.Angle(neutral,localHand)>settings.MaximumTrackedWristDegrees;
            hand.localRotation=Quaternion.RotateTowards(neutral,localHand,settings.MaximumTrackedWristDegrees);
            ExternalRacketErrorM=Vector3.Distance(marker.position,bodyPose.position+body*externalFace);
        }
        private void CaptureRenderedRotations() { for (int i = 0; i < joints.Length; i++) renderedRotations[i] = joints[i].localRotation; }
        private void Rotate(Transform bone, Vector3 axis, float degrees) => bone.rotation = Quaternion.AngleAxis(degrees,BodyRotation*axis)*bone.rotation;
        private void ApplyStroke()
        {
            bool rightHand = visual.RightHand; float sign = rightHand ? 1 : -1;
            var upper = rightHand ? upperR : upperL; var lower = rightHand ? lowerR : lowerL;
            var shoulder = rightHand ? shoulderR : shoulderL; var hand = rightHand ? handR : handL;
            PlayerVisualStroke kind = stroke; float windup, strike;
            if (reviewPose == PlayerMotionReviewPose.Forehand || reviewPose == PlayerMotionReviewPose.Backhand ||
                reviewPose == PlayerMotionReviewPose.OverheadLeft || reviewPose == PlayerMotionReviewPose.OverheadRight)
            {
                kind = reviewPose == PlayerMotionReviewPose.Forehand ? PlayerVisualStroke.Forehand : reviewPose == PlayerMotionReviewPose.Backhand ? PlayerVisualStroke.Backhand : PlayerVisualStroke.Overhead;
                windup = 0; strike = 1;
            }
            else
            {
                if (swingAge >= settings.SwingSeconds) return;
                PlayerMotionMath.StrokeWeights(swingAge/settings.SwingSeconds,out windup,out strike);
            }
            if (kind == PlayerVisualStroke.Toss)
            { Rotate(rightHand ? upperL : upperR,Vector3.forward,-sign*105*(windup+strike)); return; }
            if (kind == PlayerVisualStroke.Overhead)
            {
                Rotate(shoulder,Vector3.forward,sign*(3*windup+6*strike));
                Rotate(upper,Vector3.forward,sign*(105*windup+130*strike));
                Rotate(lower,Vector3.up,-sign*(25*windup-10*strike)); Rotate(chest,Vector3.right,-5*windup+5*strike);
                Rotate(hand,Vector3.right,-5*windup+6*strike);
            }
            else
            {
                float across = kind == PlayerVisualStroke.Backhand ? -1 : 1;
                Rotate(shoulder,Vector3.up,sign*across*(-3*windup+5*strike));
                Rotate(upper,Vector3.forward,sign*(18*windup+35*strike));
                Rotate(upper,Vector3.up,sign*across*(35*windup-65*strike));
                Rotate(lower,Vector3.up,sign*across*(15*windup-20*strike));
                Rotate(chest,Vector3.up,sign*across*(-settings.SwingTorsoDegrees*windup+settings.SwingTorsoDegrees*strike));
                Rotate(hand,Vector3.up,sign*across*(-5*windup+7*strike));
            }
        }
        private void UpdateFoot(Foot foot, float side, float run, float dt, Quaternion body, Vector3 sampleRoot)
        {
            Vector3 home = sampleRoot+body*foot.ReferencePosition;
            if (!foot.Initialized)
            { foot.Plant = foot.Target = foot.LiftFrom = home; foot.Initialized = true; foot.Stance = foot.Phase < .5f; foot.Recovering = false; }
            if (movingWeight < .045f)
            {
                if (!foot.Recovering && Vector3.Distance(foot.Target,home)>.015f) { foot.Recovering = true; foot.Recovery = 0; foot.LiftFrom = foot.Target; }
                if (foot.Recovering)
                {
                    foot.Recovery += dt/.22f; foot.Target = PlayerMotionMath.SwingFoot(foot.LiftFrom,home,foot.Recovery,.035f);
                    if (foot.Recovery>=1) { foot.Recovering = false; foot.Plant = foot.Target = home; }
                }
                else foot.Target = foot.Plant;
                return;
            }
            foot.Recovering = false;
            float frequency = Mathf.Lerp(settings.WalkCyclesPerSecond,settings.RunCyclesPerSecond,run);
            float duty = Mathf.Lerp(settings.WalkStanceFraction,settings.RunStanceFraction,run);
            var direction = velocity.sqrMagnitude > .0001f ? velocity.normalized : body*Vector3.forward;
            float lateral = Mathf.Abs((Quaternion.Inverse(body)*direction).x);
            duty = Mathf.Lerp(duty,Mathf.Min(duty,.20f),lateral);
            float halfStride = Mathf.Min(settings.MaximumHalfStrideM,velocity.magnitude*duty/(2*frequency))*movingWeight;
            foot.Phase = Mathf.Repeat(foot.Phase+frequency*dt,1);
            bool stance = foot.Phase < duty;
            if (stance && !foot.Stance)
            {
                // Continue from the last swing sample; avoid snapping to a new plant at phase wrap.
                foot.Plant = foot.Target; foot.Plant.y = home.y;
            }
            if (!stance && foot.Stance) foot.LiftFrom = foot.Target;
            foot.Stance = stance;
            if (stance)
            {
                foot.Target = foot.Plant;
                var relative = Quaternion.Inverse(body)*(foot.Plant-sampleRoot);
                // Lift before a planted leg is overextended or a lateral step crosses the body centre.
                if (Vector3.Distance(foot.Upper.position+sampleRoot-avatarRoot.position,foot.Target)>(foot.UpperLength+foot.LowerLength)*.985f || relative.x*side<.025f)
                { foot.Phase = duty; foot.Stance = false; foot.LiftFrom = foot.Target; }
            }
            if (!foot.Stance)
            {
                float progress = Mathf.Clamp01((foot.Phase-duty)/(1-duty));
                float remaining = (1-foot.Phase)/frequency;
                var landing = home+velocity*remaining+direction*halfStride; landing.y = home.y;
                // Prevent a swing target on the other foot's side; world-space plants remain fixed.
                var local = Quaternion.Inverse(body)*(landing-sampleRoot);
                local.x = side*Mathf.Max(.07f,local.x*side); landing = sampleRoot+body*local;
                foot.Target = PlayerMotionMath.SwingFoot(foot.LiftFrom,landing,progress,settings.StepLiftM*movingWeight);
            }
        }
        private static void SolveLeg(Foot foot, Quaternion body)
        {
            Vector3 knee = PlayerMotionMath.KneeTarget(foot.Upper.position,foot.Target,foot.UpperLength,foot.LowerLength,body*Vector3.forward);
            foot.Upper.rotation = Quaternion.FromToRotation(foot.Lower.position-foot.Upper.position,knee-foot.Upper.position)*foot.Upper.rotation;
            foot.Lower.rotation = Quaternion.FromToRotation(foot.Ankle.position-foot.Lower.position,foot.Target-foot.Lower.position)*foot.Lower.rotation;
            foot.Ankle.rotation = body*foot.ReferenceRotation;
        }
        private void OnDestroy() { if (visual != null && visual.MotionOwner == this) visual.MotionOwner = null; if (ownsSettings && settings != null) Destroy(settings); }
    }
}
