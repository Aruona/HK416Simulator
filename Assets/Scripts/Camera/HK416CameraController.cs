using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using HK416Simulator.Core;
using HK416Simulator.Model;
using HK416Simulator.Simulation;

namespace HK416Simulator.CameraCtrl
{
    /// <summary>
    /// Tablet-ergonomic New Input System camera controller supporting 1-finger orbit,
    /// 2-finger pinch zoom & pan, 9 preset detail viewpoints, ADS sight alignment,
    /// recoil impulse, and direct 3D raycast interaction on HK416 parts.
    /// </summary>
    public class HK416CameraController : MonoBehaviour
    {
        public CameraPreset CurrentPreset { get; private set; } = CameraPreset.FullOverview;
        public bool IsADS { get; private set; }
        public PartId SelectedPart { get; private set; } = PartId.None;

        public event Action<PartId> OnPartInspected;

        private UnityEngine.Camera _cam;
        private DeviceAdaptationController _device;
        private HK416Rig _rig;
        private HK416MechanicsController _mechanics;
        private HK416DisassemblyController _disassembly;

        private SimMode _simMode = SimMode.Shoot;

        // Orbit state
        private Vector3 _targetPivot = new Vector3(0.05f, 0.01f, 0f);
        private float _yaw = 180f; // looking from -Z toward ejection port side
        private float _pitch = 10f;
        private float _distance = 0.88f;

        private Vector3 _desiredPivot = new Vector3(0.05f, 0.01f, 0f);
        private float _desiredYaw = 180f;
        private float _desiredPitch = 10f;
        private float _desiredDistance = 0.88f;
        private float _desiredFov = 38.5f;

        private float _recoilKickPitch;
        private float _recoilKickBack;

        // Touch tracking
        private bool _touchDragging;
        private Vector2 _touchStartPos;
        private float _touchStartTime;
        private float _touchMoveTotal;
        private bool _touchStartedOverUI;
        private float _prevPinchDist;
        private Vector2 _prevMidpoint;

        // Mouse tracking
        private bool _mouseDragging;
        private Vector2 _mouseStartPos;
        private float _mouseMoveTotal;
        private bool _mouseStartedOverUI;

        public void Initialize(
            UnityEngine.Camera cam,
            DeviceAdaptationController device,
            HK416Rig rig,
            HK416MechanicsController mechanics,
            HK416DisassemblyController disassembly)
        {
            _cam = cam;
            _device = device;
            _rig = rig;
            _mechanics = mechanics;
            _disassembly = disassembly;

            _cam.nearClipPlane = 0.02f;
            _cam.farClipPlane = 40f;
            _cam.backgroundColor = new Color(0.06f, 0.075f, 0.095f, 1f);
            _cam.clearFlags = CameraClearFlags.SolidColor;

            ApplyPreset(CameraPreset.FullOverview);
            SnapImmediate();
        }

        public void SetSimMode(SimMode mode)
        {
            _simMode = mode;
            if (mode == SimMode.Disassembly)
            {
                IsADS = false;
                ApplyPreset(CameraPreset.WorkbenchTopDown);
            }
            else if (mode == SimMode.Shoot && IsADS)
            {
                ToggleADS(false);
            }
            else if (mode == SimMode.Shoot)
            {
                ApplyPreset(CameraPreset.FullOverview);
            }
        }

        public void AddRecoilKick(float scale)
        {
            _recoilKickPitch += (IsADS ? 0.65f : 1.1f) * scale;
            _recoilKickBack += 0.008f * scale;
        }

        public void ToggleADS(bool? forceState = null)
        {
            bool next = forceState ?? !IsADS;
            IsADS = next;
            if (IsADS)
            {
                bool useHolo = _mechanics != null && _mechanics.HasHoloSight;
                ApplyPreset(useHolo ? CameraPreset.ADS_HoloSight : CameraPreset.ADS_IronSights);
            }
            else
            {
                ApplyPreset(CameraPreset.FullOverview);
            }
        }

