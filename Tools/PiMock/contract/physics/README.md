# Pinned physics UDP schema

This is the exact `proto/motion_v04.proto` from
https://github.com/motion-tennis/motion-tennis-physics-engine at local revision
`b3696a6` (2026-12-17 import). Its MIT license and copyright notice are preserved
in [LICENSE](LICENSE).

Canonical LF SHA-256:
`66b54f4cc7755f1e39bb2f514c3cce7af0fce0b664e036d18bfb851e1cf264de`.

The Python mock generates its runtime Protobuf module from this file using
grpcio-tools. Unity uses the matching bounded PhysicsCodec. This snapshot makes
the game checkout/mock self-contained; it is not a new schema authority. Update
it only together with the producer, consumer, recorded hash and compatibility
evidence. The older `../pi_unity_v04.proto` is a DIFFERENT historical TCP
contract and must not be used to generate the physics UDP messages.
