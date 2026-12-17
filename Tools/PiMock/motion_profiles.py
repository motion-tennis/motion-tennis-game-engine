"""Deterministic synthetic racket demonstrations in the protocol's RH hip frame.

Editable GRIP targets plus unit quaternions produce the string-bed centre. This is
mock source data, never a ball/contact decision or a prediction of real hardware.
"""
from dataclasses import dataclass
import math

RACKET_HEAD_OFFSET_M = .43
PLAYER_PHASE_SECONDS = 2.1


def _mul(a, b):
    x,y,z,w = a; u,v,s,t = b
    return (w*u+x*t+y*s-z*v, w*v-x*s+y*t+z*u,
            w*s+x*v-y*u+z*t, w*t-x*u-y*v-z*s)


def _cross(a, b):
    return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])


def _rotate(q, v):
    t = tuple(2*x for x in _cross(q[:3],v))
    c = _cross(q[:3],t)
    return tuple(v[i]+q[3]*t[i]+c[i] for i in range(3))


def _unit(q):
    length = math.sqrt(sum(x*x for x in q))
    return tuple(x/length for x in q)


def _euler(pitch, yaw, roll):
    # RH active rotation: q = qYawY * qPitchX * qRollZ (intrinsic Y/X/Z order).
    p,y,r = (math.radians(a)*.5 for a in (pitch,yaw,roll))
    return _unit(_mul(_mul((0,math.sin(y),0,math.cos(y)),
                          (math.sin(p),0,0,math.cos(p))),
                      (0,0,math.sin(r),math.cos(r))))


@dataclass(frozen=True)
class _Key:
    seconds: float                 # transition duration from this key to the next
    grip: tuple                    # metres relative to neutral hips
    orientation: tuple             # x/y/z/w; +Y shaft, +Z racket-face normal
    label: str


def _key(seconds, grip, angles, label):
    return _Key(seconds,grip,_euler(*angles),label)


_READY_GRIP = (.43,.22,-.16)
_READY_ANGLES = (-25,0,-15)


def _ready(seconds):
    return _key(seconds,_READY_GRIP,_READY_ANGLES,"Ready")


# Right-handed examples. Left-handed data uses a proper mirrored rotation below;
# Unity's world and mesh scales are never mirrored. Duplicate keys create holds.
_FOREHAND = (
    _ready(.9),
    _key(.35,(.52,.26,.04),(5,-30,-70),"Forehand wind-up"),
    _key(.75,(.52,.26,.04),(5,-30,-70),"Forehand swing"),
    _key(.7,(.36,.24,-.32),(-10,40,-80),"Forehand follow-through"),
    _key(.45,(-.04,.42,-.22),(-20,110,-95),"Forehand hold"),
    _key(.95,(-.04,.42,-.22),(-20,110,-95),"Return to ready"),
    _ready(.6),
)
_BACKHAND = (
    _ready(.9),
    _key(.35,(-.06,.30,-.10),(5,35,75),"Backhand wind-up"),
    _key(.75,(-.06,.30,-.10),(5,35,75),"Backhand swing"),
    _key(.7,(.13,.25,-.32),(-12,-25,85),"Backhand follow-through"),
    _key(.45,(.47,.42,-.22),(-20,-105,100),"Backhand hold"),
    _key(.95,(.47,.42,-.22),(-20,-105,100),"Return to ready"),
    _ready(.6),
)
_LOW = (
    _ready(.9),
    _key(.35,(.42,.02,-.10),(-115,0,-15),"Low preparation"),
    _key(.8,(.42,.02,-.10),(-115,0,-15),"Low sweep"),
    _key(.65,(.22,-.02,-.31),(-130,25,10),"Low follow-through"),
    _key(.4,(.02,.12,-.28),(-100,55,20),"Low hold"),
    _key(1.0,(.02,.12,-.28),(-100,55,20),"Return to ready"),
    _ready(.6),
)
_OVERHEAD = (
    _ready(1.0),
    _key(.65,(.37,.70,.04),(30,0,-10),"Overhead reach"),
    _key(.45,(.34,.84,-.03),(12,10,-10),"Overhead hold"),
    _key(.85,(.34,.84,-.03),(12,10,-10),"Overhead swing"),
    _key(.65,(.31,.60,-.28),(-95,8,-8),"Overhead follow-through"),
    _key(.4,(.29,.34,-.32),(-110,15,-25),"Overhead recovery"),
    _key(1.0,(.29,.34,-.32),(-110,15,-25),"Return to ready"),
    _ready(.7),
)
_PROFILES = {"forehand":_FOREHAND,"backhand":_BACKHAND,"low":_LOW,"overhead":_OVERHEAD}
_PROFILES["cycle"] = _FOREHAND+_BACKHAND+_LOW+_OVERHEAD
_PERIODS = {name:sum(key.seconds for key in keys) for name,keys in _PROFILES.items()}
_PERIODS["sway"] = 2*math.pi/.6
MOTIONS = ("cycle","forehand","backhand","low","overhead","sway")


