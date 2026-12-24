using System.Collections.Generic;
using UnityEngine;

namespace Sprout
{
    public readonly struct Node
    {
        public readonly Vector3 position, normal;
        public readonly float length;
        public Node(Vector3 p, Vector3 n, float s) { position = p; normal = n; length = s; }
    }

    public static class SurfacePath
    {
        public const int Layer = 8;
        const float Step = .007f, Offset = .0032f;
        static readonly Vector3[] Nearby = { Vector3.down, Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

        static bool Cast(Vector3 p, Vector3 d, float range, out RaycastHit hit) =>
            Physics.Raycast(p, d, out hit, range, 1 << Layer, QueryTriggerInteraction.Ignore);

        public static bool Locate(Ray finger, float range, out RaycastHit hit)
        {
            // Start slightly behind the tip in case the tracked finger has entered the mesh.
            Vector3 dir = finger.direction.normalized;
            bool found = Cast(finger.origin - dir * .01f, dir, range + .01f, out hit);
            float nearest = found ? Mathf.Min(.01f, Vector3.Distance(hit.point, finger.origin)) : .01f;
            foreach (var axis in Nearby)
            {
                if (!Cast(finger.origin, axis, nearest, out var h)) continue;
                hit = h;
                nearest = h.distance;
                found = true;
            }
            return found;
        }

        static void Append(List<Node> path, Vector3 contact, Vector3 normal)
        {
            Vector3 center = contact + normal * Offset;
            float distance = 0;
            if (path.Count > 0)
            {
                var last = path[path.Count - 1];
                float delta = (last.position - center).magnitude;
                if (delta < .0002f) return;
                distance = last.length + delta;
            }
            path.Add(new Node(center, normal, distance));
        }

        static bool Support(Vector3 point, Vector3 n, Collider surface, out RaycastHit hit)
            => Cast(point + n * .009f, -n, .016f, out hit) && hit.collider == surface
               && Vector3.Dot(n, hit.normal) > .45f;

        // Look for the nearest supported drop, so one stem tends to explore the rim.
        public static Vector3 Heading(RaycastHit start, Vector3 fallback, float reach)
        {
            Vector3 n = start.normal;
            Vector3 tangent = Vector3.ProjectOnPlane(fallback, n).normalized;
            if (tangent.sqrMagnitude < .9f)
                tangent = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 best = tangent;
            float limit = Mathf.Min(.32f, reach * .8f);
            for (int k = 0; k < 16; k++)
            {
                Vector3 d = Quaternion.AngleAxis(22.5f * k, n) * tangent;
                for (float s = .015f; s < limit; s += .015f)
                {
                    Vector3 test = start.point + d * s;
                    if (Support(test, n, start.collider, out _)) continue;
                    if (Cast(test + d * .006f - n * .008f, -d, .03f, out var side)
                        && side.collider == start.collider && Vector3.Dot(side.normal, d) > .35f)
                    {
                        best = d;
                        limit = s;
                    }
                    break;
                }
            }
            return best;
        }

        // Walk the scanned collider in world space. No new contact means no free-flight segment.
        public static List<Node> Trace(RaycastHit start, Vector3 direction, float length, float phase)
        {
            var path = new List<Node>(96);
            var p = start.point;
            var n = start.normal;
            var surface = start.collider;
            var d = Vector3.ProjectOnPlane(direction, n).normalized;
            Append(path, p, n);
            for (int k = 0; k < 160 && path[path.Count - 1].length < length; k++)
            {
                // A slow meander plus short bends at the scale of an internode.
                float wave = Mathf.Sin(k * .36f + phase) * 5.1f + Mathf.Sin(k * .73f + phase) * 3.4f
                           + Mathf.Cos(k * 1.13f + phase * 1.9f) * 1.8f;
                d = Quaternion.AngleAxis(wave, n) * d;
                Vector3 next = p + d * Step;
                if (Cast(p + n * Offset, d, Step, out _)) break; // concave obstruction
                if (Support(next, n, surface, out var h))
                {
                    d = Quaternion.FromToRotation(n, h.normal) * d;
                    p = h.point;
                    n = h.normal;
                    Append(path, p, n);
                    continue;
                }

                // Bisect the last supported span and probe back from outside the convex edge.
                float lo = 0, hi = Step;
                for (int j = 0; j < 5; j++)
                {
                    float mid = (lo + hi) * .5f;
                    if (Support(p + d * mid, n, surface, out _)) lo = mid;
                    else hi = mid;
                }
                var edge = p + d * lo;
                Append(path, edge, n);
                if (!Cast(edge + d * .012f - n * .005f, -d, .021f, out var face)
                    || face.collider != surface || Vector3.Dot(face.normal, d) < .24f
                    || Mathf.Abs(Vector3.Dot(n, face.normal)) > .8f
                    || Mathf.Abs(Vector3.Dot(edge - face.point, face.normal)) > .004f) break;

                var turn = Quaternion.FromToRotation(n, face.normal);
                d = turn * d;
                for (int j = 1; j <= 4; j++)
                    Append(path, edge, Vector3.Slerp(n, face.normal, j * .25f));
                // Move onto the new face without jumping across a thin board.
                n = face.normal;
                if (!Support(edge + d * .003f, n, surface, out h)) break;
                p = h.point;
                Append(path, p, n);
            }
            return path;
        }
    }
}
