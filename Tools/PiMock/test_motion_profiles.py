"""User-run geometry/kinematics checks. No sockets, Unity or hardware are started."""
import math
import unittest

from motion_profiles import MOTIONS, RACKET_HEAD_OFFSET_M, motion_period, sample_motion


def rotate(q, v):
    # Independent matrix formulation to check geometric/velocity contracts.
    x,y,z,w=q
    rows=((1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)),
          (2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)),
          (2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)))
    return tuple(sum(a*b for a,b in zip(row,v)) for row in rows)


def cross(a, b):
    return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])


class MotionProfileTests(unittest.TestCase):
    def assertVectorClose(self, first, second, delta=1e-6):
        for a,b in zip(first,second): self.assertAlmostEqual(a,b,delta=delta)

    def test_cycle_covers_high_low_and_both_lateral_sides(self):
        samples=[sample_motion("cycle",i*.025,1) for i in range(math.ceil(motion_period("cycle")/.025))]
        self.assertGreater(max(s.position[1] for s in samples)-min(s.position[1] for s in samples),1.3)
        self.assertGreater(max(s.position[0] for s in samples)-min(s.position[0] for s in samples),1.1)
        self.assertTrue(any("Forehand" in s.label for s in samples))
        self.assertTrue(any("Backhand" in s.label for s in samples))
        self.assertTrue(any("Low" in s.label for s in samples))
        self.assertTrue(any("Overhead" in s.label for s in samples))
        shaft=[rotate(s.orientation,(0,1,0)) for s in samples]
        self.assertGreater(max(v[1] for v in shaft),.9)
        self.assertLess(min(v[1] for v in shaft),-.5)

    def test_all_profiles_keep_rigid_face_offset_unit_rotations_and_profile_bounds(self):
        for mode in MOTIONS:
            for right in (True,False):
                for slot in range(1,5):
                    for index in range(180):
                        s=sample_motion(mode,index*.137,slot,right,2.0)
                        self.assertTrue(all(math.isfinite(v) for group in (s.position,s.orientation,s.linear_velocity,s.angular_velocity) for v in group))
                        self.assertAlmostEqual(sum(v*v for v in s.orientation),1.0,delta=1e-10)
                        self.assertLessEqual(max(abs(v) for v in s.position),3)
                        self.assertLessEqual(sum(v*v for v in s.linear_velocity),10000)
                        self.assertLessEqual(sum(v*v for v in s.angular_velocity),10000)
                        shaft=rotate(s.orientation,(0,RACKET_HEAD_OFFSET_M,0))
                        self.assertVectorClose(tuple(p-g for p,g in zip(s.position,s.grip)),shaft)

    def test_left_hand_mirrors_geometry_and_axial_velocity_without_improper_rotation(self):
        for mode in MOTIONS:
            for t in (.23,1.4,2.7,4.2,8.3,13.7):
                right=sample_motion(mode,t,2,True);left=sample_motion(mode,t,2,False)
                self.assertVectorClose(left.position,(-right.position[0],right.position[1],right.position[2]))
                self.assertVectorClose(left.linear_velocity,(-right.linear_velocity[0],right.linear_velocity[1],right.linear_velocity[2]))
                self.assertVectorClose(left.angular_velocity,(right.angular_velocity[0],-right.angular_velocity[1],-right.angular_velocity[2]))
                for basis in ((0,1,0),(0,0,1)):
                    a,b=rotate(right.orientation,basis),rotate(left.orientation,basis)
                    self.assertVectorClose(b,(-a[0],a[1],a[2]))
                x,y,z=(rotate(left.orientation,v) for v in ((1,0,0),(0,1,0),(0,0,1)))
                self.assertAlmostEqual(sum(a*b for a,b in zip(cross(x,y),z)),1,delta=1e-10)

    def test_reported_velocities_match_time_derivatives_for_both_hands(self):
        epsilon=1e-5
        for mode in MOTIONS:
            for right in (True,False):
                for speed in (.25,1.0,2.0):
                    for t in (.13,.89,2.77,4.23,7.04,13.3):
                        before=sample_motion(mode,t-epsilon,3,right,speed)
                        now=sample_motion(mode,t,3,right,speed)
                        after=sample_motion(mode,t+epsilon,3,right,speed)
                        measured=tuple((b-a)/(2*epsilon) for a,b in zip(before.position,after.position))
                        self.assertVectorClose(measured,now.linear_velocity,delta=3e-5)
                        for basis in ((0,1,0),(0,0,1)):
                            a,b=rotate(before.orientation,basis),rotate(after.orientation,basis)
                            measured=tuple((y-x)/(2*epsilon) for x,y in zip(a,b))
                            self.assertVectorClose(measured,cross(now.angular_velocity,rotate(now.orientation,basis)),delta=3e-5)

    def test_loop_seam_is_continuous_and_speed_changes_tempo_only(self):
        for mode in MOTIONS:
            period=motion_period(mode)
            for t in (0.0,period-1e-6,period+1e-6):
                a=sample_motion(mode,t,1);b=sample_motion(mode,t+period,1)
                self.assertVectorClose(a.position,b.position)
                # q and -q represent the same orientation.
                self.assertAlmostEqual(abs(sum(x*y for x,y in zip(a.orientation,b.orientation))),1,delta=1e-10)
                self.assertVectorClose(a.linear_velocity,b.linear_velocity)
            a=sample_motion(mode,2.37,4);b=sample_motion(mode,2.37/1.5,4,speed=1.5)
            self.assertVectorClose(a.position,b.position)
            self.assertVectorClose(b.linear_velocity,tuple(v*1.5 for v in a.linear_velocity))
            self.assertVectorClose(b.angular_velocity,tuple(v*1.5 for v in a.angular_velocity))

    def test_invalid_motion_controls_are_rejected(self):
        for speed in (0,.24,2.01,float("nan"),float("inf")):
            with self.assertRaises(ValueError): sample_motion("cycle",1,1,speed=speed)
        with self.assertRaises(ValueError): sample_motion("unknown",1,1)
        with self.assertRaises(ValueError): sample_motion("cycle",1,0)


if __name__=="__main__": unittest.main()
