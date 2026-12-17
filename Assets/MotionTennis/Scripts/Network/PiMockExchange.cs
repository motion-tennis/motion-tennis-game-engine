using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MotionTennis.PhysicsUdp;
using UnityEngine;

namespace MotionTennis.Presentation
{
    // Serialized name retained so the existing Pi Mock scenes migrate to physics UDP.
    // Local presentation/keyboard-contact preview, not a hardware-ready match.
    [DefaultExecutionOrder(-100)]
    public sealed class PiMockExchange : MonoBehaviour
    {
        private static readonly HashSet<PiMockExchange> instances=new HashSet<PiMockExchange>();
        private static PiMockExchange owner;
        [SerializeField] private string udpBindAddress="192.168.50.196";
        [Tooltip("127.0.0.1 for Tools/PiMock/pi_mock.py; the real Pi IPv4 address for pi_node.")]
        [SerializeField] private string piAddress="127.0.0.1";
        [SerializeField] private int unityInputPort=41050;
        [SerializeField] private int piResultPort=41051;
        // Legacy scene field only. StartServer always selects motion_v04.proto replies.
        [SerializeField,HideInInspector] private bool rawUdpDiagnostics=false;
        [SerializeField] private bool startOnPlay=true;
        [Tooltip("Preserve the working Python socket's initial Hallo bootstrap. Input ACKs still use Protobuf InputResult.")]
        [SerializeField] private bool sendHelloOnStart=true;
        [Tooltip("Bounded packet evidence, including rejected sources and malformed payloads. Written outside Assets on an export task.")]
        [SerializeField] private bool captureOnStart=true;
        [SerializeField,Range(5,60)] private int captureSeconds=15;
        private PhysicsUdpEndpoint endpoint;
        private bool startPending,backgroundOwned,previousBackground,details;
        private string error="",courtStatus="Play / confirm the four reported Pi slot bindings in the lobby.";
        private long loggedWarnings;
        private double nextWarning;
        private PresentationShell shell;
        private RallyPracticeProvider practice;
        private PiMockRacketPresentation racketPresentation;
        private int calibrationSlot;
        private Task captureExport;
        private bool captureAwaitingExport;
        private string capturePath="",captureStatus="";
        private Vector2 detailsScroll;
        private bool freezeMessageDisplay,showRawBytes;
        private RawUdpFrame frozenTraffic;
        private string savedPiAddress,savedBindAddress,sourceNotice="";
        private bool savedHelloOnStart;
        public PhysicsPeerFrame Frame { get; private set; }
        public RawUdpFrame RawFrame { get; private set; }
        public bool RawUdpDiagnosticMode => endpoint?.RawDiagnostics??rawUdpDiagnostics;
        public string Error => error;
        public bool Running => endpoint?.Running==true;
        public string PeerAddress => piAddress;
        public bool UsingPythonMock => udpBindAddress=="127.0.0.1"&&piAddress=="127.0.0.1";
        private bool CanSwitchInputSource => Application.isPlaying&&(practice==null||!practice.Active)&&
            (shell==null||shell.Mode==SessionMode.LocalPreview&&(shell.Screen==ShellScreen.Start||shell.Screen==ShellScreen.Lobby));
        private string PythonMockPath => Path.GetFullPath(Path.Combine(Application.dataPath,"..","Tools","PiMock","pi_mock.py"));
        private static string QuotePowerShell(string value) => "'"+value.Replace("'","''")+"'";
        public string PythonMockStartCommand
        {
            get
            {
                var hands=new string[4];
                for(int i=0;i<4;i++)hands[i]=racketPresentation==null||racketPresentation.RightHandForSlot((PlayerSlot)(i+1))?"R":"L";
                return "python "+QuotePowerShell(PythonMockPath)+" --host 127.0.0.1 --bind 127.0.0.1 --unity-port "+
                    unityInputPort+" --pi-port "+piResultPort+" --motion cycle --hands "+string.Join(",",hands);
            }
        }
        public bool UsePythonMock()
        {
            if(!CanSwitchInputSource) { sourceNotice="Return to Start or Lobby before changing the input source.";return false; }
            if(UsingPythonMock) { sourceNotice="Python Mock is already selected. Start the script in your terminal.";return true; }
            savedPiAddress=piAddress;savedBindAddress=udpBindAddress;savedHelloOnStart=sendHelloOnStart;
            ChangeInputSource("127.0.0.1","127.0.0.1",false);
            sourceNotice="PYTHON MOCK selected. Copy the start command, run it in PowerShell, then assign and confirm all four slots.";
            return true;
        }
        public bool RestorePiSource()
        {
            if(!CanSwitchInputSource||savedPiAddress==null) { sourceNotice="Return to Start or Lobby to restore the previous Pi settings.";return false; }
            ChangeInputSource(savedPiAddress,savedBindAddress,savedHelloOnStart);
            savedPiAddress=null;savedBindAddress=null;
            sourceNotice="Previous Pi settings restored. Reassign and confirm the current Pi controllers.";
            return true;
        }
        private void ChangeInputSource(string peer,string bind,bool greet)
        {
            // Save old capture metadata and release the old socket before changing its peer.
            StopServer();piAddress=peer;udpBindAddress=bind;sendHelloOnStart=greet;
            freezeMessageDisplay=false;frozenTraffic=null;
            var adapter=GetComponent<PiMockLobbyAdapter>();
            adapter?.ResetSourceBindings();racketPresentation?.ResetForInputSourceChange();
            if(adapter!=null&&shell?.Lobby!=null)shell.Lobby.SetLocalAdapterOverride(adapter);
            courtStatus="Input source changed / reassign and confirm four slots before Start Match.";
            StartServer();
        }
        public void ConfigureNetwork(string address,int inputPort,int resultPort,bool rawDiagnostics=false,string localBindAddress=null,bool greetOnStart=true)
        {
            if(endpoint!=null)return;
            piAddress=address;unityInputPort=inputPort;piResultPort=resultPort;rawUdpDiagnostics=rawDiagnostics;
            if(!string.IsNullOrWhiteSpace(localBindAddress))udpBindAddress=localBindAddress;
            sendHelloOnStart=greetOnStart;
        }
        public void ConfigureCourtMode(PresentationShell value,RallyPracticeProvider provider=null) { shell=value;practice=provider; }
        public void ConfigureRacketPresentation(PiMockRacketPresentation value) => racketPresentation=value;
        public void SetCourtStatus(string text,bool setupAvailable) { courtStatus=text; }
        private void OnEnable() { instances.Add(this);startPending=startOnPlay&&Application.isPlaying; }
        public void StartServer()
        {
            startPending=false;
            if(endpoint!=null)return;
            // The user selected proto/motion_v04.proto for all scene replies.
            // Ignore legacy serialized raw-ACK settings retained in an already opened scene.
            rawUdpDiagnostics=false;
            if(owner!=null&&owner!=this) { error="Another Pi UDP endpoint already owns the Unity listener.";Debug.LogError(error,this);return; }
            PhysicsUdpEndpoint candidate=null;
            try
            {
                candidate=new PhysicsUdpEndpoint(udpBindAddress,unityInputPort,piAddress,piResultPort,rawUdpDiagnostics);candidate.Start();
                endpoint=candidate;owner=this;error="";loggedWarnings=0;nextWarning=0;
                freezeMessageDisplay=false;frozenTraffic=null;
                previousBackground=Application.runInBackground;backgroundOwned=true;Application.runInBackground=true;
                Debug.Log("PI PHYSICS UDP listening / "+udpBindAddress+":"+unityInputPort+" / replies to "+piAddress+":"+piResultPort+
                    (rawUdpDiagnostics?" / RAW UDP DIAGNOSTICS / all senders and formats / Hallo + ACK":
                    " / motion.v04 / keyboard ball contacts / no TCP listeners"),this);
                Debug.Log("PI ACK format / motion.v04 Envelope.input_result / copied InputIdentity / destination "+piAddress+":"+piResultPort,this);
                if(captureOnStart)StartPacketCapture();
                if(sendHelloOnStart)SendHelloToPi();
            }
            catch(Exception e)
            {
                candidate?.Dispose();error=e.GetType().Name+": "+e.Message;
                Debug.LogError("PI PHYSICS UDP listener start failed / "+udpBindAddress+":"+unityInputPort+" / "+error,this);
            }
        }
        private void Update()
        {
            if(startPending)StartServer();
            PollCaptureExport();
            if(endpoint==null)return;
            endpoint.PumpFrame((ulong)Math.Max(1,Time.frameCount));Frame=endpoint.Capture();
            RawFrame=endpoint.CaptureRaw();
            if(captureAwaitingExport&&!endpoint.PacketCapture.Active)SavePacketCapture();
            long warnings=Frame.Invalid+Frame.Overloaded+Frame.Expired+Frame.SendErrors;
            if(warnings>loggedWarnings&&Time.unscaledTimeAsDouble>=nextWarning)
            {
                loggedWarnings=warnings;nextWarning=Time.unscaledTimeAsDouble+3;
                Debug.LogWarning("PI PHYSICS UDP diagnostic warning / "+Frame.LastWarning+" / movement retained; no hit/cue is inferred.",this);
            }
        }
        public void StopServer()
        {
            if(captureAwaitingExport)SavePacketCapture();
            startPending=false;endpoint?.Dispose();endpoint=null;Frame=null;RawFrame=null;
            if(owner==this)owner=null;
            if(backgroundOwned) { Application.runInBackground=previousBackground;backgroundOwned=false; }
        }
        public static void ShutdownAllEndpoints()
        { foreach(var instance in new List<PiMockExchange>(instances))if(instance!=null)instance.StopServer();owner=null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEndpoints() { ShutdownAllEndpoints();instances.Clear(); }
        private void OnDisable() { StopServer();instances.Remove(this); }
        private void OnApplicationQuit() => StopServer();
        [ContextMenu("Diagnostics/Send Hallo to Pi")]
        public void SendHelloToPi()
        {
            if(endpoint?.RequestHello()==true)
                Debug.Log("PI RAW UDP Hallo queued / bound Unity port "+unityInputPort+" -> "+piAddress+":"+piResultPort,this);
        }
        [ContextMenu("Diagnostics/Start UDP packet capture")]
        public void StartPacketCapture()
        {
            if(!Application.isPlaying||endpoint==null) { captureStatus="Start the UDP listener in PlayMode first.";return; }
            PollCaptureExport();
            if(captureExport!=null) { captureStatus="Previous capture is still being saved.";return; }
            string directory=Application.isEditor?Path.GetFullPath(Path.Combine(Application.dataPath,"..","Tools","PiMock","Captures")):
                Path.Combine(Application.persistentDataPath,"PiUdpCaptures");
            capturePath=Path.Combine(directory,"pi-udp-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".json");
            endpoint.PacketCapture.Start(captureSeconds);captureAwaitingExport=true;
            captureStatus="Recording "+captureSeconds+" s / includes packets rejected before decoding.";
            Debug.Log("PI UDP capture started / "+captureSeconds+" s / output: "+capturePath,this);
        }
        [ContextMenu("Diagnostics/Stop and save UDP packet capture")]
        public void SavePacketCapture()
        {
            if(endpoint==null||!captureAwaitingExport)return;
            endpoint.PacketCapture.Stop();var snapshot=endpoint.PacketCapture.Snapshot();captureAwaitingExport=false;
            var metadata=new Dictionary<string,string>
            {
                {"expected_protocol",RawUdpDiagnosticMode?"none / raw UDP diagnostics":"motion.v04 / physics UDP proposal"},
                {"schema_sha256",PhysicsCodec.SchemaSha256},
                {"unity_version",Application.unityVersion},{"scene",gameObject.scene.name},
                {"unity_bind",udpBindAddress+":"+unityInputPort},{"expected_pi",piAddress+":"+piResultPort},
                {"source_profile",UsingPythonMock?"python_mock_loopback":"configured_pi"},
                {"unity_session",endpoint.UnitySession.ToString()},{"startup_error",error},
                {"last_endpoint_warning",Frame?.LastWarning??""},
                {"transport_mode",RawUdpDiagnosticMode?"raw_udp_diagnostic":"physics_protobuf"},
                {"startup_datagram",sendHelloOnStart?"UTF-8 Hallo bootstrap (not an input ACK)":"none"},
                {"ack_policy",RawUdpDiagnosticMode?"UTF-8 ACK to configured Pi endpoint; ACK messages are not acknowledged again":"correlated Protobuf InputResult to configured Pi endpoint"},
                {"filter_policy",RawUdpDiagnosticMode?"All UDP peers/formats accepted for diagnostics only; no player state is created.":
                    "Exact configured Pi IPv4 and source port required; no policy changed by capture."}
            };
            string path=capturePath;captureStatus="Saving capture / RX="+snapshot.Rx+" / TX="+snapshot.Tx;
            // The snapshot is detached. File IO/JSON writing never blocks the socket/render loop.
            captureExport=Task.Run(()=>UdpPacketCapture.WriteJson(path,snapshot,metadata));
            Debug.Log("PI UDP capture export queued / RX="+snapshot.Rx+" / TX="+snapshot.Tx+" / "+path,this);
        }
        private void PollCaptureExport()
        {
            if(captureExport==null||!captureExport.IsCompleted)return;
            if(captureExport.IsFaulted)
            {
                captureStatus="Capture export failed: "+captureExport.Exception.GetBaseException().Message;
                Debug.LogError(captureStatus,this);
            }
            else { captureStatus="Saved packet capture: "+capturePath;Debug.Log("PI UDP capture saved / "+capturePath,this); }
            captureExport=null;
        }
        private string TrafficCounts => RawFrame==null?"UDP RX=0 / ACK sent=0 / Hallo sent=0":
            "UDP RX="+RawFrame.Received+" / ACK sent="+RawFrame.AcksSent+" / Hallo sent="+RawFrame.HellosSent;
        private void DrawInputSource()
        {
            GUILayout.Label(UsingPythonMock?"INPUT SOURCE / PYTHON MOCK / synthetic racket poses":"INPUT SOURCE / configured Pi UDP peer");
            GUILayout.Label("Switching clears slot assignments and local arm-down calibration.");
            GUILayout.Label("Source selection lasts for this Play session.");
            bool enabled=GUI.enabled;GUI.enabled=enabled&&CanSwitchInputSource;
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(UsingPythonMock?"Python Mock selected":"Use Python Mock"))UsePythonMock();
            if(savedPiAddress!=null&&GUILayout.Button("Restore Pi Connection"))RestorePiSource();
            GUILayout.EndHorizontal();GUI.enabled=enabled;
            if(!CanSwitchInputSource)
            {
                GUILayout.Label("Source changes require Local Preview in Start or Lobby, with the rally stopped.");
                if(shell!=null&&shell.Mode==SessionMode.LocalPreview&&shell.Screen==ShellScreen.Match&&GUILayout.Button("Return to Lobby to Switch"))
                    shell.ShowScreen(ShellScreen.Lobby);
            }
            if(!string.IsNullOrEmpty(sourceNotice))GUILayout.Label(sourceNotice);
            if(!UsingPythonMock)return;
            GUILayout.Label("Run the copied command in PowerShell. Python is not started automatically.");
            GUILayout.Label("Use one mock process. Stop it before restoring the Pi.");
            GUILayout.TextField(PythonMockPath);
            if(!File.Exists(PythonMockPath))
            { GUILayout.Label("Python mock file is missing. Open the full game-engine project checkout.");return; }
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Copy Python Start Command"))GUIUtility.systemCopyBuffer=PythonMockStartCommand;
            if(GUILayout.Button("Copy Dependency Install Command"))
                GUIUtility.systemCopyBuffer="python -m pip install -r "+QuotePowerShell(Path.Combine(Path.GetDirectoryName(PythonMockPath),"requirements.txt"));
            GUILayout.EndHorizontal();
        }
        private void DrawCalibration()
        {
            GUILayout.Label("LOCAL VISUAL CALIBRATION / arm down / Pi data and ACKs unchanged");
            if(racketPresentation==null) { GUILayout.Label("Open the Physics UDP Court scene to calibrate its player rigs.");return; }
            calibrationSlot=GUILayout.Toolbar(calibrationSlot,new[]{"A1","A2","B1","B2"});
            var slot=(PlayerSlot)(calibrationSlot+1);var input=Frame?.ForSlot(calibrationSlot).Input;
            GUILayout.Label(slot+" / controller "+(input==null?"waiting":input.Identity.Controller.ToString())+" / "+
                (racketPresentation.RightHandForSlot(slot)?"right":"left")+" hand");
            GUILayout.Label("Stand in your neutral forward direction. Arm straight down, wrist relaxed, racket face forward; hold still for 0.8 s.");
            if(racketPresentation.CalibratingSlot.HasValue)GUILayout.Label("Currently calibrating "+racketPresentation.CalibratingSlot.Value+". Keep that controller still.");
            GUILayout.BeginHorizontal();
            bool enabled=GUI.enabled;GUI.enabled=enabled&&racketPresentation.CalibratingSlot==null;
            if(GUILayout.Button("Calibrate: arm down"))racketPresentation.StartArmDownCalibration(slot);
            GUI.enabled=enabled;
            if(GUILayout.Button("Reset selected reference"))racketPresentation.ResetArmDownCalibration(slot);
            if(racketPresentation.CalibratingSlot.HasValue&&GUILayout.Button("Cancel calibration"))racketPresentation.CancelArmDownCalibration();
            GUILayout.EndHorizontal();
            racketPresentation.ImuOnlyArmAssist=GUILayout.Toggle(racketPresentation.ImuOnlyArmAssist,"IMU-only visual arm assist / estimated position");
            GUILayout.Label(racketPresentation.CalibrationStatus(slot));
            if(!string.IsNullOrEmpty(racketPresentation.CalibrationCommand))GUILayout.Label(racketPresentation.CalibrationCommand);
            GUILayout.Label("Wire: racket orientation + optional shoulder-relative grip. No shoulder/elbow joints or measured depth. Local reference lasts this Play session.");
        }
        private void DrawLiveMessages()
        {
            GUILayout.Label("LIVE MESSAGES / available independently of file capture");
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(freezeMessageDisplay?"Resume message display":"Freeze message display"))
            {
                freezeMessageDisplay=!freezeMessageDisplay;
                frozenTraffic=freezeMessageDisplay?RawFrame:null;
            }
            var shown=freezeMessageDisplay?frozenTraffic:RawFrame;
            if(GUILayout.Button("Copy received message")&&shown!=null)
                GUIUtility.systemCopyBuffer=shown.LastPeer+"\n"+shown.LastDecision+"\n"+shown.LastDecoded+"\n"+shown.LastPreview+"\n"+shown.LastHex;
            if(GUILayout.Button("Copy last ACK")&&shown!=null)
                GUIUtility.systemCopyBuffer=shown.LastAckPeer+"\n"+shown.LastAckSummary+"\n"+shown.LastAckHex;
            GUILayout.EndHorizontal();
            if(freezeMessageDisplay)GUILayout.Label("Message display frozen / reception, ACKs and counters continue.");
            if(shown==null) { GUILayout.Label("Waiting for UDP messages.");return; }
            GUILayout.Label("Last message from "+(string.IsNullOrEmpty(shown.LastPeer)?"waiting":shown.LastPeer)+" / "+shown.LastBytes+" bytes");
            GUILayout.TextArea(shown.LastDecoded??"",GUILayout.Height(100));
            GUILayout.Label("Receive decision: "+shown.LastDecision);
            GUILayout.Label("Last outgoing ACK to "+(string.IsNullOrEmpty(shown.LastAckPeer)?piAddress+":"+piResultPort:shown.LastAckPeer)+
                " / "+shown.LastAckBytes+" bytes / Protobuf InputResult");
            GUILayout.TextArea(shown.LastAckSummary??"",GUILayout.Height(100));
            showRawBytes=GUILayout.Toggle(showRawBytes,"Show raw received text and RX/TX hex");
            if(showRawBytes)
            {
                GUILayout.Label("Received text / binary UTF-8 preview");
                GUILayout.TextArea(shown.LastPreview??"",GUILayout.Height(65));
                GUILayout.Label("RX hex / first 256 bytes");GUILayout.TextArea(shown.LastHex??"",GUILayout.Height(55));
                GUILayout.Label("ACK hex / first 256 bytes");GUILayout.TextArea(shown.LastAckHex??"",GUILayout.Height(55));
            }
        }
        private void OnGUI()
        {
            if(!Application.isPlaying)return;
            bool court=shell!=null;
            float scale=Mathf.Max(.55f,Mathf.Min(Screen.width/1920f,Screen.height/1080f));
            Matrix4x4 original=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(court&&shell.Screen!=ShellScreen.Match&&!details)
            {
                GUILayout.BeginArea(new Rect(Screen.width/scale-456,8,440,82),GUI.skin.box);
                if(GUILayout.Button("Pi UDP details"+(endpoint?.PacketCapture.Active==true?" / recording":"")))details=true;
                GUILayout.Label(TrafficCounts);
                GUILayout.EndArea();GUI.matrix=original;return;
            }
            bool expanded=details||!court;
            GUILayout.BeginArea(new Rect(16,16,court?760:960,expanded?760:140),GUI.skin.box);
            GUILayout.Label("MOTION TENNIS / UDP / Protobuf ACK: motion.v04 InputResult");
            if(court&&GUILayout.Button(details?"Hide Pi details":"Pi UDP details"))details=!details;
            GUILayout.Label(TrafficCounts);
            if(!string.IsNullOrEmpty(error))GUILayout.Label(error);
            if(!expanded)
            {
                if(endpoint?.PacketCapture.Active==true)GUILayout.Label("Packet capture recording / message display available in Pi UDP details.");
                GUILayout.EndArea();GUI.matrix=original;return;
            }
            detailsScroll=GUILayout.BeginScrollView(detailsScroll);
            DrawInputSource();
            GUILayout.Label("Unity UDP "+udpBindAddress+":"+unityInputPort+" / Pi "+piAddress+":"+piResultPort);
            GUILayout.Label("ACK format: motion.v04 Envelope.input_result / copied identity / no TCP length prefix.");
            if(GUILayout.Button("Send Hallo to Pi"))SendHelloToPi();
            DrawCalibration();
            DrawLiveMessages();
            bool recording=endpoint?.PacketCapture.Active==true;
            if(GUILayout.Button(recording?"Stop and save UDP capture":"Capture "+captureSeconds+" s of Pi UDP packets"))
            { if(recording)SavePacketCapture();else StartPacketCapture(); }
            GUILayout.Label(captureStatus);
            if(!string.IsNullOrEmpty(capturePath))
            { GUILayout.TextField(capturePath);if(GUILayout.Button("Copy capture path"))GUIUtility.systemCopyBuffer=capturePath; }
            GUILayout.Label(courtStatus);
            if(Frame!=null)
            {
                GUILayout.Label("Pi session="+Frame.Session+" / protocol RX="+Frame.Received+" / ACK sent="+Frame.Results+
                    " / invalid="+Frame.Invalid+" / duplicate="+Frame.Duplicates+" / expired="+Frame.Expired+" / send errors="+Frame.SendErrors);
                var s=Frame.Status;
                GUILayout.Label(s==null?"PiStatus unavailable":"Pi reports: results accepted="+s.ResultsAccepted+" / timeouts="+s.Timeouts+
                    " / camera="+(s.CameraConnected?"connected":"unavailable / IMU-only")+" / status="+(Frame.StatusFresh?"current":"stale"));
                for(int i=0;i<4;i++)
                {
                    var input=Frame.ForSlot(i).Input;
                    GUILayout.Label(((PlayerSlot)(i+1))+": "+(input==null?"waiting":"controller "+input.Identity.Controller+
                        " / sample "+input.Identity.Sample+" / "+(input.PositionValid?"grip + orientation":"orientation only / retained visual grip")));
                }
                GUILayout.Label("Latest diagnostic: "+Frame.LastWarning);
            }
            else GUILayout.Label("Waiting for the configured Pi or Python UDP mock.");
            if(!Running&&GUILayout.Button("Retry UDP listener"))StartServer();
            if(court&&GUILayout.Button("Return to lobby / revalidate bindings"))shell.ShowScreen(ShellScreen.Lobby);
            if(practice!=null)GUILayout.Label("Rally Practice: "+(practice.Paused?practice.PauseReason:practice.Active?"active":"waiting"));
            GUILayout.EndScrollView();GUILayout.EndArea();GUI.matrix=original;
        }
    }
}
