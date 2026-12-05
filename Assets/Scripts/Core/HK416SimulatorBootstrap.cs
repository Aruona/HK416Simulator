using UnityEngine;
using HK416Simulator.CameraCtrl;
using HK416Simulator.Model;
using HK416Simulator.Simulation;
using HK416Simulator.UI;

namespace HK416Simulator.Core
{
    /// <summary>
    /// Entry-point MonoBehaviour placed in Main.unity. Builds the complete HK416A5 procedural rig,
    /// studio lighting, device adaptation, mechanics, disassembly, camera, and tactical HUD.
    /// </summary>
    public class HK416SimulatorBootstrap : MonoBehaviour
    {
        private void Start()
        {
            // 1. Device adaptation (OnePlus OPD2513 144Hz / 7:5 FOV / rounded corners / haptics)
            var device = gameObject.AddComponent<DeviceAdaptationController>();

            // 2. Ensure Main Camera & Studio Lighting exist
            UnityEngine.Camera mainCam = UnityEngine.Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<UnityEngine.Camera>();
                camGo.AddComponent<AudioListener>();
            }
            SetupStudioLights();

            // 3. Build complete HK416A5 3D Rig + Gunsmith Workbench
            HK416Rig rig = HK416ModelBuilder.BuildCompleteRig(transform);

            // 4. Simulation subsystems
            var audioCtrl = gameObject.AddComponent<HK416AudioController>();
            var casings = gameObject.AddComponent<HK416BrassCasing>();
            casings.Initialize(rig, audioCtrl);

            var disassembly = gameObject.AddComponent<HK416DisassemblyController>();
            var mechanics = gameObject.AddComponent<HK416MechanicsController>();

            disassembly.Initialize(rig, audioCtrl, device, mechanics);
            mechanics.Initialize(rig, audioCtrl, casings, device, disassembly);

            // 5. Camera controller
            var camCtrl = gameObject.AddComponent<HK416CameraController>();
            camCtrl.Initialize(mainCam, device, rig, mechanics, disassembly);
            mechanics.OnCameraRecoilKick += camCtrl.AddRecoilKick;

            // 6. Tablet Tactical HUD
            var hud = gameObject.AddComponent<HK416HUDController>();
            hud.Initialize(device, mechanics, disassembly, camCtrl, audioCtrl);

            Debug.Log("[HK416Simulator] Bootstrap complete -> " + device.GetTelemetryBadge());
        }

        private void SetupStudioLights()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.27f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.16f, 0.20f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.07f, 0.09f);

            var fillGo = new GameObject("StudioFillLight");
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.rotation = Quaternion.Euler(35f, -135f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.75f, 0.85f, 1.0f);
            fill.intensity = 0.55f;
            fill.shadows = LightShadows.None;
        }
    }
}