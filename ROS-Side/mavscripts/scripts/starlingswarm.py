#!/usr/bin/env python3

import rospy
from mavros_msgs.msg import State, PositionTarget, Trajectory
from mavros_msgs.srv import CommandBool, SetMode, CommandTOL
from geometry_msgs.msg import PoseStamped, Point, Pose, Quaternion
from nav_msgs.msg import Path
from std_msgs.msg import Header, String
from Swarm_msgs.msg import PathList
import numpy as np
import rosnode
from rdp import rdp
import re
# Safety bounds
MAX_HEIGHT = 1.25
TAKEOFF_HEIGHT = 0.25
LAND_HEIGHT = 0.095
APRILTAG_RELOCATE = True

class CoordinateTF:
    def __init__(self) -> None: 
        # self.transform_matrix = None
        pass
    
    def rdp_convert(self, paths: Path) -> Path:
        points = np.array([[pose.pose.position.x, pose.pose.position.y, pose.pose.position.z] for pose in paths.poses])
        epsilon = (len(points) / (3 * 5)) * 2  # Simplify to 5 points
        points_after_rdp = rdp(points, epsilon)
        simplified_path = Path()
        simplified_path.header = paths.header
        simplified_path.poses = [PoseStamped(pose=Pose(position=Point(*point))) for point in points_after_rdp]
        return simplified_path
    def transform_pose(self, pose):
        input_pose = pose.pose if isinstance(pose, PoseStamped) else pose
        transformed = PoseStamped() if isinstance(pose, PoseStamped) else Pose()
        transformed.header = pose.header if isinstance(pose, PoseStamped) else None
        transformed.position = self.holo_to_mav(input_pose.position)
        transformed.orientation = input_pose.orientation
        return transformed

    def transform_path(self, path):
        transformed_path = type(path)()
        transformed_path.header = path.header
        transformed_path.poses = [self.transform_pose(pose) for pose in path.poses]
        return transformed_path

