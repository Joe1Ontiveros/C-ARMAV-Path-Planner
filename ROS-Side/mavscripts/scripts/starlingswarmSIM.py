#!/usr/bin/env python3

import rospy
from mavros_msgs.msg import State, PositionTarget
from mavros_msgs.srv import CommandBool, SetMode, CommandTOL
from geometry_msgs.msg import PoseStamped, Point
from nav_msgs.msg import Path
from std_msgs.msg import Header,String
from Swarm_msgs.msg import PathList
import math
import re
import rosnode

'''
patch must be applied to px4 autopilot as it has no sense of height/odom/navigation, look into other simulation methods (jmavsim etc.)
lack of dev/fix for px4 sim
'''



class MAVROSUAVControl:
    def __init__(self, uav_id):
        self.uav_id = uav_id
        self.uav_name = f"uav{uav_id}/mavros"
        print(f"STARTED of UAV of type --> {uav_id}")
        self.starting_pose = Point()
        self.current_pose = Point()
        # State
        self.current_state = State()
        rospy.Subscriber(f"{self.uav_name}/state", State, self.state_callback)
        
        rospy.Subscriber(f"{self.uav_name}/local_position/pose",PoseStamped,self.set_current_pose)



        rospy.loginfo(f"Awaiting proxy service for cmd arm and setmode of {self.uav_name}")
        
        # Services
        rospy.wait_for_service(f'{self.uav_name}/cmd/arming')
        rospy.wait_for_service(f'{self.uav_name}/set_mode')

        rospy.loginfo("setting serviceproxies..")
        self.arming_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/arming', CommandBool)
        self.set_mode_client = rospy.ServiceProxy(f'{self.uav_name}/set_mode', SetMode)
        self.takeoff_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/takeoff', CommandTOL)
        self.land_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/land', CommandTOL)
        
        # Publishers
        self.local_pos_pub = rospy.Publisher(f'{self.uav_name}/setpoint_position/local', PoseStamped, queue_size=10)
        self.local_raw_pub = rospy.Publisher(f'{self.uav_name}/setpoint_raw/local', PositionTarget, queue_size=10)
        
        self.rate = rospy.Rate(20)

        print(f'setup was completed for {self.uav_name}')
    

    def init_off(self):

        # voxl standard is position mode takeoff then offboard mode for VIO 
        print(f"initial script started for {self.uav_name}")
        # self.set_mode("POSITION")
        # self.arm()
        # rospy.loginfo("arming and taking off in position")
        # self.takeoff()

        # self.land()

        last_request = rospy.Time.now()
        while not rospy.is_shutdown():
            self.send_velocity_setpoint(0,-0.15,1.0)
            self.send_position_setpoint(0,-0.15,1.0)
            if rospy.Time.now() - last_request > rospy.Duration(12.0):  # Allow 10 seconds for takeoff
                rospy.loginfo("sending points complete")
                break
            self.rate.sleep()
            rospy.loginfo(f"sending setpoints to {self.uav_name}/GCS...")


        self.set_mode("AUTO.TAKEOFF")

        # Arm the vehicle
        while not rospy.is_shutdown():
            if not self.current_state.armed and (rospy.Time.now() - last_request > rospy.Duration(5.0)):
                if self.arming_client(True).success:
                    rospy.loginfo("Vehicle armed")
                last_request = rospy.Time.now()
            else:
                break
            self.rate.sleep()

        # Takeoff
        takeoff_start = rospy.Time.now()
        while not rospy.is_shutdown():
            self.takeoff()
            if rospy.Time.now() - takeoff_start > rospy.Duration(12.0):  # Allow 10 seconds for takeoff
                rospy.loginfo("Takeoff complete")
                break
            self.rate.sleep()
            rospy.loginfo("awaiting takeoff...")

        # Switch to OFFBOARD mode
        last_request = rospy.Time.now()
        while not rospy.is_shutdown():
            if self.current_state.mode != "OFFBOARD" and (rospy.Time.now() - last_request > rospy.Duration(5.0)):
                if self.set_mode_client(base_mode=0, custom_mode="OFFBOARD").mode_sent:
                    rospy.loginfo("OFFBOARD enabled")
                last_request = rospy.Time.now()
            else:
                break
            self.rate.sleep()


        # # Hover for 5 seconds
        # hover_start = rospy.Time.now()
        # while not rospy.is_shutdown():
        #     self.send_velocity_setpoint(0,-1.25,1.2)
        #     rospy.loginfo("hovering for 5 secs at 0-Y,-0.25-X,1.2-Z")
        #     if rospy.Time.now() - hover_start > rospy.Duration(5.0):
        #         rospy.loginfo("Hover complete")
        #         break
        #     self.rate.sleep()






        self.set_mode("AUTO.LAND")

        landing_start = rospy.Time.now()
        while not rospy.is_shutdown():
            self.land()
            if rospy.Time.now() - landing_start > rospy.Duration(10.0):  # Allow 10 seconds for landing
                rospy.loginfo("Landing complete")
                break
            self.rate.sleep()

        # Disarm
        while not rospy.is_shutdown():
            if self.current_state.armed and (rospy.Time.now() - last_request > rospy.Duration(5.0)):
                if self.arming_client(False).success:
                    rospy.loginfo("Vehicle disarmed")
                last_request = rospy.Time.now()
            else:
                break
            self.rate.sleep()

    def set_current_pose(self,msg:PoseStamped):
        if(msg.header.seq < 25):
            self.starting_pose = msg.pose.position # the pose is a point for easier vector math later
            rospy.loginfo("succesfully fetched the starting pose for the starling")
            rospy.loginfo(f"{self.uav_name} -> STARTING POSE: {msg.pose.position}")

        else:
            self.current_pose = msg.pose.position
            # rospy.loginfo(f"{self.uav_name} -> CURRENT POSE: {msg.pose.position}")
            self.rate.sleep()

    def state_callback(self, state):
        self.current_state = state

    def wait_for_connection(self):
        while not rospy.is_shutdown() and not self.current_state.connected:
            rospy.loginfo_throttle(1, f"Waiting for FCU connection... (UAV {self.uav_id})")
            self.rate.sleep()
        if(self.current_state.connected):
            rospy.loginfo(f"established connection to UAV {self.uav_id}")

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

    def takeoff(self): # USE DEFAULT 2.5M
        self.set_mode("AUTO.TAKEOFF")
        response = self.takeoff_client(altitude=self.starting_pose.z + 5.0,latitude=0, longitude=0, min_pitch=0, yaw=0)
        if response.success:
            rospy.loginfo(f"UAV {self.uav_id}: Takeoff command sent, target altitude: 2.5m")
            return True
        return False

    def land(self):
        response = self.land_client(altitude=0, latitude=0, longitude=0, min_pitch=0, yaw=0)
        if response.success:
            rospy.loginfo(f"UAV {self.uav_id}: Land command sent")
            return True
        return False

    def emergency_stop(self):
        self.set_mode("AUTO.LOITER") # loiter will cause it to stay in-place/stop
        self.land()
        self.disarm() # disarmed and falls to the ground!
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
        rospy.logwarn(f"sending vel setpoint to uav {self.uav_id}")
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

    def upload_trajectory(self, waypoints:Path):
        # perform pose safety checks
        starting_pose = Point()
        starting_pose.x = self.current_pose.x
        starting_pose.y = self.current_pose.y
        starting_pose.z = 0.55 # the start of the trajectory is the starting X & Y with a Z-Axis of ideal takeoff height

        waypoints.poses[0].pose.position = self.starting_pose
        end_pose = Point()
        end_pose.x = self.current_pose.x
        end_pose.y = self.current_pose.y
        end_pose.z = 0.25 # hover slightly above for land call
        waypoints.poses[len(waypoints.poses)-1].pose.position = end_pose

        self.path_exec = waypoints
        # we use the whoenig's trajectory creator here to get more points from the base-waypoints
        rospy.Publisher(f'{self.uav_name}/trajectory/path', Path, queue_size=10).publish(self.path_exec)
        rospy.loginfo(f"UAV {self.uav_id}: Trajectory uploaded")

    def follow_trajectory_1(self, msg, speed=1.0):
        # self.upload_trajectory(waypoints)
        # spam points befoer launch for Qground:


        for i in range(20):
            self.send_position_setpoint(0.0,0.0,1.0)

        self.set_mode("AUTO.TAKEOFF")
        rospy.loginfo(f"received launch message type : {msg}")
        rospy.logwarn(f"arming UAV: {self.uav_name}")
        self.rate.sleep()
        self.arm()

        self.rate.sleep()
        rospy.logwarn("taking off, ensure area clear")
        rospy.logwarn(f"take off success: {self.takeoff()}")
        self.rate.sleep()
 
        self.set_mode("OFFBOARD")


        for waypoint in self.path_exec.poses:
            distance = float('inf')
            while distance > 0.5 and not rospy.is_shutdown():
                current_pos = rospy.wait_for_message(f'{self.uav_name}/local_position/pose', PoseStamped)
                distance = math.sqrt(
                    (waypoint.pose.position.x - current_pos.pose.position.x)**2 +
                    (waypoint.pose.position.y - current_pos.pose.position.y)**2 +
                    (waypoint.pose.position.z - current_pos.pose.position.z)**2
                )
                tupled_waypoint = (waypoint.pose.position.x,waypoint.pose.position.y,waypoint.pose.position.z)
                self.send_position_setpoint(*tupled_waypoint)
                self.rate.sleep()

        rospy.loginfo(f"UAV {self.uav_id}: Trajectory completed")

    def follow_trajectory(self, msg, speed=1.0):
        # Arm the UAV and initiate takeoff
        for i in range(20):
            self.send_position_setpoint(0.0, 0.0, 1.0)

        # self.set_mode("AUTO.TAKEOFF")
        # rospy.loginfo(f"Received launch message type: {msg}")
        # rospy.logwarn(f"Arming UAV: {self.uav_name}")
        # self.rate.sleep()
        # self.arm()

        # self.rate.sleep()
        # rospy.logwarn("Taking off, ensure area clear")
        # rospy.logwarn(f"Take off success: {self.takeoff()}")
        # self.rate.sleep()

        # # Switch to OFFBOARD mode to follow the trajectory
        # self.set_mode("OFFBOARD")

        # # Following the Bezier trajectory
        # while not rospy.is_shutdown():
        #     # Monitor the current position
        #     current_pos = rospy.wait_for_message(f'{self.uav_name}/local_position/pose', PoseStamped)

        #     # Calculate position setpoint based on the Bezier trajectory
        #     # This might involve evaluating the Bezier curve at the current time

        #     # Send the position setpoint to the UAV
        #     bezier_point = self.evaluate_bezier_at_time(current_time)
        #     self.send_position_setpoint(*bezier_point)

        #     self.rate.sleep()

        # rospy.loginfo(f"UAV {self.uav_id}: Bezier Trajectory completed")


