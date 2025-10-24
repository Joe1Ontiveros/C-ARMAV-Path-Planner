cmake_minimum_required(VERSION 3.0.2)
project(mavscripts)

## Compile as C++11, supported in ROS Kinetic and newer
# add_compile_options(-std=c++11)

## Find catkin macros and libraries
## if COMPONENTS list like find_package(catkin REQUIRED COMPONENTS xyz)
## is used, also find other catkin packages
find_package(catkin REQUIRED COMPONENTS
roscpp
rospy
tf2_ros
geometry_msgs
std_msgs
sensor_msgs
nav_msgs
pcl_ros
)
include_directories(
include
${catkin_INCLUDE_DIRS}
)
catkin_package(
    # INCLUDE_DIRS include
    CATKIN_DEPENDS roscpp rospy pcl_ros
    # DEPENDS syste/
)


###################################
## catkin specific configuration ##
###################################
## The catkin_package macro generates cmake config files for your package
## Declare things to be passed to dependent projects
## INCLUDE_DIRS: uncomment this if your package contains header files
## LIBRARIES: libraries you create in this project that dependent projects also need
## CATKIN_DEPENDS: catkin_packages dependent projects also need
## DEPENDS: system dependencies of this project that dependent projects also need


###########
## Build ##
###########

## Specify additional locations of header files
## Your package locations should be listed before other locations


add_executable(transformation_fix scripts/transformations/transformation_fix.cpp)
target_link_libraries(transformation_fix ${catkin_LIBRARIES})

add_executable(mavros_tf_bridge scripts/transformations/mavros_tf_bridge.cpp)
target_link_libraries(mavros_tf_bridge ${catkin_LIBRARIES})
add_executable(sim_mavrostf_bridge scripts/transformations/sim_mavrostf_bridge.cpp)
target_link_libraries(sim_mavrostf_bridge ${catkin_LIBRARIES})
add_executable(mavros_experimental_tf scripts/transformations/mavros_experimental_tf.cpp)
target_link_libraries(mavros_experimental_tf ${catkin_LIBRARIES})

# add_dependencies(transformation_fix 
# ${catkin_EXPORTED_TARGETS}
# )