        public void ApplyPreset(CameraPreset preset)
        {
            CurrentPreset = preset;
            IsADS = (preset == CameraPreset.ADS_HoloSight || preset == CameraPreset.ADS_IronSights);
            float baseFov = _device != null ? _device.BaseVerticalFov : 39f;

            switch (preset)
            {
                case CameraPreset.ReceiverSelector:
                    _desiredPivot = new Vector3(-0.02f, 0.00f, 0f);
                    _desiredYaw = 158f;
                    _desiredPitch = 14f;
                    _desiredDistance = 0.34f;
                    _desiredFov = baseFov * 0.90f;
                    break;

                case CameraPreset.EjectionPortBCG:
                    _desiredPivot = new Vector3(0.03f, 0.03f, 0f);
                    _desiredYaw = 145f;
                    _desiredPitch = 16f;
                    _desiredDistance = 0.28f;
                    _desiredFov = baseFov * 0.88f;
                    break;

                case CameraPreset.GasPistonSystem:
                    _desiredPivot = new Vector3(0.24f, 0.04f, 0f);
                    _desiredYaw = 160f;
                    _desiredPitch = 14f;
                    _desiredDistance = 0.32f;
                    _desiredFov = baseFov * 0.90f;
                    break;

                case CameraPreset.MuzzleGasBlock:
                    _desiredPivot = new Vector3(0.42f, 0.03f, 0f);
                    _desiredYaw = 142f;
                    _desiredPitch = 12f;
                    _desiredDistance = 0.34f;
                    _desiredFov = baseFov * 0.90f;
                    break;

                case CameraPreset.MagazineAmmo:
                    _desiredPivot = new Vector3(0.05f, -0.09f, 0f);
                    _desiredYaw = 152f;
                    _desiredPitch = 8f;
                    _desiredDistance = 0.36f;
                    _desiredFov = baseFov * 0.92f;
                    break;

                case CameraPreset.ADS_HoloSight:
                    _desiredPivot = new Vector3(0.05f, 0.094f, 0f);
                    _desiredYaw = 90f; // Looking directly along +X from -X buttstock side
                    _desiredPitch = 0.5f;
                    _desiredDistance = 0.25f;
                    _desiredFov = baseFov * 0.72f;
                    break;

                case CameraPreset.ADS_IronSights:
                    _desiredPivot = new Vector3(0.06f, 0.078f, 0f);
                    _desiredYaw = 90f;
                    _desiredPitch = 0.6f;
                    _desiredDistance = 0.28f;
                    _desiredFov = baseFov * 0.72f;
                    break;

                case CameraPreset.WorkbenchTopDown:
                    _desiredPivot = new Vector3(0.02f, -0.06f, 0.02f);
                    _desiredYaw = 180f;
                    _desiredPitch = 46f;
                    _desiredDistance = 0.94f;
                    _desiredFov = baseFov;
                    break;

                case CameraPreset.FullOverview:
                default:
                    _desiredPivot = new Vector3(0.06f, 0.005f, 0f);
                    _desiredYaw = 176f;
                    _desiredPitch = 9f;
                    _desiredDistance = _device != null && _device.IsTabletAspect ? 0.86f : 0.96f;
                    _desiredFov = baseFov;
                    break;
            }
        }

        public void SelectAndHighlightPart(PartId id)
        {
            if (SelectedPart != PartId.None && _rig != null && _rig.PartTags.TryGetValue(SelectedPart, out var oldTag))
                oldTag.SetHighlight(false, Color.clear, 0f);

            SelectedPart = id;
            if (SelectedPart != PartId.None && _rig != null && _rig.PartTags.TryGetValue(SelectedPart, out var newTag))
                newTag.SetHighlight(true, new Color(1.0f, 0.68f, 0.16f, 1f), 0.95f);

            OnPartInspected?.Invoke(id);
        }

        private void SnapImmediate()
        {
            _targetPivot = _desiredPivot;
            _yaw = _desiredYaw;
            _pitch = _desiredPitch;
            _distance = _desiredDistance;
            if (_cam != null) _cam.fieldOfView = _desiredFov;
            UpdateCameraTransform();
        }

