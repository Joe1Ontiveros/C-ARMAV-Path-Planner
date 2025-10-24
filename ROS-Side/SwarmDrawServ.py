#!/usr/bin/env python

import numpy as np
from pycrazyswarm import *
import uav_trajectory
import rospy
from std_msgs.msg import String
from std_srvs.srv import Empty
from geometry_msgs.msg import PoseStamped,Pose,Point,PoseArray
from nav_msgs.msg import Path
from visualization_msgs.msg import Marker
# import swarmdraw_ui as sdraw
import csv
import time
import yaml
import subprocess
from Swarm_msgs.msg import PathList # source unitytcp_ws/devel/setup.sh
'''
Class that handles the feedback from the hololens and converting drawn paths into exectuable trajectories

'''


# rewrite such that on start, fetch the crazyflies from .yaml into a dictionary with the "cf{id}" as its key
# then, on path call, the value of "cf{id}" is the associated path 
# to keep track, either abstraction is needed such that on each call, we know what cf's are going first based on the order of the .yaml 
# or we can change the patahlist callstack to include a header list of crazyflie ids we refer to 

# with the dictionary of crazyflie name/id, -> can directly use the pycrazyswarm library to load the path trajectory and begin execution, refer to the
# crazyswarm docs on how to execute paths; can also use all of its features like collision avoidance, since we are setup to use the optitrack

