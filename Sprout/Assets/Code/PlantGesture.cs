using UnityEngine;
using UnityEngine.XR.Hands;

namespace Sprout
{
    public enum PoseKind { Lost, Other, Palm, Point }

    // One latch per hand. Unreliable samples cannot re-arm a held gesture.
    public sealed class PlantGesture
    {
        float openDuration, pointDuration;
        public bool Armed { get; private set; }
        public bool Ready => Armed && pointDuration >= .1f;

        public void Sample(PoseKind pose, float dt)
        {
            if (pose == PoseKind.Lost) { Reset(); return; }
            dt = Mathf.Clamp(dt, 0, .05f);
            openDuration = pose == PoseKind.Palm ? openDuration + dt : 0;
            if (openDuration >= .09f) Armed = true;
            pointDuration = Armed && pose == PoseKind.Point ? pointDuration + dt : 0;
        }

        public void Reset()
        {
            Armed = false;
            openDuration = pointDuration = 0;
        }

        // A partial curl or pinch must not count as a pointing finger.
        public static PoseKind Classify(float index, float middle, float ring, float little,
                                        float thumbSpread, float pinch)
        {
            if (index > .72f && middle > .72f && ring > .72f && little > .72f && thumbSpread > .47f)
                return PoseKind.Palm;
            if (index > .72f && middle < .4f && ring < .4f && little < .4f &&
                thumbSpread < 1.1f && pinch > .32f) return PoseKind.Point;
            return PoseKind.Other;
        }

        static bool Joint(XRHand hand, XRHandJointID id, out Vector3 position)
        {
            bool ok = hand.GetJoint(id).TryGetPose(out var pose);
            position = pose.position;
            return ok;
        }

        // Compare proximal and distal phalanges. The dot product is invariant to wrist rotation.
        static bool Finger(XRHand hand, XRHandJointID start, out float extension,
                           out Vector3 tip, out Vector3 axis)
        {
            extension = 0;
            axis = tip = default;
            if (!Joint(hand, start, out var root) || !Joint(hand, start + 1, out var mid) ||
                !Joint(hand, start + 2, out var end) || !Joint(hand, start + 3, out tip)) return false;
            axis = (tip - end).normalized;
            extension = Vector3.Dot((mid - root).normalized, axis);
            return axis.sqrMagnitude > .9f;
        }

        public static PoseKind Read(XRHand hand, Transform space, out Ray ray)
        {
            ray = default;
            if (!hand.isTracked ||
                !Finger(hand, XRHandJointID.IndexProximal, out var i, out var tip, out var axis) ||
                !Finger(hand, XRHandJointID.MiddleProximal, out var m, out _, out _) ||
                !Finger(hand, XRHandJointID.RingProximal, out var r, out _, out _) ||
                !Finger(hand, XRHandJointID.LittleProximal, out var l, out _, out _) ||
                !Joint(hand, XRHandJointID.ThumbTip, out var thumb) ||
                !Joint(hand, XRHandJointID.IndexProximal, out var knuckle) ||
                !Joint(hand, XRHandJointID.LittleProximal, out var outer)) return PoseKind.Lost;
            float span = Vector3.Distance(knuckle, outer);
            if (span < .025f) return PoseKind.Lost;
            ray = new Ray(space.TransformPoint(tip), space.TransformDirection(axis));
            return Classify(i, m, r, l, Vector3.Distance(thumb, knuckle) / span,
                Vector3.Distance(thumb, tip) / span);
        }
    }
}
