using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sprout.Editor
{
    public static class RenderProof
    {
        public static void RenderAndBuild()
        {
            Run();
            QuestBuild.Build();
        }

        // Run in a graphics-enabled Unity batch session. The saved scene stays pristine.
        public static void Run()
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("This check needs a batch session with graphics.");
            EditorSceneManager.OpenScene("Assets/Sprout.unity");
            SmokeTests.Run();
            var app = UnityEngine.Object.FindFirstObjectByType<SproutApp>();
            var cam = app.previewCamera;
            Physics.SyncTransforms();
            if (!Physics.Raycast(new Vector3(.05f,1,-.173f),Vector3.down,out var h,1,1<<SurfacePath.Layer)
                || !app.Plant(h,Vector3.back)) throw new Exception("Cannot plant on the table");
            var shoots = app.GetComponentsInChildren<Shoot>();
            if (shoots.Length < 2) throw new Exception("No forks");
            int faces = 0;
            bool wrapped = false;
            foreach (var shoot in shoots)
            {
                shoot.RenderAt(6);
                var mesh = shoot.GetComponent<MeshFilter>().sharedMesh;
                faces += mesh.triangles.Length / 3;
                var coords = mesh.uv;
                if (coords.Length != mesh.vertexCount || mesh.tangents.Length != mesh.vertexCount)
                    throw new Exception("Incomplete surface data");
                foreach (var v in mesh.vertices)
                {
                    if (!float.IsFinite(v.sqrMagnitude)) throw new Exception("Invalid mesh position");
                    if (v.z < -.33f && v.y < .743f && v.y > .725f) wrapped = true;
                }
            }
            if (!wrapped) throw new Exception("Stem did not wrap around table edge");
            Debug.Log($"Sprout: {shoots.Length} shoots, {faces} triangles, visible side verified");
            cam.fieldOfView = 35;
            var rt = RenderTexture.GetTemporary(1280,720,24, RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
            var old = RenderTexture.active;
            var image = new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            try
            {
                cam.targetTexture = rt;
                Directory.CreateDirectory("Build");
                var track = new VideoTrackAttributes {
                    frameRate = new MediaRational(30), width = 1280, height = 720,
                    includeAlpha = false, bitRateMode = VideoBitrateMode.High
                };
                void Capture()
                {
                    cam.Render();
                    RenderTexture.active = rt;
                    image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                    image.Apply();
                }
                using var video = new MediaEncoder("Build/Sprout-preview.mp4", track);
                for (int frame = 0; frame < 156; frame++)
                {
                    float t = Mathf.SmoothStep(0,1,frame / 155f);
                    cam.transform.position = Vector3.Lerp(new Vector3(.12f,1.05f,-.51f),new Vector3(.25f,.87f,-.633f),t);
                    cam.transform.LookAt(Vector3.Lerp(new Vector3(.05f,.75f,-.235f),new Vector3(.007f,.74f,-.245f),t));
                    foreach (var shoot in shoots) shoot.PreviewTime(frame / 30f);
                    Capture();
                    if (!video.AddFrame(image)) throw new Exception("Frame encoding failed");
                    if (frame == 99) File.WriteAllBytes("Build/Desktop.png",image.EncodeToPNG());
                }
                cam.transform.position = new Vector3(.045f,.914f,-.36f);
                cam.transform.LookAt(new Vector3(.025f,.768f,-.243f));
                Capture();
                File.WriteAllBytes("Build/Leaf-detail.png",image.EncodeToPNG());
                Debug.Log("Sprout: encoded 156 animation frames");
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }
    }
}