class swarmdraw_ARserver:
    def __init__(self):
        # if args == "headless":
        #     rospy.loginfo("headless called, no crazyswarm only path creation")
            
        self.cf_paths = {"cf1":Path()} # crazyflie string name and its associated path to execute 
        self.allxy_datalocal = [] # data for all the positions recorded from the hololens
        self.processing = True # status of the path processing, buffered to reduce number of times we callback
        self.cf_exec = {"cf1":None} # crazyflies string name and its associated Crazyflie class
        self.cf_time = [] # array of the durations, called in order of cf_exec.keys() array
        self.path_pub = PathList()
        self.publisher = rospy.Publisher('/cf_all_convert',PathList,queue_size=10)
        self.gen_traj_path = '/home/arise-lab/uav_trajectories/build/genTrajectory' # define the namespace for genTrajectory
        self.status = "null"
        self.swarm=None
        self.publishers =None
        # self.data_path = { # hololens commands for the swarm, lambda: to prevent execution on setup
        #     #"emergency":self.emergency(),
        #     #"exec":self.execute_all(),
        #     #"end":self.end_all(),
        #     "call":self.publish_self(),
        #     "fetch":self.fetch_paths(),
        #     #"demo":self.launch_demo(),
        #     #" DEMO":self.launch_demo(),
        #     #"DEMO ":self.launch_demo,

        #     "...":rospy.loginfo("fallback called, no update received other than (...), awaiting command")
        # }
        
        # helper globals for path
        self.initial_position = []
        self.final_position = []

        rospy.loginfo("init complete")
    '''
    '''


    def publish_self(self):
        self.publisher.publish(self.path_pub)
        ids = self.cf_paths.keys()
        rospy.loginfo(f'{self.publisher}')

        if self.publishers==None:
            self.publishers={}
            rospy.loginfo("no publishers for cfs detected, creating ")
            for key in ids: # publish individual paths for Rviz visualization
              rospy.loginfo(f"publishing path: /{key}_path ")
              publ = rospy.Publisher(f"/{key}_path",Path,queue_size=10)
              self.publishers[key]=publ
              rospy.loginfo(f"created publisher and published path of {key}")
              publ.publish(self.cf_paths[key])
        else:
            i=0
            for key in self.cf_paths.keys(): 
                self.publishers[key].publish(self.cf_paths[key])
                rospy.loginfo(f"published path of {key}")
                i+=1
        rospy.loginfo("published all paths")

    def fetch_paths(self): # read the topic and update path's
        # self.processing = True
        rospy.loginfo("fetch paths was called from hololens, retrieving generated path's from /path_all")

        time.sleep(2)
   
    def parsed(self,id_string):
        # given a cf{num} id, return the number
        return id_string[:len(id_string)-1]
    
    # def execute_individual(self,id):
    #     if self.processing:
    #         rospy.logwarn("Crazyswarm class obj was called while still processing ")
    #         return
    #     try:
    #     # enable collision avoidance to ensure, assign to a mask group, log/warn, add flag for global track, time await 2 seconds, launch. 
    #         rospy.logwarn(f"Trajectory for {id} is being executed, singular cf execution was called!")
    #         duration = 24 # 24 second trajectory timeset, allow the cf to fully traverse in a slow/effective manner 
    #         self.cf_exec[id].startTrajectory(0) # set to relative such that the path is starting from the crazyflie's position currently
    #         self.timeHelper.sleep(duration + 4) # add some time 
    #         # after execution, land where trajectory ended if flag true, else re-direct to a safe space in occupant grid
    #         rospy.logwarn("path finished execution, landing all crazyflies")
    #         self.end_all()
    #     except AttributeError: 
    #         rospy.logerr("crazyswarm class not initialized yet or missing! ")

    # def execute_all(self):
    #     if self.processing:
    #         rospy.logwarn("Crazyswarm class obj was called while still processing ")
    #         return
    #     try:
    #         print('execute all func called')
    #         self.swarm.enableCollisionAvoidance()
    #         self.swarm.takeoff()
    #         rospy.logwarn(f"Trajectory for ALL CF's is being executed, swarm execution was called! it is being executed in iterative formation")
    #         for cf in self.cf_exec.keys():
    #             self.execute_individual(cf)
    #             rospy.loginfo(f"executing {cf}")
    #     except AttributeError:
    #         rospy.logerr("crazyswarm class not initialized yet or missing! ")

    def end_all(self):
        if self.processing:
            rospy.logwarn("Crazyswarm class obj was called while still processing ")
            return
        try:
            rospy.logerr("CrazySwarm non-emergency stop was called, landing all crazyflie's in 4s maximum")
            self.swarm.land(0.1, 4.0, groupMask=0)
            self.swarm.stop(groupMask=0)
        except AttributeError:
            rospy.logerr("crazyswarm class not initialized yet or missing! ")

    def launch(self,msg):
        index = 0
        rospy.loginfo("launch was called from hololens! running now \n")
        if self.processing:
            rospy.logerr("Crazyswarm class obj was called while still processing ")
            return
        try:
            if msg.data == "DEMO" and self.processing == False:
                2
                Z=0.21
                rospy.logerr("CrazySwarm HoloLens Demo initialized, await 12 seconds (launching and landing all crazyflies)")
                self.all_cfs.takeoff(targetHeight=Z,duration=2.0,groupMask=0)
                #self.all_cfs.
                self.timeHelper.sleep(2.5) # sleep for 3 seconds          
                rospy.loginfo("crazyswarm is now landing!")
                self.all_cfs.land(0.15, 3, groupMask=0)
                self.timeHelper.sleep(3.5)
                self.all_cfs.stop(groupMask=0)
                rospy.logwarn("Finished executing demo program")

            elif msg.data == "all" and self.processing == False:

                rospy.logwarn("all crazyflie's are being launched")
                self.all_cfs.takeoff(targetHeight=0.5,duration=3.0)
                self.timeHelper.sleep(3.4)
                # for cf in self.all_cfs.crazyflies:
                #     pos = np.array(cf.initialPosition) + np.array([0, 0, 0.2])
                #     cf.goTo(pos, 0, 2.0)
                # self.timeHelper.sleep(2.5)
                rospy.loginfo("take-off success, launching the trajectory")
                traj_duration = self.cf_time[index]
                rospy.logwarn(f"the duration of current traj is {traj_duration} at index {index}")

                self.all_cfs.startTrajectory(0,traj_duration+2.0,False,False,0)
                self.timeHelper.sleep(traj_duration+2.5)
                self.all_cfs.land(0.02,3,0)
                self.timeHelper.sleep(3.5)
                self.all_cfs.stop(0)
                index += 1
                rospy.loginfo("finished execution of the trajectories [Crazyswarm]")
            elif msg.data == "end" and self.processing == False:
                rospy.logwarn("ending trajectory ")
                self.all_cfs.land(0.05,2.5,0)
                self.timeHelper.sleep(3.0)
                self.all_cfs.stop()
            else:
                rospy.logwarn("no readable-type was received from /launch !")
        except AttributeError:
            rospy.logerr("crazyswarm class not initialized yet or missing! ")


    def emergency(self,msg):
        if msg.data != "EM":
            rospy.logerr("invalid emergency message receive, quit program")
            return
        rospy.logwarn("emergency message received %s",msg.data)
        if self.processing:
            rospy.logwarn("Crazyswarm class obj was called while still processing ")
            return
        rospy.logerr('emergency func called')
        try:
            self.processing = True
            rospy.logerr("emergency step was called, ending flight & program, reboot crazyflie's and re-run when safe")
            self.all_cfs.emergency()
        except AttributeError:
            rospy.logerr("crazyswarm class not initializ ed yet or missing! ")
        # pubem = rospy.Publis/her('status',String)
        # rospy.logerr("published the status to the hololens for 20 steps")
        # pubem.publish("END")
        rospy.logerr('ending ros')

    def init_swarm(self):
        self.swarm = Crazyswarm(crazyflies_yaml="/home/arise-lab/crazyflie_ws/src/crazyswarm/ros_ws/src/crazyswarm/launch/crazyflies.yaml")
        self.all_cfs = self.swarm.allcfs
        self.timeHelper = self.swarm.timeHelper
        rospy.loginfo("debug mode: crazyswarm was initialized")
        with open("/home/arise-lab/crazyflie_ws/src/crazyswarm/ros_ws/src/crazyswarm/launch/crazyflies.yaml","r") as file: # parse the lcoal 
            ymr = yaml.load(file,Loader=yaml.FullLoader)
            all_ids = []
            print(f'crazyflies.yaml is :{ymr}')
            for i in range(len(ymr['crazyflies'])):
                all_ids.append(ymr['crazyflies'][i]['id'])
            # all_ids = [ymr['crazyflies'][i]['id'] for i in range(len(ymr['crazyflies']))]
            print(f"test: all cf id's are : {all_ids}")
        # try:
            for id in all_ids:
                self.cf_paths.update({f"cf{id}": Path()})
                # self.cf_paths[f"cf{id}"] = Path()
                self.cf_exec[f"cf{id}"] = self.all_cfs.crazyfliesById[id]  # we get each crazyflie by its id and pair it to a string name to call later
            # rospy.logerr(f"Crazyflie cf{id} was not found in CrazySwarm class, ensure it is connected")
            # rospy.logwarn("/")
        rospy.loginfo("fetched all crazyflie id's from crazyflies.yaml")
        # time.sleep(2)
        self.processing=False

    def nav_goalcontrol(self,data):
        index = 0
        for cf in self.all_cfs.crazyflies:
            init_pos = np.array(cf.initialPosition) + np.array([0, 0, 0.2])
            rospy.logwarn("all crazyflie's are being launched")
            self.all_cfs.takeoff(targetHeight=0.5,duration=2.0)
            self.timeHelper.sleep(2.4)            
            rospy.logwarn(f"Executing Navgoal from hololens for {cf}")
            # if data.poses[index].posi # todo: add cehck for pose safe dist. 
            cf.cmdPosition(data.poses[index].position)
            self.timeHelper.sleep(5.5)
            index+=1
        rospy.loginfo("finished execution of swarm nav goal")

    def cull_points(self,allxy,samplecount):
        # we get rid of points with a z-axis less than (0.2 meters) since the cf upon launch will fly to 0.2 meters prior to executing trajectory, and it will land upon reaching 0.2 meters of height 
        sum_far = 0
        data_final = []
        self.final_position = allxy[len(allxy)-1]
        self.initial_position = allxy[0] # the cf initial position will be the start of the interactable 
        rospy.loginfo(f"length of points before edit {len(allxy)}")
        for i in range(len(allxy)):
            x,y,z = allxy[i]
            if z < 0.11: # 6 meter roof limit as well 
                rospy.loginfo(f"invalid Z-point in HL2 trajectory less than 0.2 meters or greater than 4 meters ({z}) removed from path index ---> {i}")
            else:
                data_final.append((x,y,z))
            #euc_avg = sum_far/i
            # more can be done here to make the trajectory safer (compare distances for jittering/long distances or reduce points to a desample value if chosen)
        rospy.loginfo(f"new length of edited points is {len(data_final)} ")
        try:
        
            self.final_position = data_final[len(data_final)-1]
        except IndexError:
            rospy.logerr("too many pointers were under the z-limit, re-draw path!")

        return data_final
    
    def trajectory_conversion(self,cf_id,samplecount=64,allxy=None): # for 3d space, hololens 2 ARD edit
        # edit to allow data input from other sources
        self.processing = True
        T = samplecount # number of samples/steps/waypoints

        all_xy = self.cull_points(allxy,samplecount)
        with open(f"timed_waypoints_shaped_{cf_id}.csv", "a",newline='') as f:
            f.seek(0,0)
            f.truncate()
            # f.write("t,x,y,z,yaw\n") only for tests
            fwriter = csv.writer(f)
            # for t in np.linspace(1, T, samplecount):
            for i in range(len(all_xy)):
                # x, y, z = allxy[i]
                # tupled = (x,y,z)
                # zsum += tupled[2] # sum of z values tracked for end-trajectory path
                fwriter.writerow(all_xy[i])
        rospy.loginfo(f'saved raw points to timed_waypoints_shaped_{cf_id}.csv')        
        rospy.loginfo(f'inputting into {self.gen_traj_path}')
        subprocess.run([f'{self.gen_traj_path}','-i',f'timed_waypoints_shaped_{cf_id}.csv','--v_max','1.0','--a_max','1.0','-o',f'trajectory_final_{cf_id}.csv'],capture_output=True) # convert to a 7th-polynomial trajectory using the Uav_trajectory file 
        rospy.loginfo(f'output saved as trajectory_final_{cf_id}.csv')
    
    #def add_default(self,cf_id):

    def add_self(self,cf_id):
        trajectory_= uav_trajectory.Trajectory()
        trajectory_.loadcsv(f'trajectory_final_{cf_id}.csv')
        print(f'loading trajectory_final_{cf_id} to obj')
        ts = np.arange(0,trajectory_.duration,0.01)
        evals = np.empty((len(ts),15))
        for t, i in zip(ts, range(0,len(ts))): # 
            e = trajectory_.eval(t)
            evals[i, 0:3]  = e.pos
            evals[i, 3:6]  = e.vel
            evals[i, 6:9]  = e.acc
            evals[i, 9:12] = e.omega
            evals[i, 12]   = e.yaw
        velocity = np.linalg.norm(evals[:,3:6], axis=1)
        acceleration = np.linalg.norm(evals[:,6:9], axis=1)
        omega = np.linalg.norm(evals[:,9:12], axis=1)
        positions3d = [evals[:,0],evals[:,1],evals[:,2]]  # unused currently
        # eval only the positions:
        position3dz  = evals[:,2]
        position3dx = evals[:,0]
        position3dy = evals[:,1]
        # convert the data into a raw python list
        position3dx = position3dx.tolist()
        position3dy = position3dy.tolist()
        posi1tion3dz = position3dz.tolist()
        TrajectoryF = Path() # declare path to populate it  
        TrajectoryF.header.frame_id = "/world"
        TrajectoryF.header.stamp = rospy.Time.now()
        print(f'the length of the path poses is: {len(position3dx)}')

        # header path (init_local to the 0.2 meter takeoff point are visualized)
        PoseInit = PoseStamped()
        PoseInit.pose.position.x = self.initial_position[0]
        PoseInit.pose.position.y = self.initial_position[1]
        PoseInit.pose.position.z = self.initial_position[2]        
        TrajectoryF.poses.append(PoseInit)
        PoseInit = PoseStamped()

        PoseInit.pose.position.x = self.initial_position[0]
        PoseInit.pose.position.y = self.initial_position[1]
        PoseInit.pose.position.z = 0.20 # the take off position  
        TrajectoryF.poses.append(PoseInit)
        for i in range(2,len(position3dx)-1):
            # if(i%128 == 0): # desample to 32 poses for visualization performance on the hololens side <-- only use if performance is an issue, displays off-set/simplified non-truth path
            pose = PoseStamped()
            pose.pose.position.x = position3dx[i]
            pose.pose.position.y = position3dy[i]
            pose.pose.position.z = position3dz[i]
            TrajectoryF.poses.append(pose)
        PoseInit = PoseStamped()

        PoseInit.pose.position.x = self.final_position[0]
        PoseInit.pose.position.y = self.final_position[1]
        PoseInit.pose.position.z = 0.05 # the end landing position  
        TrajectoryF.poses.append(PoseInit)

        rospy.loginfo(f'adding a new trajectory... /{cf_id}_path')
        self.path_pub.pathlist.append(TrajectoryF)
        self.path_pub.names.append(cf_id)
        self.path_pub.length += 1
        print(f'cf keys active are {self.cf_paths.keys()} and {self.cf_exec.keys()}')
        self.cf_paths[cf_id] = TrajectoryF # save the trajectory into hash for reference in execution

        try:
            self.cf_exec[cf_id].uploadTrajectory(trajectoryId=0,pieceOffset=0,trajectory=trajectory_) # load trajectory into the cf's class for execution
            self.cf_time.append(trajectory_.duration)
        except AttributeError:
            rospy.loginfo("no cf was detected, or debug is active")
        #time.sleep(2)
        rospy.logwarn(f'callback re-enabled since execution finished fully, path was saved for {cf_id}')
        self.processing = False # set false to allow callback
 
    def swarm_listen(self,MSG):
        self.path_pub = PathList()

        for i in range(MSG.length): 
            self.tcp_listen_path(MSG.pathlist[i],MSG.names[i])

    def tcp_listen_path(self,msg,cf_id):
        rospy.logwarn("processing received path array message ")
        # goes through the poses in the path and creates a uav trajectory, then publishes them visually
        self.allxy_datalocal = [] 
        for poser in msg.poses:
            self.allxy_datalocal.append((poser.pose.position.x,poser.pose.position.y,poser.pose.position.z)) # convert data from pose into tuple list for processing
        if self.processing == True:
            rospy.logwarn('already executing generation of paths, ignoring request')
            time.sleep(1)
        else:
            self.processing = True
            self.trajectory_conversion(cf_id,256,self.allxy_datalocal)
            self.add_self(cf_id)
            self.publish_self()
            rospy.loginfo('launched topic')

    def read_status(self,msg):
        self.status = msg.data.lower()
        rospy.loginfo(f"reading HOLOLENS STATUS topic for command: {self.status}")
        self.data_path[self.status]

    # def status(self):
    #     rospy.Subscriber('/swarm_status',String,sw.read_status)

    
    def go_nav(self,msg):
        # message for nav positions must be the following string format:
        #"XX,YY,ZZ,ID"
        #ex: 0.1,0.2,1.2,1
        message = msg.data.split(",")
        if self.processing:
            rospy.logwarn("already processing a script, avoiding go-to command")
        else:
            id = message[len(message)]
            nav_goal = message[0:len(message)-1]
            rospy.loginfo("nav goal was set to : {nav_goal} , for the cf: {id}")
            #chosen_cf = msg.data[message[len(message)]]
            #self.all_cfs[chosen_cf].cmdPosition(self.position,yaw=0)
        
