using System;
using System.Threading;

namespace MotionTennis.Protocol.V04
{
    // Isolated NO-BALL diagnostic only. This assembly has noEngineReferences=true.
    // Unity render/FixedUpdate/Time.timeScale never schedule this loop. In particular,
    // do not pass an evaluator that accesses Unity Physics, Transform or any MonoBehaviour.
    public sealed class DiagnosticExchangeLoop : IDisposable
    {
        public const ulong StepUs=5000;
        private const ulong MaximumSchedulingLagUs=50000;
        private readonly PiUnityServer server;
        private readonly NoBallDiagnosticEvaluator evaluator=new NoBallDiagnosticEvaluator();
        private readonly ManualResetEvent stop=new ManualResetEvent(false);
        private readonly Thread worker;
        private long steps,lastGapUs,maxGapUs,maxStepUs,skippedTicks;
        private int started,disposed;
        private string failure="";
        public string Failure => Volatile.Read(ref failure);
        public long Steps => Interlocked.Read(ref steps);
        public string Diagnostics => "Diagnostic worker: step=5000 us, steps="+Steps+
            ", last gap="+Interlocked.Read(ref lastGapUs)+" us, max gap="+Interlocked.Read(ref maxGapUs)+
            " us, max work="+Interlocked.Read(ref maxStepUs)+" us, skipped diagnostic ticks="+Interlocked.Read(ref skippedTicks)+(Failure.Length==0?"":" / "+Failure);

        public DiagnosticExchangeLoop(PiUnityServer target)
        {
            server=target??throw new ArgumentNullException(nameof(target));
            worker=new Thread(Run){IsBackground=true,Name="Motion Tennis no-ball exchange (5 ms)"};
        }
        public void Start()
        {
            if(Volatile.Read(ref disposed)!=0)throw new ObjectDisposedException(nameof(DiagnosticExchangeLoop));
            if(Interlocked.Exchange(ref started,1)!=0)throw new InvalidOperationException("Diagnostic loop already started.");
            worker.Start();
        }
        private void Run()
        {
            ulong next=NativeClock.NowUs,previous=0;
            try
            {
                while(!stop.WaitOne(0)&&server.Running)
                {
                    ulong now=NativeClock.NowUs;
                    if(now<next) { stop.WaitOne(1); continue; }
                    long gap=previous==0?0:checked((long)(now-previous)); previous=now;
                    Interlocked.Exchange(ref lastGapUs,gap);
                    if(gap>Interlocked.Read(ref maxGapUs))Interlocked.Exchange(ref maxGapUs,gap);
                    // Strict mode bounds catch-up at 50 ms. The diagnostic warning mode
                    // explicitly skips schedule slots, never queued inputs/capture times.
                    if(now-next>=MaximumSchedulingLagUs)
                    {
                        if(!server.TimingWarningsOnly)throw new InvalidOperationException("Diagnostic scheduler lag="+(now-next)+" us (limit 50000 us).");
                        ulong skipped=(now-next)/StepUs;
                        server.RecordTimingWarning("Diagnostic scheduler lag="+(now-next)+" us; skipped "+skipped+" schedule slots, no capture times rewritten.");
                        server.SkipDiagnosticTicks(skipped);
                        Interlocked.Add(ref skippedTicks,checked((long)skipped)); next+=skipped*StepUs;
                    }
                    server.Maintain();
                    server.EvaluateTick(evaluator);
                    long work=checked((long)(NativeClock.NowUs-now));
                    if(work>Interlocked.Read(ref maxStepUs))Interlocked.Exchange(ref maxStepUs,work);
                    Interlocked.Increment(ref steps);
                    next+=StepUs;
                }
            }
            catch(Exception exception)
            {
                string reason=exception.GetType().Name+": "+exception.Message;
                Volatile.Write(ref failure,reason);
                server.StopAfterDiagnosticFailure(reason+" / "+Diagnostics);
            }
        }
        public void Dispose()
        {
            if(Interlocked.Exchange(ref disposed,1)!=0)return;
            stop.Set();
            // Shutdown never abandons a worker against a new endpoint. No thread abort.
            if(Volatile.Read(ref started)!=0&&Thread.CurrentThread!=worker&&!worker.Join(1000))
            {
                server.StopAfterDiagnosticFailure("Diagnostic worker did not stop within 1 s.");
                // Keep its wait handle alive until the background thread exits.
                return;
            }
            stop.Dispose();
        }
    }
}
