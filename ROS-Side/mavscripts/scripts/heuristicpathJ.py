import numpy as np
import math as m
import time as time
import rospy
from geometry_msgs import Pose,Point,PointStamped,Point,Path
# from sensor_msgs import PointCloud
from Swarm_msgs import PathList
from nav_msgs.msg import Path
from std_msgs.msg import Header,String



import starlingswarm as swarm # for interfacing with the starlings



# Given a list of N-objects, each represents a group of MAV's and a path that was generated from each
# we will take the given path trajectory and deviate a new path for each of the MAV's based on end point radiant 
# the starting position of each MAV and its present obstacles, and the collision-avoidance of other paths 


def Normalize(p:Path):
    pass


def Find_localize():
    pass