class MAVROSSwarmControl:
    def __init__(self):
        rospy.init_node('mavros_swarm_control', anonymous=True)
        self.uavs = self.detect_uavs()
        self.rate = rospy.Rate(20)
    
    def info(self):
        rospy.loginfo(f"Active swarm connections: {self.uavs.keys()} , total: {len({self.uavs.keys})}")

    def detect_uavs(self): # works and detects uavs in the swarm as intended
        
        uavs = {}
        topics = rosnode.get_node_names() # iterate by ros nodes
        print(topics)
        i=0
        for topic in topics:
            print(i)
            patternD = r"/uav\d+/mavros" # /mavros_1/state
            print(type(patternD))
            print(type(topic))
            print(f"topic is {topic}")
            match = re.search(patternD, topic)
            if match:
                rospy.loginfo(f"found a UAV with ID {i}")
                uav_id = i
                uavs[uav_id] = MAVROSUAVControl(uav_id)
                i += 1
                # loop = True
                print("UAV finder loop is continuing")
        rospy.loginfo(f"Detected {len(uavs)} UAVs in the swarm")
        return uavs
    
    def wait_for_connections(self):
        rospy.loginfo("awaiting swarm connections...")
        for uav in self.uavs.values():
            uav.wait_for_connection()
            uav.arm()
            uav.init_off()

    def arm_all(self):
        return all(uav.arm() for uav in self.uavs.values())

    def disarm_all(self):
        return all(uav.disarm() for uav in self.uavs.values())

    def takeoff_all(self, altitude):
        return all(uav.takeoff(altitude) for uav in self.uavs.values())

    def land_all(self):
        return all(uav.land() for uav in self.uavs.values())

    def emergency_stop_all(self,msg):
        for uav in self.uavs.values():
            uav.emergency_stop()

    def set_mode_all(self, mode):
        return all(uav.set_mode(mode) for uav in self.uavs.values())

    def upload_trajectories(self, trajectories:PathList):
        self.paths = trajectories
        # for path in trajectorie
        # input must be an array of paths() [see pathlist msg]
        if trajectories.length > len(self.uavs)+1: # +1 for cf1 base obj
            rospy.logerr("Number of trajectories does not match number of UAVs")
            return False

        for uav_id, trajectory in zip(self.uavs.keys(), self.paths.pathlist):

            # rospy.Publisher(f"/uav{uav_id}/path")
            rospy.loginfo(f"uploaded trajectory to uav {uav_id}")
            self.uavs[uav_id].upload_trajectory(trajectory)
        rospy.logwarn("trajectories were uploaded to MAVs")
        return True


    def follow_trajectories(self,msg, speed=1.0):
        # if not self.upload_trajectories():
        #     rospy.logwarn("trajectories not uploaded, retry!")
        #     return
        # self.set_mode_all("OFFBOARD")
        # rospy.loginfo(f"The list of paths is currently: {self.paths.pathlist}")
        # max_waypoints = max(len(traj) for traj in self.paths.pathlist)
        # for i in range(max_waypoints):
        #     while not rospy.is_shutdown():
        #         all_reached = True
        #         for uav_id, trajectory in zip(self.uavs.keys(), self.paths.pathlist):
        #             if i < len(trajectory):
        #                 waypoint = trajectory[i]
        #                 current_pos = rospy.wait_for_message(f'uav{uav_id}/mavros/local_position/pose', PoseStamped)
        #                 distance = math.sqrt(
        #                     (waypoint[0] - current_pos.pose.position.x)**2 +
        #                     (waypoint[1] - current_pos.pose.position.y)**2 +
        #                     (waypoint[2] - current_pos.pose.position.z)**2
        #                 )
        #                 if distance > 0.5:
        #                     all_reached = False
        #                     self.uavs[uav_id].send_position_setpoint(*waypoint)

        #         if all_reached:
        #             break
        #         self.rate.sleep()
        for uav_id in self.uavs.keys():
            # rospy.Publisher(f"/uav{uav_id}/path")
            rospy.loginfo(f"following trajectory for uav: {uav_id}")
            self.uavs[uav_id].follow_trajectory_1(msg)
        rospy.loginfo("All UAVs completed their trajectories")

    def HoloStatus(self,msg):
        rospy.loginfo(f"Received {msg.data} from hololens for swarm status")
        if(msg.data == "DEMO"):
            self.takeoff_all
            self.rate.sleep()
        # await 4-seconds
            elapse_time = rospy.Time.now()
            while(rospy.Time.now()-elapse_time<300):
                if(rospy.Time.now()-elapse_time > 300):
                    self.land_all()
                    break
                self.rate.sleep()
                rospy.logwarn("DEMO IS ACTIVE/MAV'S TAKEOFF")
            # else:
            self.rate.sleep()


if __name__ == "__main__":
    try:
        swarm = MAVROSSwarmControl()
        swarm.wait_for_connections()
        rospy.loginfo("Connected to UAV swarm and ready to execute commands")
        swarm.info()
        rospy.Subscriber("/swarm_status",String,swarm.HoloStatus,queue_size=1)
        rospy.Subscriber("/launch",String,swarm.follow_trajectories,queue_size=1)
        rospy.Subscriber("/path_all_starling",PathList,swarm.upload_trajectories,queue_size=1)

        rospy.Subscriber("/emergency",String,swarm.emergency_stop_all,queue_size=1)
        rospy.spin()
    except rospy.ROSInterruptException:
        pass