        private void Update()
        {
            HandleTouchInput();
            HandleMouseInput();

            float dt = Time.deltaTime;
            _recoilKickPitch = Mathf.Lerp(_recoilKickPitch, 0f, dt * 16f);
            _recoilKickBack = Mathf.Lerp(_recoilKickBack, 0f, dt * 16f);

            _targetPivot = Vector3.Lerp(_targetPivot, _desiredPivot, dt * 10f);
            _yaw = Mathf.LerpAngle(_yaw, _desiredYaw, dt * 10f);
            _pitch = Mathf.Lerp(_pitch, _desiredPitch, dt * 10f);
            _distance = Mathf.Lerp(_distance, _desiredDistance, dt * 10f);

            if (_cam != null)
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, _desiredFov, dt * 10f);

            UpdateCameraTransform();
        }

        private void UpdateCameraTransform()
        {
            if (_cam == null) return;
            Quaternion rot = Quaternion.Euler(_pitch - _recoilKickPitch, _yaw, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -(_distance + _recoilKickBack));
            _cam.transform.position = _targetPivot + offset;
            _cam.transform.rotation = rot;
        }

        private bool IsOverUI(int pointerId)
        {
            if (EventSystem.current == null) return false;
            return pointerId >= 0
                ? EventSystem.current.IsPointerOverGameObject(pointerId)
                : EventSystem.current.IsPointerOverGameObject();
        }

        private void HandleTouchInput()
        {
            var ts = Touchscreen.current;
            if (ts == null) return;

            int activeCount = 0;
            Vector2 p0 = Vector2.zero, d0 = Vector2.zero;
            Vector2 p1 = Vector2.zero;
            int id0 = -1;
            bool p0Began = false, p0Ended = false;

            var touches = ts.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                var phase = t.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.None) continue;

