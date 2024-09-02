#!/usr/bin/env python3

import rospy
from mavros_msgs.msg import State, PositionTarget
from mavros_msgs.srv import CommandBool, SetMode, CommandTOL
from geometry_msgs.msg import PoseStamped, Point
from nav_msgs.msg import Path
from std_msgs.msg import Header
import math
import re

class MAVROSUAVControl:
    def __init__(self, uav_id):
        self.uav_id = uav_id
        self.uav_name = f"mavros_{uav_id}"
        
        # State
        self.current_state = State()
        rospy.Subscriber(f"{self.uav_name}/state", State, self.state_callback)
        
        # Services
        rospy.wait_for_service(f'{self.uav_name}/cmd/arming')
        rospy.wait_for_service(f'{self.uav_name}/set_mode')
        self.arming_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/arming', CommandBool)
        self.set_mode_client = rospy.ServiceProxy(f'{self.uav_name}/set_mode', SetMode)
        self.takeoff_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/takeoff', CommandTOL)
        self.land_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/land', CommandTOL)
        
        # Publishers
        self.local_pos_pub = rospy.Publisher(f'{self.uav_name}/setpoint_position/local', PoseStamped, queue_size=10)
        self.local_raw_pub = rospy.Publisher(f'{self.uav_name}/setpoint_raw/local', PositionTarget, queue_size=10)
        
        self.rate = rospy.Rate(20)
    
    def state_callback(self, state):
        self.current_state = state
    
    def wait_for_connection(self):
        while not rospy.is_shutdown() and not self.current_state.connected:
            rospy.loginfo_throttle(1, f"Waiting for FCU connection... (UAV {self.uav_id})")
            self.rate.sleep()
    
    def set_mode(self, mode):
        if self.current_state.mode != mode:
            if self.set_mode_client(custom_mode=mode).mode_sent:
                rospy.loginfo(f"UAV {self.uav_id}: Mode changed to: {mode}")
                return True
        return False
    
    def arm(self):
        if not self.current_state.armed:
            if self.arming_client(True).success:
                rospy.loginfo(f"UAV {self.uav_id}: Vehicle armed")
                return True
        return False
    
    def disarm(self):
        if self.current_state.armed:
            if self.arming_client(False).success:
                rospy.loginfo(f"UAV {self.uav_id}: Vehicle disarmed")
                return True
        return False
    
    def takeoff(self, altitude):
        response = self.takeoff_client(altitude=altitude, latitude=0, longitude=0, min_pitch=0, yaw=0)
        if response.success:
            rospy.loginfo(f"UAV {self.uav_id}: Takeoff command sent, target altitude: {altitude}m")
            return True
        return False
    
    def land(self):
        response = self.land_client(altitude=0, latitude=0, longitude=0, min_pitch=0, yaw=0)
        if response.success:
            rospy.loginfo(f"UAV {self.uav_id}: Land command sent")
            return True
        return False
    
    def emergency_stop(self):
        self.set_mode("AUTO.LOITER")
        self.disarm()
        rospy.loginfo(f"UAV {self.uav_id}: Emergency stop initiated")
    
    def send_position_setpoint(self, x, y, z):
        pose = PoseStamped()
        pose.header = Header()
        pose.header.stamp = rospy.Time.now()
        pose.pose.position.x = x
        pose.pose.position.y = y
        pose.pose.position.z = z
        self.local_pos_pub.publish(pose)
    
    def send_velocity_setpoint(self, vx, vy, vz, yaw_rate=0.0):
        raw_setpoint = PositionTarget()
        raw_setpoint.header = Header()
        raw_setpoint.header.stamp = rospy.Time.now()
        raw_setpoint.coordinate_frame = PositionTarget.FRAME_BODY_NED
        raw_setpoint.type_mask = (PositionTarget.IGNORE_PX |
                                  PositionTarget.IGNORE_PY |
                                  PositionTarget.IGNORE_PZ |
                                  PositionTarget.IGNORE_AFX |
                                  PositionTarget.IGNORE_AFY |
                                  PositionTarget.IGNORE_AFZ |
                                  PositionTarget.IGNORE_YAW)
        raw_setpoint.velocity.x = vx
        raw_setpoint.velocity.y = vy
        raw_setpoint.velocity.z = vz
        raw_setpoint.yaw_rate = yaw_rate
        self.local_raw_pub.publish(raw_setpoint)
    
    def upload_trajectory(self, waypoints):
        path = Path()
        path.header = Header()
        path.header.stamp = rospy.Time.now()
        path.header.frame_id = "map"
        
        for waypoint in waypoints:
            pose = PoseStamped()
            pose.pose.position = Point(*waypoint)
            path.poses.append(pose)
        
        rospy.Publisher(f'{self.uav_name}/trajectory/generated', Path, queue_size=10).publish(path)
        rospy.loginfo(f"UAV {self.uav_id}: Trajectory uploaded")
    
    def follow_trajectory(self, waypoints, speed=1.0):
        self.upload_trajectory(waypoints)
        self.set_mode("AUTO.OFFBOARD")
        
        for waypoint in waypoints:
            distance = float('inf')
            while distance > 0.5 and not rospy.is_shutdown():
                current_pos = rospy.wait_for_message(f'{self.uav_name}/local_position/pose', PoseStamped)
                distance = math.sqrt(
                    (waypoint[0] - current_pos.pose.position.x)**2 +
                    (waypoint[1] - current_pos.pose.position.y)**2 +
                    (waypoint[2] - current_pos.pose.position.z)**2
                )
                self.send_position_setpoint(*waypoint)
                self.rate.sleep()
        
        rospy.loginfo(f"UAV {self.uav_id}: Trajectory completed")

