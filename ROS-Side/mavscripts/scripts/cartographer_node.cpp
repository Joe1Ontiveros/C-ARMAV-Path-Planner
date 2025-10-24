
#include <ros/ros.h>
#include <cartographer_ros/node.h>

int main(int argc, char** argv) {
    ros::init(argc, argv, "cartographer_node");
    ros::NodeHandle nh;

    // Create a Cartographer node
    cartographer_ros::Node node(nh);

    // Load configuration file (e.g., cartographer.lua)
    std::string configuration_filename;
    if (!nh.getParam("cartographer_config", configuration_filename)) {
        ROS_FATAL("No cartographer_config provided");
        return 1;
    }

    // Start Cartographer node
    if (!node.Initialize(configuration_filename)) {
        ROS_FATAL("Failed to initialize Cartographer node");
        return 1;
    }

    // Spin ROS
    ros::spin();

    return 0;
}