                if (phase == UnityEngine.InputSystem.TouchPhase.Began ||
                    phase == UnityEngine.InputSystem.TouchPhase.Moved ||
                    phase == UnityEngine.InputSystem.TouchPhase.Stationary)
                {
                    if (activeCount == 0)
                    {
                        p0 = t.position.ReadValue();
                        d0 = t.delta.ReadValue();
                        id0 = t.touchId.ReadValue();
                        p0Began = phase == UnityEngine.InputSystem.TouchPhase.Began;
                    }
                    else if (activeCount == 1)
                    {
                        p1 = t.position.ReadValue();
                    }
                    activeCount++;
                }
                else if (phase == UnityEngine.InputSystem.TouchPhase.Ended && activeCount == 0)
                {
                    p0 = t.position.ReadValue();
                    id0 = t.touchId.ReadValue();
                    p0Ended = true;
                }
            }

            if (activeCount == 1)
            {
                if (p0Began)
                {
                    _touchStartedOverUI = IsOverUI(id0);
                    _touchDragging = !_touchStartedOverUI;
                    _touchStartPos = p0;
                    _touchStartTime = Time.unscaledTime;
                    _touchMoveTotal = 0f;
                    _prevPinchDist = 0f;
                }
                else if (_touchDragging)
                {
                    _touchMoveTotal += d0.magnitude;
                    if (!IsADS)
                    {
                        _desiredYaw += d0.x * 0.16f;
                        _desiredPitch = Mathf.Clamp(_desiredPitch - d0.y * 0.14f, -25f, 78f);
                    }
                }
            }
            else if (activeCount >= 2)
            {
                _touchDragging = false;
                float dist = Vector2.Distance(p0, p1);
                Vector2 mid = (p0 + p1) * 0.5f;
                if (_prevPinchDist > 1f && !_touchStartedOverUI && !IsADS)
                {
                    float deltaDist = dist - _prevPinchDist;
                    _desiredDistance = Mathf.Clamp(_desiredDistance - deltaDist * 0.0012f, 0.16f, 1.55f);

                    Vector2 midDelta = mid - _prevMidpoint;
                    Vector3 panRight = _cam.transform.right;
                    Vector3 panUp = _cam.transform.up;
                    _desiredPivot -= (panRight * midDelta.x + panUp * midDelta.y) * (_desiredDistance * 0.0011f);
                    _desiredPivot.x = Mathf.Clamp(_desiredPivot.x, -0.45f, 0.65f);
                    _desiredPivot.y = Mathf.Clamp(_desiredPivot.y, -0.32f, 0.25f);
                    _desiredPivot.z = Mathf.Clamp(_desiredPivot.z, -0.35f, 0.35f);
                }
                _prevPinchDist = dist;
                _prevMidpoint = mid;
            }
            else
            {
                if (p0Ended && _touchDragging && !_touchStartedOverUI)
                {
                    if (_touchMoveTotal < 24f && (Time.unscaledTime - _touchStartTime) < 0.35f)
                        HandleTapAtScreenPos(p0);
                }
                _touchDragging = false;
                _prevPinchDist = 0f;
            }
        }

        private void HandleMouseInput()
        {
            // Also support mouse/trackpad when running in Unity Editor or tablet mouse mode
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed) return;
            var mouse = Mouse.current;
            if (mouse == null) return;

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !IsOverUI(-1) && !IsADS)
            {
                _desiredDistance = Mathf.Clamp(_desiredDistance - scroll * 0.0005f, 0.16f, 1.55f);
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                _mouseStartedOverUI = IsOverUI(-1);
                _mouseDragging = !_mouseStartedOverUI;
                _mouseStartPos = mouse.position.ReadValue();
                _mouseMoveTotal = 0f;
            }
            else if (mouse.leftButton.isPressed && _mouseDragging)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _mouseMoveTotal += delta.magnitude;
                if (!IsADS)
                {
                    _desiredYaw += delta.x * 0.22f;
                    _desiredPitch = Mathf.Clamp(_desiredPitch - delta.y * 0.18f, -25f, 78f);
                }
            }
            else if (mouse.leftButton.wasReleasedThisFrame && _mouseDragging)
            {
                if (_mouseMoveTotal < 10f && !_mouseStartedOverUI)
                    HandleTapAtScreenPos(mouse.position.ReadValue());
                _mouseDragging = false;
            }
        }

        private void HandleTapAtScreenPos(Vector2 screenPos)
        {
            if (_cam == null) return;
            Ray ray = _cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 10f))
            {
                if (_simMode == SimMode.Inspect) SelectAndHighlightPart(PartId.None);
                return;
            }

            var tag = hit.collider.GetComponentInParent<HK416PartTag>();
            if (tag == null) return;

            if (_simMode == SimMode.Inspect)
            {
                SelectAndHighlightPart(tag.partId);
            }
            else if (_simMode == SimMode.Disassembly)
            {
                SelectAndHighlightPart(tag.partId);
                _disassembly?.TryTogglePart(tag.partId);
            }
            else if (_simMode == SimMode.Shoot)
            {
                ActuatePartInShootMode(tag.partId);
            }
        }

        private void ActuatePartInShootMode(PartId id)
        {
            if (_mechanics == null) return;
            switch (id)
            {
                case PartId.FireSelector:
                    _mechanics.CycleFireMode();
                    break;
                case PartId.MagReleaseButton:
                case PartId.Magazine:
                    _mechanics.ToggleMagazineManual();
                    break;
                case PartId.BoltCatchPaddle:
                    _mechanics.PressBoltCatch();
                    break;
                case PartId.ChargingHandle:
                    _mechanics.RackChargingHandle();
                    break;
                case PartId.DustCover:
                    _mechanics.CloseDustCover();
                    break;
                case PartId.ForwardAssist:
                    _mechanics.PressForwardAssist();
                    break;
                case PartId.Buttstock:
                    _mechanics.CycleStockPosition();
                    break;
                case PartId.IronSights:
                    _mechanics.ToggleAttachment(AttachmentSlot.IronSights);
                    break;
                default:
                    SelectAndHighlightPart(id);
                    break;
            }
        }
    }
}