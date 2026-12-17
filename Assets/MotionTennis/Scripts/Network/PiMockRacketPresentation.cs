using System;
using MotionTennis.PhysicsUdp;
using UnityEngine;

namespace MotionTennis.Presentation
{
    // One world pose pass, before the sole bone owner. Both cameras render the same pose.
    // Historical script GUID/name retained for MotionTennisPiMockCourt.
    [DefaultExecutionOrder(5)]
    [DisallowMultipleComponent]
    public sealed class PiMockRacketPresentation : MonoBehaviour
    {
        [SerializeField] private PresentationShell shell;
        [SerializeField] private RallyPracticeProvider practice;
        [Header("Physics repository UDP contract / no TCP")]
        [SerializeField] private string unityBindAddress="192.168.50.196";
        [SerializeField] private string piAddress="127.0.0.1";
        [SerializeField] private int unityInputPort=41050;
        [SerializeField] private int piResultPort=41051;
        [SerializeField] private bool sendHelloOnStart=true;
        // Retained only to deserialize older scenes; the exchange enforces Protobuf replies.
        [SerializeField,HideInInspector] private bool rawUdpDiagnostics=false;
        [Tooltip("Body-local sensor mounting used by pi_node's integration-test fusion. Calibrate for real hardware.")]
        [SerializeField] private Vector3 shaftInSensorRh=Vector3.right;
        [SerializeField] private Vector3 faceNormalInSensorRh=Vector3.forward;
        [SerializeField,Range(50,500)] private int visualHoldMilliseconds=150;
        [SerializeField,Range(.01f,.15f)] private float poseSmoothingSeconds=.045f;
        [Tooltip("IMU-only hand translation is an explicit cosmetic estimate, not measured tracking or a hit prediction.")]
        [SerializeField] private bool imuOnlyArmAssist=true;
        [SerializeField,Range(0,1)] private float imuArmRotationWeight=.65f;
        private readonly PlayerPoseCalibration calibration=new PlayerPoseCalibration();
        private string calibrationCommand="";
        private PiMockExchange exchange;
        private readonly PlayerMotionPresentation[] owners=new PlayerMotionPresentation[4];
        private readonly string[] slotStatus=new string[4];
        private readonly Vector3[] displayedGrips=new Vector3[4];
        private readonly Quaternion[] displayedRotations=new Quaternion[4];
        private readonly bool[] hasDisplayedPose=new bool[4];
        private ulong source;
        private bool exchangeConfigured;
        public bool ImuOnlyArmAssist { get=>imuOnlyArmAssist;set=>imuOnlyArmAssist=value; }
        public PlayerSlot? CalibratingSlot => calibration.CapturingSlot;
        public string CalibrationCommand => calibrationCommand;
        public bool RightHandForSlot(PlayerSlot slot)
        {
            if(practice!=null&&practice.TryGetPlayerVisual(slot,out var visual,out _))return visual.RightHand;
            return shell?.Lobby?.Snapshot?.At(slot)?.RightHand??true;
        }
        public string CalibrationStatus(PlayerSlot slot)
        {
            var input=exchange?.Frame?.ForSlot((int)slot-1).Input;
            return calibration.Status(slot,input,RightHandForSlot(slot))+"\n"+
                (input==null?"Waiting for Pi input.":input.PositionValid?"Camera grip available / arm solved with IK / depth is not measured.":
                    imuOnlyArmAssist?"IMU only / arm position is a VISUAL ESTIMATE.":"IMU only / no measured hand position; last/neutral grip retained.");
        }
        public bool StartArmDownCalibration(PlayerSlot slot)
        {
            int i=(int)slot-1;
            if(i<0||i>3) { calibrationCommand="Choose a valid slot.";return false; }
            var sample=exchange?.Frame?.ForSlot(i)??default;
            bool accepted=calibration.Start(slot,sample,RightHandForSlot(slot),PhysicsClock.NowUs,out calibrationCommand);
            if(accepted)calibrationCommand="Arm down, wrist straight, racket face toward your normal forward direction. Hold still.";
            return accepted;
        }
        public void ResetArmDownCalibration(PlayerSlot slot) { calibration.Reset(slot);calibrationCommand="Local visual reference cleared."; }
        public void CancelArmDownCalibration() { calibration.Cancel();calibrationCommand="Calibration cancelled."; }
        public void ResetForInputSourceChange()
        {
            calibration.Cancel();
            for(int i=0;i<4;i++)calibration.Reset((PlayerSlot)(i+1));
            calibrationCommand="Input source changed. Calibrate again for the selected source.";
            source=0;Clear(true);
        }
        public void Configure(PresentationShell value,RallyPracticeProvider provider) { shell=value;practice=provider; }
        private void Awake() => EnsureExchange();
        private void OnEnable() => EnsureExchange();
        private void EnsureExchange()
        {
            if(!Application.isPlaying||exchangeConfigured&&exchange!=null)return;
            if(shell==null)shell=FindFirstObjectByType<PresentationShell>();
            if(practice==null)practice=GetComponent<RallyPracticeProvider>();
            exchange=GetComponentInChildren<PiMockExchange>(true);
            if(exchange==null)
            {
                var endpoint=new GameObject("Pi physics UDP / racket pose exchange");
                endpoint.transform.SetParent(transform,false);exchange=endpoint.AddComponent<PiMockExchange>();
            }
            exchange.ConfigureNetwork(piAddress,unityInputPort,piResultPort,rawUdpDiagnostics,unityBindAddress,sendHelloOnStart);
            exchange.ConfigureCourtMode(shell,practice);
            exchange.ConfigureRacketPresentation(this);
            if(shell!=null&&shell.Lobby!=null)
            {
                var lobby=exchange.GetComponent<PiMockLobbyAdapter>()??exchange.gameObject.AddComponent<PiMockLobbyAdapter>();
                lobby.Configure(exchange,shell.Lobby);shell.Lobby.SetLocalAdapterOverride(lobby);
            }
            exchangeConfigured=true;
        }
        private void Clear(bool immediate=false)
        {
            foreach(var owner in owners)if(owner!=null)owner.ClearExternalRacketPose(immediate);
            Array.Clear(hasDisplayedPose,0,hasDisplayedPose.Length);
        }
        private void Update()
        {
            var slot=calibration.CapturingSlot;
            if(slot.HasValue)
            {
                calibration.Update(exchange?.Frame?.ForSlot((int)slot.Value-1)??default,RightHandForSlot(slot.Value),PhysicsClock.NowUs);
                if(!calibration.IsCapturing)
                    calibrationCommand=slot.Value+" / "+calibration.Status(slot.Value,exchange?.Frame?.ForSlot((int)slot.Value-1).Input,RightHandForSlot(slot.Value));
            }
        }
        private void LateUpdate()
        {
            if(exchange==null)return;
            bool playing=shell!=null&&practice!=null&&practice.Active&&shell.Mode==SessionMode.LocalPreview&&shell.Screen==ShellScreen.Match;
            var frame=exchange.Frame;
            if(!playing)
            { Clear();exchange.SetCourtStatus("Play / connect each reported Pi slot / confirm / Apply Preview Setup / Start Match.",false);return; }
            if(frame==null)return; // A diagnostic outage never hands the arms back to idle.
            if(source!=frame.Session) { Clear(true);source=frame.Session; }
            for(int i=0;i<4;i++)
            {
                var slot=(PlayerSlot)(i+1);var sample=frame.ForSlot(i);var input=sample.Input;
                if(!practice.TryGetPlayerVisual(slot,out var visual,out var driver))
                { if(owners[i]!=null)owners[i].ClearExternalRacketPose();owners[i]=null;hasDisplayedPose[i]=false;slotStatus[i]=slot+": rig missing";continue; }
                if(owners[i]!=driver)
                { if(owners[i]!=null)owners[i].ClearExternalRacketPose(true);owners[i]=driver;hasDisplayedPose[i]=false; }
                if(input==null||shell.Lobby?.RacketAdapter?.Accepts(slot,input.Identity)!=true)
                { slotStatus[i]=slot+": awaiting confirmed source";continue; }
                if(!driver.CanPresentExternalRacket) { slotStatus[i]=slot+": racket asset missing";continue; }
                Vector3 targetGrip;
                Quaternion targetRotation;bool calibrated=false;
                try
                {
                    targetRotation=PhysicsPoseAdapter.SensorToPose(PlayerPoseCalibration.Sensor(input),
                        shaftInSensorRh,faceNormalInSensorRh);
                    calibrated=calibration.TryGet(slot,input.Identity,visual.RightHand,out var reference)&&
                        driver.TryGetArmDownReference(out _,out _);
                    if(calibrated)
                    {
                        driver.TryGetArmDownReference(out var down,out var shoulder);
                        var rest=PhysicsPoseAdapter.SensorToPose(reference.SensorAtRestRh,shaftInSensorRh,faceNormalInSensorRh);
                        targetRotation=CalibratedPoseMath.Rotation(targetRotation,rest,down.rotation);
                        if(input.PositionValid)
                            targetGrip=reference.HasGripOrigin?CalibratedPoseMath.Position(PlayerPoseCalibration.Grip(input),reference.GripAtRestUnity,down.position):
                                PlayerPoseCalibration.Grip(input);
                        else if(imuOnlyArmAssist)targetGrip=CalibratedPoseMath.AssistedGrip(targetRotation,down,shoulder,imuArmRotationWeight);
                        else targetGrip=hasDisplayedPose[i]?displayedGrips[i]:down.position;
                    }
                    else targetGrip=input.PositionValid?PlayerPoseCalibration.Grip(input):
                        hasDisplayedPose[i]?displayedGrips[i]:driver.NeutralGripFromShoulders(visual.RightHand);
                }
                catch(ArgumentException e) { exchange.SetCourtStatus(e.Message,true);return; }
                float response=PlayerMotionMath.Response(Time.unscaledDeltaTime,poseSmoothingSeconds);
                displayedGrips[i]=hasDisplayedPose[i]?Vector3.Lerp(displayedGrips[i],targetGrip,response):targetGrip;
                displayedRotations[i]=hasDisplayedPose[i]?Quaternion.Slerp(displayedRotations[i],targetRotation,response):targetRotation;
                hasDisplayedPose[i]=true;driver.SetExternalGripPose(displayedGrips[i],displayedRotations[i]);
                bool stale=frame.CapturedUs-sample.ReceivedUs>(ulong)visualHoldMilliseconds*1000;
                slotStatus[i]=slot+": "+(calibrated?"local arm-down reference / ":"")+
                    (stale?"holding last pose / stale input":!input.PositionValid?
                        calibrated&&imuOnlyArmAssist?"IMU only / estimated arm":"IMU only / visual grip retained":
                        driver.ExternalRacketLimited?"arm limit "+driver.ExternalRacketErrorM.ToString("F2")+" m":"live");
            }
            exchange.SetCourtStatus(string.Join(" / ",slotStatus),true);
        }
        private void OnDisable() { calibration.Cancel();Clear(true); }
    }
}
