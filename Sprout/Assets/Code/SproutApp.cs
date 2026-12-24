using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Hands;
using UnityEngine.XR.OpenXR.Features.Meta;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace Sprout
{
    public class SproutApp : MonoBehaviour
    {
        [Header("Interaction (metres)")]
        [Range(.01f,.12f)] public float reach = .05f;
        [Range(.06f,.25f)] public float speed = .115f;
        [Range(.16f,.65f)] public float length = .4f;
        [Range(1,20)] public int capacity = 12;
        public Material plantMaterial;
        public GameObject desktop, headset;
        public Transform trackingSpace;
        public Camera previewCamera;
        public ARSession session;
        public ARMeshManager meshes;
        public ARPlaneManager planes;
        public TextMesh status;

        readonly PlantGesture left = new(), right = new();
        readonly Queue<GameObject> plants = new();
        readonly List<XRHandSubsystem> systems = new();
        XRHandSubsystem hands;
        int sequence;
        float retryTime;
        bool ready, showingPlanes;
        const string PermissionId = "com.oculus.permission.USE_SCENE";

        void Awake()
        {
            bool quest = Application.platform == RuntimePlatform.Android;
            desktop.SetActive(!quest);
            headset.SetActive(quest);
            if (quest) StartCoroutine(LoadSpace());
        }

        void Info(string text)
        {
            if (status.text != text) status.text = text;
        }

        IEnumerator LoadSpace()
        {
            Info("Sprout  /  Loading room");
            yield return null;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(PermissionId))
            {
                bool answered = false;
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionDenied += _ => answered = true;
                callbacks.PermissionGranted += _ => answered = true;
                Permission.RequestUserPermission(PermissionId, callbacks);
                while (!answered && !Permission.HasUserAuthorizedPermission(PermissionId)) yield return null;
                if (!Permission.HasUserAuthorizedPermission(PermissionId))
                {
                    Info("Allow spatial data for Sprout, then restart");
                    yield break;
                }
            }
#endif
            for (int k = 0; k < 120 && ARSession.state != ARSessionState.SessionTracking; k++)
                yield return new WaitForSecondsRealtime(.1f);
            meshes.enabled = true;
            float start = Time.realtimeSinceStartup;
            bool requested = false;
            while (meshes.meshes.Count == 0)
            {
                float elapsed = Time.realtimeSinceStartup - start;
                if (elapsed > 3 && !planes.enabled) planes.enabled = true;
                if (planes.enabled && planes.trackables.count > 0)
                {
                    showingPlanes = ready = true;
                }
                else if (elapsed > 6 && !requested && session.subsystem is MetaOpenXRSessionSubsystem meta)
                {
                    requested = true;
                    Info("Complete Space Setup to scan your room");
                    meta.TryRequestSceneCapture();
                }
                else if (elapsed > 15)
                    Info("No room found  /  Run Space Setup, then restart");
                yield return new WaitForSecondsRealtime(.25f);
            }
            if (planes.enabled)
            {
                foreach (var plane in planes.trackables) plane.gameObject.SetActive(false);
                planes.enabled = false;
            }
            showingPlanes = false;
            ready = true;
            Debug.Log($"Sprout: room mesh count {meshes.meshes.Count}");
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) { left.Reset(); right.Reset(); }
        }

        void Update()
        {
            if (desktop.activeSelf)
            {
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    var ray = previewCamera.ScreenPointToRay(mouse.position.ReadValue());
                    if (Physics.Raycast(ray, out var hit, 8f, 1 << SurfacePath.Layer))
                        Plant(hit, -previewCamera.transform.forward);
                }
                if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
                    while (plants.Count > 0) Destroy(plants.Dequeue());
                return;
            }
            if (!ready || !Application.isFocused) return;
            if (hands == null || !hands.running)
            {
                left.Reset(); right.Reset();
                if (Time.unscaledTime < retryTime) return;
                retryTime = Time.unscaledTime + 1;
                SubsystemManager.GetSubsystems(systems);
                hands = systems.Find(s => s.running);
                if (hands == null) { Info("Enable hand tracking"); return; }
            }
            Handle(hands.leftHand, left);
            Handle(hands.rightHand, right);
            if (plants.Count > 0) Info("");
            else if (!hands.leftHand.isTracked && !hands.rightHand.isTracked) Info("Show an open hand");
            else if (left.Armed || right.Armed) Info("Point one index finger within 5 cm of a surface");
            else Info(showingPlanes ? "Planes only  /  Open your hand" : "Room ready  /  Open your hand");
        }

        void Handle(XRHand hand, PlantGesture gesture)
        {
            var pose = PlantGesture.Read(hand, trackingSpace, out var finger);
            gesture.Sample(pose, Time.unscaledDeltaTime);
            if (!gesture.Ready || !SurfacePath.Locate(finger, reach, out var hit)) return;
            if (Plant(hit, -finger.direction)) gesture.Reset();
        }

        public bool Plant(RaycastHit hit, Vector3 preferred)
        {
            var heading = SurfacePath.Heading(hit, preferred, length);
            float phase = (sequence + 1) * 1.73f;
            var main = SurfacePath.Trace(hit, heading, length, phase);
            if (main.Count < 2) return false;
            while (plants.Count >= capacity) Destroy(plants.Dequeue());
            var plant = new GameObject("Sprout " + ++sequence);
            plant.transform.SetParent(transform, false);
            plants.Enqueue(plant);
            var crown = new List<(Vector3 center, float radius)>(40);
            AddShoot(plant, main, 1, 0, crown);

            // Start the lateral shoots on actual, independently verified nodes of the main stem.
            for (int j = 0; j < 3; j++)
            {
                int k = 3 + j * 7;
                if (k + 1 >= main.Count) break;
                Node fork = main[k];
                var tangent = main[k+1].position - fork.position;
                if (!Physics.Raycast(fork.position + fork.normal * .005f, -fork.normal, out var h,
                        .012f, 1 << SurfacePath.Layer) || h.collider != hit.collider) continue;
                float angle = (j % 2 == 0 ? 1 : -1) * (42 + j * 9);
                var dir = Quaternion.AngleAxis(angle, h.normal) * tangent;
                var branch = SurfacePath.Trace(h, dir, length * (.52f - j * .08f), phase + 2 + j);
                if (branch.Count > 1) AddShoot(plant, branch, .68f, fork.length / speed + .12f, crown);
            }
            return true;
        }

        void AddShoot(GameObject plant, List<Node> path, float width, float delay,
                      List<(Vector3 center, float radius)> crown)
        {
            var shoot = new GameObject("Shoot");
            shoot.transform.SetParent(plant.transform, false);
            shoot.AddComponent<Shoot>().Init(path, plantMaterial, speed, width, delay, crown);
        }
    }
}
