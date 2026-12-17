"""Bounded canonical Protobuf codec for the pinned Motion Tennis 0.4 schema only."""
from pathlib import Path
import hashlib
import json
import math
import struct

CONTRACT = Path(__file__).resolve().parent / "contract"
SCHEMA = json.loads((CONTRACT / "schema.json").read_text(encoding="utf-8"))
MESSAGES, ENUMS = SCHEMA["messages"], SCHEMA["enums"]
LIMIT = (1 << 56)-1


def verify_contract():
    for filename, key in (("pi_unity_v04.proto", "schema_sha256"), ("pi-unity-v04-profile.json", "profile_sha256")):
        if hashlib.sha256((CONTRACT / filename).read_bytes()).hexdigest() != SCHEMA[key]:
            raise ValueError(f"Pinned contract changed: {filename}; regenerate both endpoints together")


def varint(value):
    if value < 0 or value >= 1 << 64:
        raise ValueError("Invalid unsigned varint")
    out = bytearray()
    while value >= 128:
        out.append((value & 127) | 128); value >>= 7
    out.append(value)
    return bytes(out)


def read_varint(data, at, end):
    start, value = at, 0
    for shift in range(0, 70, 7):
        if at >= end:
            raise ValueError("Truncated varint")
        byte = data[at]; at += 1
        if shift == 63 and byte > 1:
            raise ValueError("Varint overflow")
        value |= (byte & 127) << shift
        if not byte & 128:
            if at-start > 1 and byte == 0:
                raise ValueError("Overlong varint")
            return value, at
    raise ValueError("Varint overflow")


def scalar(kind, value):
    if kind in ("float", "double"):
        if not math.isfinite(value):
            raise ValueError("Nonfinite number")
        return struct.pack("<f" if kind == "float" else "<d", value)
    if kind == "sint32":
        if not -(1 << 31) <= value < 1 << 31:
            raise ValueError("sint32 overflow")
        return varint((value << 1) ^ (value >> 31))
    maximum = LIMIT if kind == "uint64" else (1 << 32)-1
    if kind == "bool": maximum = 1
    if not isinstance(value, int) or not 0 <= value <= maximum:
        raise ValueError("Invalid integer")
    if kind in ENUMS and value not in ENUMS[kind].values():
        raise ValueError("Unknown enum")
    return varint(value)


def kind_of(field):
    kind = field["type"]
    return 5 if kind == "float" else 1 if kind == "double" else 2 if kind in ("bytes", "string") or kind in MESSAGES or field["repeated"] else 0


def encode(kind, message, depth=0):
    if depth > 12: raise ValueError("Nesting limit")
    fields = MESSAGES[kind]
    if message.keys() - {f["name"] for f in fields}: raise ValueError("Unknown field")
    if sum(f["oneof"] and f["name"] in message for f in fields) > 1: raise ValueError("Multiple oneof bodies")
    out = bytearray()
    for field in fields:
        name, typ = field["name"], field["type"]
        if name not in message: continue
        value = message[name]
        if field["repeated"] and typ not in MESSAGES:
            if value:
                payload = b"".join(scalar(typ, v) for v in value)
                out += varint(field["number"] << 3 | 2) + varint(len(payload)) + payload
            continue
        values = value if field["repeated"] else [value]
        for item in values:
            if typ not in MESSAGES and item in (0, False, b"", ""): continue
            if typ in MESSAGES: payload = encode(typ, item, depth+1)
            elif typ == "bytes": payload = bytes(item)
            elif typ == "string":
                payload = item.encode("utf-8", errors="strict")
                if len(payload) > 128 or "\0" in item: raise ValueError("Invalid reason")
            else: payload = scalar(typ, item)
            wire_kind = kind_of(field)
            out += varint(field["number"] << 3 | wire_kind)
            if wire_kind == 2: out += varint(len(payload))
            out += payload
    if len(out) > 8192: raise ValueError("Envelope size limit")
    return bytes(out)


def decode(kind, data, depth=0):
    if depth > 12 or not 0 <= len(data) <= 8192: raise ValueError("Size/nesting limit")
    result, at, previous = {}, 0, 0
    fields = {f["number"]: f for f in MESSAGES[kind]}
    while at < len(data):
        tag, at = read_varint(data, at, len(data)); number, wire_kind = tag >> 3, tag & 7
        f = fields.get(number)
        if f is None or number < previous or wire_kind != kind_of(f): raise ValueError("Unknown/reordered/mistyped field")
        name, typ = f["name"], f["type"]
        if name in result and (not f["repeated"] or typ not in MESSAGES): raise ValueError("Duplicate field")
        if f["oneof"] and any(x["oneof"] and x["name"] in result for x in fields.values()): raise ValueError("Multiple bodies")
        previous = number
        if wire_kind == 2:
            size, at = read_varint(data, at, len(data)); end = at+size
            if end > len(data): raise ValueError("Truncated field")
            payload = data[at:end]; at = end
            if typ in MESSAGES: value = decode(typ, payload, depth+1)
            elif typ == "bytes": value = payload
            elif typ == "string": value = payload.decode("utf-8", errors="strict")
            else:
                value, p = [], 0
                while p < len(payload):
                    v, p = read_varint(payload, p, len(payload)); value.append(v)
        elif wire_kind in (1, 5):
            n = 8 if wire_kind == 1 else 4
            if at+n > len(data): raise ValueError("Truncated float")
            value = struct.unpack("<d" if n == 8 else "<f", data[at:at+n])[0]; at += n
        else:
            value, at = read_varint(data, at, len(data))
            if typ == "sint32": value = (value >> 1) ^ -(value & 1)
        if f["repeated"] and typ in MESSAGES: result.setdefault(name, []).append(value)
        else: result[name] = value
    if encode(kind, result, depth) != data: raise ValueError("Noncanonical encoding")
    return result


def frame(message):
    payload = encode("Envelope", message)
    if not payload: raise ValueError("Empty envelope")
    return struct.pack(">I", len(payload))+payload


BODY_NAMES = [f["name"] for f in MESSAGES["Envelope"] if f["oneof"]]
CONTROL = {"hello", "hello_result", "match_setup", "command_result", "control_command", "clock_request", "clock_response", "clock_map", "heartbeat", "device_status", "protocol_error"}
DATA = {"hello", "hello_result", "racket_batch", "result_batch", "protocol_error"}


def body_of(envelope):
    names = [name for name in BODY_NAMES if name in envelope]
    if len(names) != 1: raise ValueError("One body required")
    return names[0], envelope[names[0]]


def validate_envelope(envelope, channel, role):
    name, body = body_of(envelope)
    if envelope.get("major", 0) != 0 or envelope.get("minor") != 4: raise ValueError("Unsupported version")
    if name not in (CONTROL if channel == "control" else DATA): raise ValueError("Wrong channel")
    if not envelope.get("sender_id") or not envelope.get("clock_id") or not envelope.get("message_seq"): raise ValueError("Missing source identity")
    for key in ("sender_session_id", "run_id"):
        if len(envelope.get(key, b"")) != 16: raise ValueError("Invalid session/run")
    if len(envelope.get("game_session_id", b"")) != (0 if name == "hello" else 16): raise ValueError("Invalid game ID")
    allowed = {"hello", "command_result", "clock_request", "clock_map", "heartbeat", "device_status", "racket_batch", "protocol_error"} if role == "pi" else {"hello_result", "match_setup", "control_command", "clock_response", "heartbeat", "result_batch", "protocol_error"}
    if name not in allowed: raise ValueError("Wrong sender role")
    return name, body