class MAVROSUAVControl:
    def __init__(self, uav_id):
        self.uav_id = uav_id
        self.uav_name = f"mavros_{uav_id}"
        self.rate = rospy.Rate(30)
        self.coord_tf = CoordinateTF()
        self.starting_pose = Point()
        self.current_pose = Point()
        self.current_state = State()
        self.all_positions = Path()
        self.path_exec = Path()
        self.executable = True
        self.setup_ros()

    def setup_ros(self):
        rospy.Subscriber(f"{self.uav_name}/state", State, self.state_callback)
        rospy.Subscriber(f"{self.uav_name}/local_position/pose", PoseStamped, self.set_current_pose)
        rospy.wait_for_service(f'{self.uav_name}/cmd/arming')
        rospy.wait_for_service(f'{self.uav_name}/set_mode')
        self.arming_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/arming', CommandBool)
        self.set_mode_client = rospy.ServiceProxy(f'{self.uav_name}/set_mode', SetMode)
        self.takeoff_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/takeoff', CommandTOL)
        self.land_client = rospy.ServiceProxy(f'{self.uav_name}/cmd/land', CommandTOL)
        self.local_pos_pub = rospy.Publisher(f'{self.uav_name}/setpoint_position/local', PoseStamped, queue_size=10)
        self.local_raw_pub = rospy.Publisher(f'{self.uav_name}/setpoint_raw/local', PositionTarget, queue_size=10)
        self.all_poses = rospy.Publisher(f'{self.uav_name}/all_positions/local', Path, queue_size=10)

    def set_current_pose(self, msg: PoseStamped):
        if msg.header.seq < 25:
            self.starting_pose = msg.pose.position
        else:
            self.current_pose = msg.pose.position
            self.all_positions.poses.append(msg)
            self.all_positions.header = msg.header
            self.all_positions.header.stamp = rospy.Time.now()
            self.all_poses.publish(self.all_positions)
            self.rate.sleep()

    def state_callback(self, state):
        self.current_state = state

    def wait_for_connection(self):
        while not rospy.is_shutdown() and not self.current_state.connected:
            rospy.loginfo_throttle(1, f"Waiting for FCU connection... (UAV {self.uav_id})")
            self.rate.sleep()
        if self.current_state.connected:
            rospy.loginfo(f"Established connection to UAV {self.uav_id}")
            for _ in range(200):
                self.send_position_setpoint(0.0, 0.0, 0.35, 0)
                self.set_mode("OFFBOARD")

    def set_mode(self, mode):
        if self.current_state.mode != mode:
            if self.set_mode_client(custom_mode=mode).mode_sent:
                rospy.loginfo(f"UAV {self.uav_id}: Mode changed to: {mode}")
                return True
        return False

    def ret(self):
        while not self.set_mode("AUTO.RTL"):
            rospy.loginfo("Setting current mode to return to origin...")
        self.disarm()

    def arm(self):
        return self.arming_client(True).success if not self.current_state.armed else False

    def disarm(self):
        return self.arming_client(False).success if self.current_state.armed else False

    def takeoff(self):
        if self.executable:
            self.set_mode("AUTO.TAKEOFF")
            response = self.takeoff_client(altitude=1.0, latitude=0, longitude=0, min_pitch=0, yaw=0)
            return response.success

    def land(self):
        response = self.land_client(altitude=0, latitude=0, longitude=0, min_pitch=0, yaw=0)
        return response.success

    def emergency_stop(self):
        self.set_mode("AUTO.LOITER")
        self.disarm()  # Immediately disarm the motors for failsafe
        rospy.logerr(f"UAV {self.uav_id}: Emergency stop initiated - Motors shut off")

    def send_position_setpoint(self, x, y, z, i=0):
        if self.executable:
            pose = PoseStamped()
            pose.header = Header(seq=i + 1, frame_id="map", stamp=rospy.Time.now() + rospy.Duration(1))
            pose.pose.position.x = x
            pose.pose.position.y = y
            pose.pose.position.z = z
            if (APRILTAG_RELOCATE):
                rospy.loginfo('APRIL RELOCATE IS TRUE, USING SET_POSITION_TARGET_LOCAL_NED MESSAGE FOR POSE')
                self.send_position_target(pose)
            else:
                self.local_pos_pub.publish(pose)
        else:
            rospy.logwarn("UAV is not executable, cannot send position setpoint")

    def send_velocity_setpoint(self, vx, vy, vz, yaw_rate=0.0):
        if self.executable:
            raw_setpoint = PositionTarget()
            raw_setpoint.header = Header(stamp=rospy.Time.now())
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
        else:
            rospy.logwarn("UAV is not executable, cannot send velocity setpoint")

    def send_position_target(self,posed:PoseStamped):
        if self.executable:
            publ = rospy.Publisher(f"/{self.uav_name}/setpoint_raw/local",PositionTarget,queue_size=10)
            local_rate = rospy.Rate(10)
            pose_msg = PositionTarget()
            # Ensure pose is within a scalar of 1mx1mx1m around origin (0,0,0)
            # scaalar is the 2.0 
            max_distance = 2.0
            distance = np.linalg.norm([posed.pose.position.x, posed.pose.position.y, posed.pose.position.z])
            if distance > max_distance:
                scale = max_distance / distance
                pose_msg.position.x = posed.pose.position.x * scale
                pose_msg.position.y = posed.pose.position.y * scale
                pose_msg.position.z = posed.pose.position.z * scale
            else:
                pose_msg.position.x = posed.pose.position.x
                pose_msg.position.y = posed.pose.position.y
                pose_msg.position.z = posed.pose.position.z
            pose_msg.coordinate_frame = 1 # 1 is the coodinate frame for the april tag origin on the voxl2 native system 
            # the positions are relaitev eo the vehiclse EKF Origin in the NED FRAME ^. velocity and accel are in the NED frame too.
            # the type mask below is set to only control the position in this message (NO VELOCITY/ACCELERATION)
            pose_msg.type_mask = PositionTarget.IGNORE_VX | PositionTarget.IGNORE_VY | PositionTarget.IGNORE_VZ | \
            PositionTarget.IGNORE_AFX | PositionTarget.IGNORE_AFY | PositionTarget.IGNORE_AFZ | \
            PositionTarget.IGNORE_YAW | PositionTarget.IGNORE_YAW_RATE 
        
            rospy.logwarn(f"Published the given pose [{posed.pose.position.x},{posed.pose.position.y},{posed.pose.position.z}] to the NED/APRILTAG FRAME manually")
            publ.publish(pose_msg)
        else:
            rospy.logwarn("UAV is not executable, cannot send position target setpoint")
    '''
    
    we can use this function for more complicated paths
    '''
    def chunked_trajectory(self, path: Path, chunk_size=5):
        # we split the path into chunks to meet the requirements of the MAVROS Trajectory message
        # maxsize of the trajectory is 5 points, so we chunk the path into 5 points each
        chunks = []
        for i in range(0, len(path.poses), chunk_size):
            chunk = Path()
            chunk.header = path.header
            chunk.poses = path.poses[i:i + chunk_size]
            chunks.append(chunk)
        # compile and upload 
        trajectory_msg = Trajectory()
        trajectory_msg.header = path.header
        trajectory_msg.header.stamp = rospy.Time.now()
        for i, pose_stamped in enumerate(path.poses):
            position_target = PositionTarget()
            position_target.coordinate_frame = PositionTarget.FRAME_LOCAL_NED
            position_target.type_mask = PositionTarget.IGNORE_YAW_RATE + PositionTarget.IGNORE_AFZ + PositionTarget.IGNORE_AFX + PositionTarget.IGNORE_AFY + \
                                        PositionTarget.IGNORE_VX + PositionTarget.IGNORE_VY + PositionTarget.IGNORE_VZ # mask allows us to ignore velocity and acceleration in the trajectory
            position_target.header.seq = i + 1
            position_target.header.frame_id = 'map'
            position_target.header.stamp = rospy.Time.now()
            position_target.position.x = pose_stamped.pose.position.x
            position_target.position.y = pose_stamped.pose.position.y
            position_target.position.z = pose_stamped.pose.position.z
            if i < 5:
                trajectory_msg.__setattr__(f'point_{i+1}', position_target)
            else:
                rospy.logwarn(f"Skipping point {i+1} as it exceeds the maximum of 5 points in the trajectory message")
        trajectory_msg.point_valid = [True] * min(5, len(path.poses))
        trajectory_msg.type = 0  # Assuming type 0 is the desired type for the trajectory
        return trajectory_msg
    
    def upload_trajectory(self, waypoints: Path):
        # self.transformed_path = self.coord_tf.transform_path(waypoints)
        self.path_exec = waypoints
        rospy.loginfo("Inverting X,Y, Coordinate (TF EAST Comp. )...")
        # brutefroce, must fix before:
        for pose in self.path_exec.poses:
           # pose.pose.position.x = -pose.pose.position.x
            pose.pose.position.y = -pose.pose.position.y
        rospy.loginfo("completed coordinate inversion")
        trajectory_pub = rospy.Publisher(f'{self.uav_name}/trajectory/path', Path, queue_size=10)
        trajectory_pub.publish(self.path_exec)
        rospy.loginfo(f"UAV {self.uav_name}: Trajectory uploaded with capped Z waypoints.")

    def follow_trajectory(self, speed=1.0):
        for _ in range(25):
            self.send_position_setpoint(0, 0, 0.25)
            # rospy.sleep(rospy.Duration(4))
            self.rate.sleep()

        self.set_mode("OFFBOARD")
        duration = 2.0
        for i, pose in enumerate(self.path_exec.poses):
            x, y, z = pose.pose.position.x, pose.pose.position.y, pose.pose.position.z
            seqid = 0
            pose_last_time = rospy.Time.now()
            while not rospy.is_shutdown():
                self.send_position_setpoint(x, y, z, seqid)
                rospy.sleep(rospy.Duration(2))
                if rospy.Time.now() - pose_last_time > rospy.Duration(duration + 1.0):
                    seqid += 1
                    break
                self.rate.sleep()
            rospy.sleep(2.5)
        rospy.logwarn(f'path execution loop ending for {self.uav_name}')
        rospy.sleep(rospy.Duration(4))
    
        self.ret()