import sys
if __name__ == "__main__":
    print('launching ARdraw scripts ')
    try:
        args = str(sys.argv[1])
        print("args is",args)
        if(args == "no_cf"):
            rospy.init_node('HoloSwarmNS',anonymous=True)
            sw = swarmdraw_ARserver()
        else:
            sw = swarmdraw_ARserver()
            sw.init_swarm()
        sw.processing = False
    except IndexError:
        print("arguments were not passed or incorrect args: no_cf")
        sw = swarmdraw_ARserver()
        sw.init_swarm()
    rate = rospy.Rate(10)
    # get the initial coords of each cf once/setup swarm


    # sw.init_swarm()
    # sw.launch_demo() # launches, but there is an issue with the wy in which the dictionary calls it (doesnt launch in HL, & need to debug crazyswarm)
    # get the initial coords of each cf once,
    #sw.fetch_paths()
    #rospy.Subscriber("/swarm_status",String,sw.read_status) -> removing in favor of just ros subscribers
    rospy.Subscriber('/path_all',PathList,sw.swarm_listen)
    rospy.Subscriber("/launch",String,sw.launch)

    rospy.Subscriber("/emergency",String,sw.emergency)
    rospy.Subscriber("/navgoal",PoseArray,sw.nav_goalcontrol)
    # sw.read_status()
    # sw.process_nav() #-> will add soon
    rate.sleep()
    # sw.publish_self()

    rospy.loginfo("publishing paths again!")
    rospy.spin()
