#include <ros/ros.h>
#include <tf2_ros/transform_broadcaster.h>
#include <tf2_ros/static_transform_broadcaster.h>
#include <geometry_msgs/TransformStamped.h>
#include <geometry_msgs/PoseStamped.h>
#include <tf2/LinearMath/Quaternion.h>
#include <cmath>
#include <geometry_msgs/PointStamped.h>

geometry_msgs::PointStamped april_origin;
bool april_origin_set = false;

// Static broadcaster for Starling VOXL2 extrinsics
void broadcastStarlingExtrinsics() {
    static tf2_ros::StaticTransformBroadcaster static_broadcaster;
    std::vector<geometry_msgs::TransformStamped> transforms;

    auto make_tf = [](const std::string& parent, const std::string& child,
                      const std::vector<double>& T, const std::vector<double>& RPY_deg) {
        geometry_msgs::TransformStamped tf;
        tf.header.stamp = ros::Time::now();
        tf.header.frame_id = parent;
        tf.child_frame_id = child;
        tf.transform.translation.x = T[0];
        tf.transform.translation.y = T[1];
        tf.transform.translation.z = T[2];

        tf2::Quaternion q;
        q.setRPY(RPY_deg[0] * M_PI / 180.0, RPY_deg[1] * M_PI / 180.0, RPY_deg[2] * M_PI / 180.0);
        q.normalize();
        tf.transform.rotation.x = q.x();
        tf.transform.rotation.y = q.y();
        tf.transform.rotation.z = q.z();
        tf.transform.rotation.w = q.w();

        return tf;
    };

    transforms.push_back(make_tf("imu_apps", "tracking", {0.0229, 0.006, 0.023}, {0, 45, 90}));
    transforms.push_back(make_tf("body", "imu_apps", {0.0407, -0.006, -0.0188}, {0, 0, 0}));
    transforms.push_back(make_tf("body", "tof", {0.068, -0.0116, -0.0168}, {0, 90, 180}));
    transforms.push_back(make_tf("body", "lepton0_raw", {-0.06, 0, 0.01}, {0, 0, 90}));
    transforms.push_back(make_tf("body", "ground", {0, 0, 0.0309}, {0, 0, 0}));

    static_broadcaster.sendTransform(transforms);
}

// Capture AprilTag position once
void aprilOriginCallback(const geometry_msgs::PoseStamped::ConstPtr& msg) {
    if (!april_origin_set && msg->header.stamp != ros::Time(0)) {
        april_origin.header = msg->header;
        april_origin.point = msg->pose.position;
        april_origin_set = true;
        ROS_WARN("[APRIL ORIGIN SET] x: %f y: %f z: %f", msg->pose.position.x, msg->pose.position.y, msg->pose.position.z);
    }
}

// Publish static transform for MAV_1
void publishStaticMAV1Transform() {
    static tf2_ros::StaticTransformBroadcaster static_broadcaster;
    geometry_msgs::TransformStamped tf;
    tf.header.stamp = ros::Time::now();
    tf.header.frame_id = "map";
    tf.child_frame_id = "MAV_1";

    tf.transform.translation.x = 0.0;
    tf.transform.translation.y = 0.0;
    tf.transform.translation.z = 0.0;

    tf.transform.rotation.x = 0.0;
    tf.transform.rotation.y = 0.0;
    tf.transform.rotation.z = 0.0;
    tf.transform.rotation.w = 1.0;

    static_broadcaster.sendTransform(tf);
}

// Live VIO position → adjusted relative to AprilTag = Ground Truth
void mavrosPoseCallback(const geometry_msgs::PoseStamped::ConstPtr& msg) {
    if (!april_origin_set) return;
    publishStaticMAV1Transform();
    geometry_msgs::TransformStamped tf;
    tf.header.stamp = ros::Time::now();
    tf.header.frame_id = "map";
    tf.child_frame_id = "EXP_MAV1_TR";

    // Subtract April origin from live MAVROS pose (NED -> ENU)
    tf.transform.translation.x = msg->pose.position.y - april_origin.point.y;
    tf.transform.translation.y = msg->pose.position.x - april_origin.point.x;
    tf.transform.translation.z = -(msg->pose.position.z - april_origin.point.z);

    tf2::Quaternion q(msg->pose.orientation.x, msg->pose.orientation.y,
                      msg->pose.orientation.z, msg->pose.orientation.w);
    if (!std::isfinite(q.x()) || !std::isfinite(q.y()) ||
        !std::isfinite(q.z()) || !std::isfinite(q.w()) || q.length2() < 1e-6)
        q.setRPY(0, 0, 0);  // fallback

    q.normalize();
    tf.transform.rotation.x = q.x();
    tf.transform.rotation.y = q.y();
    tf.transform.rotation.z = q.z();
    tf.transform.rotation.w = q.w();

    static tf2_ros::TransformBroadcaster br;
    br.sendTransform(tf);
}

int main(int argc, char** argv) {
    ros::init(argc, argv, "mavros_tf_groundtruth_node");
    ros::NodeHandle nh;

    broadcastStarlingExtrinsics();
    publishStaticMAV1Transform();

    ros::Subscriber april_origin_sub = nh.subscribe(
        "/apriltag_config/mavros_1/local_position/april_offset", 1, aprilOriginCallback);

    ros::Subscriber mavros_pose_sub = nh.subscribe(
        "/uav1/qvio/pose", 10, mavrosPoseCallback);

    ros::spin();
    return 0;
}
// i dont know enough to fix this
// 2 months of trials, abandoning due to graduation
// origin/tracking is faked aside from built-in mav one
// this study is HRI data focused only
// throwaway all technical innovation claims in the paper
