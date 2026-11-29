// Editor-only helper (macOS): the Python bridge launched by Unity inherits Unity's camera
// permission, but its own request does not always make macOS prompt for / list Unity.
// This asks from the Unity process itself, briefly opening the webcam, then releases it
// so the bridge can own the camera. Run it outside Play mode, once.
using UnityEditor;
using UnityEngine;

namespace StudentWork.EditorTools
{
    public static class DigiPhantCameraPermission
    {
        static WebCamTexture probe;
        static double stopAt;

        [MenuItem("DigiPhant/Student/Request Camera Permission For Unity")]
        static void Request()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first, then request camera permission."); return; }
            Debug.Log("DigiPhant: requesting camera permission for Unity... devices: " + WebCamTexture.devices.Length);
            var op = Application.RequestUserAuthorization(UserAuthorization.WebCam);
            op.completed += _ =>
            {
                bool ok = Application.HasUserAuthorization(UserAuthorization.WebCam);
                Debug.Log("DigiPhant: Unity camera authorization = " + ok +
                          (ok ? ". Press Play to start tracking." : ". Enable Unity in System Settings > Privacy & Security > Camera."));
                if (!ok || WebCamTexture.devices.Length == 0) return;
                probe = new WebCamTexture(WebCamTexture.devices[0].name, 320, 240);
                probe.Play();
                stopAt = EditorApplication.timeSinceStartup + 2;
                EditorApplication.update += StopProbe;
            };
        }

        static void StopProbe()
        {
            if (EditorApplication.timeSinceStartup < stopAt) return;
            EditorApplication.update -= StopProbe;
            if (probe != null) { Debug.Log("DigiPhant: webcam opened by Unity (" + probe.deviceName + "), released for the bridge."); probe.Stop(); Object.DestroyImmediate(probe); probe = null; }
        }
    }
}