class MAVROSSwarmControl:
    def __init__(self):
        rospy.init_node('mavros_swarm_control', anonymous=True)
        self.uavs = self.detect_uavs()
        self.rate = rospy.Rate(20)
    
    def detect_uavs(self):
        uavs = {}
        topics = rospy.get_published_topics()
        for topic, _ in topics:
            match = re.match(r'/mavros_(\d+)/state', topic)
            if match:
                uav_id = int(match.group(1))
                uavs[uav_id] = MAVROSUAVControl(uav_id)
        rospy.loginfo(f"Detected {len(uavs)} UAVs in the swarm")
        return uavs
    
    def wait_for_connections(self):
        for uav in self.uavs.values():
            uav.wait_for_connection()
    
    def arm_all(self):
        return all(uav.arm() for uav in self.uavs.values())
    
    def disarm_all(self):
        return all(uav.disarm() for uav in self.uavs.values())
    
    def takeoff_all(self, altitude):
        return all(uav.takeoff(altitude) for uav in self.uavs.values())
    
    def land_all(self):
        return all(uav.land() for uav in self.uavs.values())
    
    def emergency_stop_all(self):
        for uav in self.uavs.values():
            uav.emergency_stop()
    
    def set_mode_all(self, mode):
        return all(uav.set_mode(mode) for uav in self.uavs.values())
    
    def upload_trajectories(self, trajectories):
        if len(trajectories) != len(self.uavs):
            rospy.logerr("Number of trajectories does not match number of UAVs")
            return False
        
        for uav_id, trajectory in zip(self.uavs.keys(), trajectories):
            self.uavs[uav_id].upload_trajectory(trajectory)
        return True
    
    def follow_trajectories(self, trajectories, speed=1.0):
        if not self.upload_trajectories(trajectories):
            return
        
        self.set_mode_all("AUTO.MISSION")
        
        max_waypoints = max(len(traj) for traj in trajectories)
        for i in range(max_waypoints):
            while not rospy.is_shutdown():
                all_reached = True
                for uav_id, trajectory in zip(self.uavs.keys(), trajectories):
                    if i < len(trajectory):
                        waypoint = trajectory[i]
                        current_pos = rospy.wait_for_message(f'mavros_{uav_id}/local_position/pose', PoseStamped)
                        distance = math.sqrt(
                            (waypoint[0] - current_pos.pose.position.x)**2 +
                            (waypoint[1] - current_pos.pose.position.y)**2 +
                            (waypoint[2] - current_pos.pose.position.z)**2
                        )
                        if distance > 0.5:
                            all_reached = False
                            self.uavs[uav_id].send_position_setpoint(*waypoint)
                
                if all_reached:
                    break
                self.rate.sleep()
        
        rospy.loginfo("All UAVs completed their trajectories")



if __name__ == "__main__":
    try:
        swarm = MAVROSSwarmControl()
        swarm.wait_for_connections()
        
        # Example usage
        if swarm.set_mode_all("OFFBOARD") and swarm.arm_all():
            swarm.takeoff_all(2.0)
            rospy.sleep(5)
            
            # Define trajectories for each UAV
            radius = 1.0
            num_waypoints = 4
            trajectories = []
            
            for uav_id in range(0,len(swarm.uavs)):
                trajectory = []
                for i in range(num_waypoints):  # this test trajectory is a 1meter circle
                    angle = 2 * math.pi * i / num_waypoints
                    x = radius * math.cos(angle)
                    y = radius * math.sin(angle)
                    z = 1.4  # fixed alt 
                    waypoint = (x, y, z)
                    trajectory.append(waypoint)
                trajectories.append(trajectory)
            
            swarm.follow_trajectories(trajectories)
            rospy.loginfo("completed MAV swarm demo, landing and disarming at current positions")
            swarm.land_all()
            swarm.disarm_all()
            rospy.loginfo("Finished landing, ending program")
    except rospy.ROSInterruptException:
        pass