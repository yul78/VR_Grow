using System;
using UnityEditor;
using UnityEngine;

namespace Sprout.Editor
{
    public static class SmokeTests
    {
        static int count;
        static void Check(bool result, string message)
        {
            if (!result) throw new Exception("Sprout check failed: " + message);
            count++;
        }

        [MenuItem("Sprout/Run smoke tests")]
        public static void Run()
        {
            count = 0;
            var gesture = new PlantGesture();
            void Hold(PoseKind pose) { for (int k = 0; k < 12; k++) gesture.Sample(pose, .016f); }
            Check(PlantGesture.Classify(1,1,1,1,.9f,1) == PoseKind.Palm, "palm");
            Check(PlantGesture.Classify(1,0,0,0,.5f,1) == PoseKind.Point, "single index");
            Check(PlantGesture.Classify(1,1,0,0,.5f,1) == PoseKind.Other, "two fingers");
            Check(PlantGesture.Classify(1,0,0,0,.5f,.15f) == PoseKind.Other, "pinch");
            Hold(PoseKind.Point); Check(!gesture.Ready, "unarmed");
            Hold(PoseKind.Palm); Hold(PoseKind.Other); gesture.Sample(PoseKind.Point, .016f);
            Check(!gesture.Ready, "debounce");
            Hold(PoseKind.Point); Check(gesture.Ready, "armed");
            gesture.Reset(); Hold(PoseKind.Point); Check(!gesture.Ready, "one-shot");
            Hold(PoseKind.Palm); Hold(PoseKind.Point); Check(gesture.Ready, "rearm");
            Hold(PoseKind.Lost); Hold(PoseKind.Point); Check(!gesture.Ready, "tracking lost");

            var slab = new GameObject("Probe") { layer = SurfacePath.Layer, hideFlags = HideFlags.HideAndDontSave };
            Mesh mesh = null;
            try
            {
                Vector3 origin = new Vector3(10, 10, 10);
                slab.transform.position = origin;
                var box = slab.AddComponent<BoxCollider>();
                foreach (float thickness in new[] { .035f, .65f })
                {
                    box.center = new Vector3(-.25f, -thickness / 2, 0);
                    box.size = new Vector3(.5f, thickness, .6f);
                    Physics.SyncTransforms();
                    Ray Aim(float y) => new Ray(origin + new Vector3(-.10f, y, 0), Vector3.down);
                    Check(!SurfacePath.Locate(Aim(.06f), .05f, out _), "out of reach");
                    Check(SurfacePath.Locate(Aim(-.005f), .05f, out _), "inside contact");
                    Check(SurfacePath.Locate(Aim(.03f), .05f, out var hit), "nearby surface");
                    var heading = SurfacePath.Heading(hit, Vector3.forward, .38f);
                    Check(heading.x > .8f, "near edge preferred");
                    var nodes = SurfacePath.Trace(hit, heading, .38f, .5f);
                    bool side = false;
                    bool grounded = true;
                    for (int j = 0; j < nodes.Count; j++)
                    {
                        var p = nodes[j].position - origin;
                        side |= p.x > .001f && p.y < -.012f && p.y > -thickness;
                        float gap = (box.ClosestPoint(nodes[j].position) - nodes[j].position).magnitude;
                        grounded &= gap > .0019f && gap < .005f;
                        if (j > 0) grounded &= nodes[j].length - nodes[j-1].length < .011f;
                    }
                    Check(side && grounded, "continuous outside corner at " + thickness);
                }

                box.enabled = false;
                mesh = new Mesh
                {
                    vertices = new[] {new Vector3(-.5f,0,-.3f), new Vector3(-.5f,0,.3f),
                        new Vector3(0,0,.3f), new Vector3(0,0,-.3f)},
                    triangles = new[] {0,1,2,0,2,3}
                };
                slab.AddComponent<MeshCollider>().sharedMesh = mesh;
                Physics.SyncTransforms();
                Check(SurfacePath.Locate(new Ray(origin + new Vector3(-.1f,.02f,0), Vector3.down), .05f, out var top), "scan mesh");
                var stopped = SurfacePath.Trace(top, Vector3.right, .38f, 0);
                Check(stopped.Count > 5 && stopped[^1].length < .13f && stopped[^1].position.x <= origin.x + .0001f, "stop at missing side");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(slab);
                if (mesh) UnityEngine.Object.DestroyImmediate(mesh);
            }
            Debug.Log($"Sprout: {count} checks passed.");
        }
    }
}
