# Pi UDP packet captures

Unity automatically records a bounded 15-second sample after its UDP listener
starts. On the Start/Lobby screens open **Pi UDP details** at the top right for
**Capture 15 s of Pi UDP packets** and **Stop and save UDP capture**.
Open **Pi UDP details** to copy the path. Auto-save logs `PI UDP capture saved`.

Files are `pi-udp-<UTC timestamp>.json`. This directory is outside Assets to avoid
asset import loops. Captures contain raw inbound/outbound datagram samples,
actual peer address/port, lengths, decoding/validation decisions, decoded field
summaries, all-window outcome counts and the expected Unity configuration/hash.
Even packets rejected by the source-address/port filter are included. A file with
zero RX means no UDP datagram reached THIS Unity listener during the window; it
cannot establish that the Pi's format is wrong.

Storage is bounded: the first 64 packets, the first example for up to 32 outcomes,
and the latest 416 packets. Overlap is removed. Every recorded-window packet is
counted, but at most 512 packet records are retained, each with at most 2048 raw
bytes. `datagram_bytes` versus `captured_bytes` identifies truncation. All legal
physics datagrams (at most 1200 bytes) can be retained completely.

Capture buffering is in memory; the detached JSON export runs on a separate task.
The capture itself does not change packet handling. The separately selectable
**Raw Udp Diagnostics** transport mode accepts all peers/formats, sends startup
`Hallo` and raw `ACK` replies to the configured Pi receiver (192.168.50.127:41051).
The Unity scene entry points now enforce typed Physics mode even with a legacy
raw-checkbox value. Real packet analysis showed
motion.v04 inputs: the real pi_node requires InputResult, not an ASCII ACK.
Typed Physics mode retains its configured-source/Protobuf validation. The JSON
metadata names the active mode and its ACK/filter policy. Raw payload previews
are descriptive text; the hex field is the byte evidence. Neither mode creates
a hit from raw traffic. These changes have not been run/compiled/tested by the agent.

User procedure: stop/re-enter PlayMode after compilation, let the Pi send, try
connecting a racket, wait 15 seconds (or stop/save manually), then report the
saved filename or say that capture is ready. The agent can inspect this project's
capture file without controlling Unity or reading a live socket.

Live RX and ACK display is independent of this file window. Open Pi UDP details
to see/copy the last decoded input and last Protobuf reply at any time. Freeze
message display affects only that view. Send Hallo to Pi is available separately
for bootstrap; it does not replace or change the Protobuf ACK.
