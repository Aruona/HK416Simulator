using System;
using UnityEngine;

namespace HK416Simulator.Core
{
    /// <summary>
    /// Adapts refresh rate (up to 144 Hz on OnePlus Pad OPD2513), resolution/FOV for 7:5 tablet vs phone,
    /// rounded-corner safe-area insets, Vulkan/Adreno MSAA quality, and Android tactile haptics.
    /// </summary>
    public class DeviceAdaptationController : MonoBehaviour
    {
        public string DeviceModel { get; private set; } = "Unknown";
        public int ScreenWidth { get; private set; }
        public int ScreenHeight { get; private set; }
        public float AspectRatio { get; private set; } = 1.413f;
        public float ActiveRefreshHz { get; private set; } = 60f;
        public float SmoothedFps { get; private set; } = 60f;
        public float BaseVerticalFov { get; private set; } = 39f;
        public bool IsTabletAspect { get; private set; } = true;
        public bool HapticsEnabled { get; set; } = true;

        // Safe margin in physical pixels accounting for rounded screen corners (e.g., OPD2513 79px radius)
        public RectOffset SafePixelPadding { get; private set; } = new RectOffset(84, 84, 52, 42);

        private float _fpsAccum;
        private int _fpsFrames;
        private float _fpsTimer;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _vibrator;
        private AndroidJavaClass _vibrationEffectClass;
        private int _sdkInt;
        private bool _vibratorInitialized;
#endif

        private void Awake()
        {
            ApplyDisplayAndQuality();
            InitAndroidHaptics();
        }

        public void ApplyDisplayAndQuality()
        {
            DeviceModel = SystemInfo.deviceModel;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            RefreshRate bestRate = Screen.currentResolution.refreshRateRatio;
            var allResolutions = Screen.resolutions;
            for (int i = 0; i < allResolutions.Length; i++)
            {
                if (allResolutions[i].refreshRateRatio.value > bestRate.value)
                    bestRate = allResolutions[i].refreshRateRatio;
            }

            ActiveRefreshHz = bestRate.value > 1.0 ? (float)bestRate.value : 60f;
            if (ActiveRefreshHz > 61f)
            {
                Screen.SetResolution(Screen.width, Screen.height, FullScreenMode.FullScreenWindow, bestRate);
            }

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.Clamp(Mathf.RoundToInt(ActiveRefreshHz), 60, 144);
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.shadowResolution = ShadowResolution.High;

            RecalculateMetrics();
        }

        public void RecalculateMetrics()
        {
            ScreenWidth = Mathf.Max(1, Screen.width);
            ScreenHeight = Mathf.Max(1, Screen.height);
            AspectRatio = (float)ScreenWidth / ScreenHeight;
            IsTabletAspect = AspectRatio <= 1.58f;

            // On 7:5 tablets (e.g., 3392x2400 = 1.413), a tighter vertical FOV ~38.5 deg keeps the 0.88m rifle
            // framed crisply across ~72% of viewport width without cutting off muzzle/buttstock.
            float t = Mathf.InverseLerp(1.33f, 2.15f, AspectRatio);
            BaseVerticalFov = Mathf.Lerp(38.5f, 45.0f, t);

            Rect safe = Screen.safeArea;
            int minCornerPadX = ScreenWidth >= 2400 ? 84 : 36;
            int minCornerPadY = ScreenHeight >= 1800 ? 48 : 24;

            int left = Mathf.Max(minCornerPadX, Mathf.RoundToInt(safe.xMin));
            int right = Mathf.Max(minCornerPadX, Mathf.RoundToInt(ScreenWidth - safe.xMax));
            int bottom = Mathf.Max(minCornerPadY, Mathf.RoundToInt(safe.yMin));
            int top = Mathf.Max(minCornerPadY, Mathf.RoundToInt(ScreenHeight - safe.yMax));

            SafePixelPadding = new RectOffset(left, right, top, bottom);
        }

        private void Update()
        {
            if (Screen.width != ScreenWidth || Screen.height != ScreenHeight)
                RecalculateMetrics();

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
            {
                _fpsAccum += 1f / dt;
                _fpsFrames++;
                _fpsTimer += dt;
                if (_fpsTimer >= 0.35f)
                {
                    SmoothedFps = _fpsAccum / _fpsFrames;
                    _fpsAccum = 0f;
                    _fpsFrames = 0;
                    _fpsTimer = 0f;
                }
            }
        }

        public string GetTelemetryBadge()
        {
            int hz = Mathf.RoundToInt(ActiveRefreshHz);
            int fps = Mathf.RoundToInt(SmoothedFps);
            string tag = DeviceModel.Contains("OPD2513") ? "OPD2513" :
                         (IsTabletAspect ? "Tablet" : "Mobile");
            return $"{tag} · {ScreenWidth}×{ScreenHeight} · {hz}Hz · {fps} FPS";
        }

        private void InitAndroidHaptics()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    _sdkInt = version.GetStatic<int>("SDK_INT");
                }
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity != null)
                    {
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                        if (_sdkInt >= 26)
                            _vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                        _vibratorInitialized = _vibrator != null;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DeviceAdaptation] Haptic init skipped: " + ex.Message);
                _vibratorInitialized = false;
            }
#endif
        }

        public void TriggerHaptic(HapticKind kind)
        {
            if (!HapticsEnabled) return;

            long ms;
            int amp;
            switch (kind)
            {
                case HapticKind.Gunshot:
                    ms = 26; amp = 235; break;
                case HapticKind.SuppressedShot:
                    ms = 16; amp = 145; break;
                case HapticKind.BoltSlam:
                    ms = 22; amp = 190; break;
                case HapticKind.MagClick:
                    ms = 14; amp = 135; break;
                case HapticKind.PinPop:
                    ms = 10; amp = 110; break;
                case HapticKind.SelectorTick:
                    ms = 8; amp = 95; break;
                case HapticKind.DryFire:
                default:
                    ms = 7; amp = 80; break;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_vibratorInitialized || _vibrator == null) return;
            try
            {
                if (_sdkInt >= 26 && _vibrationEffectClass != null)
                {
                    using (var effect = _vibrationEffectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amp))
                    {
                        _vibrator.Call("vibrate", effect);
                    }
                }
                else
                {
                    _vibrator.Call("vibrate", ms);
                }
            }
            catch
            {
                // Ignore vibration failure on devices without vibrator hardware
            }
#endif
        }
    }
}