class MAVROSSwarmControl:
    def __init__(self, tfx: CoordinateTF):
        rospy.init_node('mavros_swarm_control', anonymous=True)
        self.uavs = self.detect_uavs()
        self.rate = rospy.Rate(20)
        self.tfconv = tfx
    def info(self):
        rospy.loginfo(f"Active swarm connections: {self.uavs.keys()} , total: {len(self.uavs.keys())}")
    def detect_uavs(self):
        uavs = {}
        topics = rosnode.get_node_names()
        for topic in topics:
            match = re.search(r"/mavros_\d+", topic)
            if match:
                uav_id = topic.split('_')[-1]
                uavs[uav_id] = MAVROSUAVControl(uav_id)
        rospy.loginfo(f"Detected {len(uavs)} UAVs in the swarm")
        return uavs
    def wait_for_connections(self):
        for uav in self.uavs.values():
            uav.wait_for_connection()
            uav.ret()
        # self.origin_test()
        rospy.sleep(rospy.Duration(4))

    def arm_all(self):
        return all(uav.arm() for uav in self.uavs.values())

    def disarm_all(self):
        return all(uav.disarm() for uav in self.uavs.values())

    def takeoff_all(self, altitude):
        return all(uav.takeoff(altitude) for uav in self.uavs.values())

    def land_all(self):
        return all(uav.land() for uav in self.uavs.values())

    def emergency_stop_all(self, msg):
        for uav in self.uavs.values():
            uav.emergency_stop()

    def set_mode_all(self, mode):
        return all(uav.set_mode(mode) for uav in self.uavs.values())

    def upload_mavros_trajectories(self, trajectories: PathList):
        if len(trajectories.pathlist) > len(self.uavs):
            rospy.logerr("Number of trajectories does not match number of UAVs")
            return False
        for uav_id, trajectory in zip(self.uavs.keys(), trajectories.pathlist):
            path_to_upload = self.MAVROS_trajectory_gen(trajectory)
            self.uavs[uav_id].upload_trajectory(path_to_upload)
        rospy.logwarn("MAVROS trajectories were uploaded to MAVs")
        return True

    def upload_direct_trajectories(self, trajectories: PathList):
        rospy.loginfo(f"paths are 00 --> {trajectories}")
        # if len(trajectories.pathlist) > len(self.uavs):
        #     rospy.logerr("Number of trajectories does not match number of UAVs")
        #     return False
        for uav_id, trajectory in zip(self.uavs.keys(), trajectories.pathlist):
            #   for pose in trajectory.poses:
            #     pose.pose.position.z = -pose.pose.position.z  # Invert the Z-axis
        
            self.uavs[uav_id].upload_trajectory(trajectory)
            trajectory_pub = rospy.Publisher(f'/trajectory_{uav_id}', Path, queue_size=10)
            trajectory_pub.publish(trajectory)
        rospy.logwarn("Direct trajectories were uploaded to MAVs")
        return True

    def origin_test(self):
        rospy.logwarn("Starting SQUARE LOCAL TEST...")
        self.remote_traj_test()

    def follow_trajectories(self, speed=1.0):
        for uav_id in self.uavs.keys():
            self.uavs[uav_id].follow_trajectory(speed)
        rospy.sleep(rospy.Duration(12))
        rospy.loginfo("All UAVs completed their trajectories")

    def HoloStatus(self, msg):
        rospy.loginfo(f"Received {msg.data} from hololens for swarm status")
        if msg.data == "DEMO":
            self.takeoff_all()
            self.rate.sleep()
            elapse_time = rospy.Time.now()
            while rospy.Time.now() - elapse_time < rospy.Duration(300):
                self.rate.sleep()
            self.land_all()

    def check_exec_state(self,data):
        if not data:
            if data == "FAILSAFE":
                rospy.logwarn("Received FAILSAFE command, initiating emergency stop for all UAVs")
                self.emergency_stop_all("")
                return
        
            if data == "EXE":
                for uav in self.uavs.values():
                    if uav.executable == False:
                        rospy.logwarn(f"UAV {uav.uav_id} is now executable!")
                        uav.executable = True
                    else:
                        rospy.logwarn(f"UAV {uav.uav_id} was already executable! [Security risk!]")
            elif data == "NA":
                rospy.log("received NA status for uav execution, by default disabled")
            elif data == "NO":
                for uav in self.uavs.values():
                    if uav.executable == True:
                        rospy.logwarn(f"UAV {uav.uav_id} is now NOT executable!")
                        uav.executable = False
                    else:
                        rospy.logwarn(f"UAV {uav.uav_id} was already NOT executable! ")
    def remote_traj_test(self):
        path_test = PathList()
        uav_1_path = Path()
        uav_2_path = Path()
        list_paths = []
        square_size = 0.5
        half_size = square_size / 2.0
        corners = [
            (-half_size, -half_size, 0.35),
            (half_size, -half_size, 0.35),
            (half_size, half_size, 0.35),
            (-half_size, half_size, 0.35)
        ]
        for x, y, z in corners:
            pose = PoseStamped(
                header=Header(stamp=rospy.Time.now(), frame_id="map"),
                pose=Pose(
                    position=Point(x, y, z),
                    orientation=Quaternion(0, 0, 0, 1)
                )
            )
            list_paths.append(pose)

        uav_1_path.poses = list_paths
        path_test.pathlist.append(uav_1_path)

        uav_2_path.poses = [PoseStamped(
            header=Header(stamp=rospy.Time.now(), frame_id="map"),
            pose=Pose(
                position=Point(pose.pose.position.x, pose.pose.position.y, pose.pose.position.z),
                orientation=pose.pose.orientation
            )
        ) for pose in list_paths]
        path_test.pathlist.append(uav_2_path)

        self.upload_direct_trajectories(path_test)
        rospy.sleep(rospy.Duration(4))

        self.follow_trajectories()

    def MAVROS_trajectory_gen(self, path: Path):
        returned_pt = self.tfconv.rdp_convert(path)
        trajectory_msg = Trajectory()
        trajectory_msg.header.frame_id = 'map'
        trajectory_msg.header.stamp = rospy.Time.now()
        for i, pose_stamped in enumerate(returned_pt.poses):
            position_target = PositionTarget()
            position_target.coordinate_frame = PositionTarget.FRAME_LOCAL_NED
            position_target.type_mask = PositionTarget.IGNORE_YAW_RATE + PositionTarget.IGNORE_AFZ + PositionTarget.IGNORE_AFX + PositionTarget.IGNORE_AFY + \
                                        PositionTarget.IGNORE_VX + PositionTarget.IGNORE_VY + PositionTarget.IGNORE_VZ
            position_target.header.frame_id = 'map'
            position_target.header.stamp = rospy.Time.now()
            position_target.position.x = pose_stamped.pose.position.x
            position_target.position.y = pose_stamped.pose.position.y
            position_target.position.z = pose_stamped.pose.position.z
            if i == 0:
                trajectory_msg.point_1 = position_target
            elif i == 1:
                trajectory_msg.point_2 = position_target
            elif i == 2:
                trajectory_msg.point_3 = position_target
            elif i == 3:
                trajectory_msg.point_4 = position_target
            elif i == 4:
                trajectory_msg.point_5 = position_target
        trajectory_msg.point_valid = [True, True, True, True, True]
        trajectory_msg.type = 0
        return trajectory_msg

if __name__ == "__main__":
    try:
        conv = CoordinateTF()
        swarm = MAVROSSwarmControl(conv)
        swarm.wait_for_connections()
        rospy.loginfo("Connected to UAV swarm and ready to execute commands")
        swarm.info()
        rospy.Subscriber("/swarm_status", String, swarm.HoloStatus, queue_size=1)
        rospy.Subscriber("/launch", String, swarm.follow_trajectories, queue_size=1)
        rospy.Subscriber("/path_all_starling", PathList, swarm.upload_direct_trajectories, queue_size=1)
        rospy.Subscriber("/emergency", String, swarm.emergency_stop_all, queue_size=1)
        rospy.Subscriber("/experiment/status", String, swarm.check_exec_state, queue_size=1)
        rospy.spin()
    except rospy.ROSInterruptException:
        pass