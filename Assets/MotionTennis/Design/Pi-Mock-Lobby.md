# Physics UDP local preview lobby

The existing MotionTennisPiMockCourt scene now uses the physics repository's
motion.v04 UDP proposal, not the former motion.unity.v04 TCP mock.

See [Physics UDP implementation and handoff](Physics-UDP.md) and
[the complete user startup/check guide](../../../Tools/PiMock/README.md).

Play -> select each stable slot -> Connect Racket -> Assign This Racket ->
Confirm in Details -> Apply Preview Setup -> Start Match.

The Pi's reported player_slot supplies the destination. Discovery order never
chooses a team. Local confirmation authorizes this keyboard-contact preview only;
there is no remote association-installation ACK, resume ACK, clock map, measured
tracking depth or hardware-readiness barrier in the current physics proposal.
A packet alone does not confirm a player. Connected Session remains unavailable.

The adapter retains reservations on loss, allows same-binding recovery, and
requires local revalidation after Pi/controller/configuration changes.