@dataclass(frozen=True)
class MotionSample:
    position: tuple               # string-bed centre, not grip
    orientation: tuple
    linear_velocity: tuple        # string-bed centre, m/s in the body frame
    angular_velocity: tuple       # rad/s in the body frame
    grip: tuple
    label: str


def motion_period(mode):
    return _PERIODS[mode]


def _interpolate(first, second, progress, duration):
    u = max(0.0,min(1.0,progress))
    # Quintic easing: zero velocity AND acceleration at every hold/loop seam.
    weight = u*u*u*(10+u*(-15+6*u))
    rate = 30*u*u*(1-u)*(1-u)/duration
    grip = tuple(a+(b-a)*weight for a,b in zip(first.grip,second.grip))
    velocity = tuple((b-a)*rate for a,b in zip(first.grip,second.grip))
    q0,q1 = first.orientation,second.orientation
    if sum(a*b for a,b in zip(q0,q1))<0: q1=tuple(-v for v in q1)
    delta = _unit(_mul(q1,(-q0[0],-q0[1],-q0[2],q0[3])))
    length = math.sqrt(sum(v*v for v in delta[:3]))
    if length<1e-12: return grip,q0,velocity,(0.0,0.0,0.0)
    angle = 2*math.atan2(length,max(0.0,delta[3]))
    axis = tuple(v/length for v in delta[:3])
    sine = math.sin(angle*weight*.5)
    rotation = (*tuple(v*sine for v in axis),math.cos(angle*weight*.5))
    return grip,_unit(_mul(rotation,q0)),velocity,tuple(v*angle*rate for v in axis)


def sample_motion(mode, seconds, slot, right_hand=True, speed=1.0):
    if mode not in MOTIONS: raise ValueError(f"Unknown motion profile: {mode}")
    if slot not in range(1,5): raise ValueError("Motion slot must be 1..4")
    if not math.isfinite(seconds) or not math.isfinite(speed) or not .25<=speed<=2:
        raise ValueError("Motion time must be finite and speed must be 0.25..2.0")
    phase = seconds*speed+(slot-1)*PLAYER_PHASE_SECONDS
    if mode=="sway":
        # Legacy small upright example, still available as an explicit option.
        position = (.48+.08*math.sin(phase*1.8+slot),.60+.05*math.sin(phase*1.2+slot),-.24+.05*math.cos(phase*1.8+slot))
        velocity = (.144*speed*math.cos(phase*1.8+slot),.06*speed*math.cos(phase*1.2+slot),-.09*speed*math.sin(phase*1.8+slot))
        grip = (position[0],position[1]-RACKET_HEAD_OFFSET_M,position[2])
        orientation,omega,label = (0.0,0.0,0.0,1.0),(0.0,0.0,0.0),"Small upright sway"
    else:
        keys = _PROFILES[mode]; phase %= _PERIODS[mode]
        for i,key in enumerate(keys):
            if phase<key.seconds or i==len(keys)-1:
                grip,orientation,grip_velocity,omega = _interpolate(key,keys[(i+1)%len(keys)],phase/key.seconds,key.seconds)
                label=key.label;break
            phase-=key.seconds
        omega = tuple(v*speed for v in omega)
        offset = _rotate(orientation,(0.0,RACKET_HEAD_OFFSET_M,0.0))
        position = tuple(g+o for g,o in zip(grip,offset))
        rotation_velocity = _cross(omega,offset)
        velocity = tuple(v*speed+r for v,r in zip(grip_velocity,rotation_velocity))
    if not right_hand:
        # M R M for M=diag(-1,1,1). Axial velocity uses det(M)*M.
        # This preserves a proper quaternion and mirrors shaft/normal trajectories.
        position=(-position[0],position[1],position[2]);grip=(-grip[0],grip[1],grip[2])
        orientation=(orientation[0],-orientation[1],-orientation[2],orientation[3])
        velocity=(-velocity[0],velocity[1],velocity[2]);omega=(omega[0],-omega[1],-omega[2])
    return MotionSample(position,orientation,velocity,omega,grip,label)
