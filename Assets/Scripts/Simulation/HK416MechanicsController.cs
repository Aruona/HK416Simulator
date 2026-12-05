using System;
using System.Collections;
using UnityEngine;
using HK416Simulator.Core;
using HK416Simulator.Model;

namespace HK416Simulator.Simulation
{
    /// <summary>
    /// Simulates authentic HK416A5 operating mechanics: 3-position ambidextrous selector,
    /// 850 RPM short-stroke gas piston + op-rod + BCG cycle, bolt catch lockback,
    /// tactical (30+1) & empty reloads, press-check, forward-assist jam clear,
    /// 6-position buttstock, flip-up sights, attachments, and PEQ-15 laser beam.
    /// </summary>
    public class HK416MechanicsController : MonoBehaviour
    {
        public FireMode CurrentFireMode { get; private set; } = FireMode.Semi;
        public FinishStyle CurrentFinish { get; private set; } = FinishStyle.TwoTone;
        public int MagAmmo { get; private set; } = HK416Constants.MagCapacity;
        public bool MagazineInserted { get; private set; } = true;
        public bool ChamberLoaded { get; private set; } = true;
        public bool BoltLockedBack { get; private set; }
        public bool BoltInBattery { get; private set; } = true;
        public bool HammerCocked { get; private set; } = true;
        public bool DustCoverClosed { get; private set; } = true;
        public bool IsReloading { get; private set; }
        public int StockPosition { get; private set; } = 3; // 1..6
        public float SlowMoScale { get; private set; } = 1.0f;
        public float XRayAmount { get; private set; }
        public bool WindowMagEnabled { get; private set; } = true;

        // Attachment toggles
        public bool HasSuppressor { get; private set; }
        public bool HasHoloSight { get; private set; } = true;
        public bool HasPEQ15 { get; private set; } = true;
        public bool LaserBeamOn { get; private set; } = true;
        public bool HasForegrip { get; private set; } = true;
        public bool IronSightsUp { get; private set; }

        public event Action<string> OnStatusMessage;
        public event Action<float> OnCameraRecoilKick;

        private HK416Rig _rig;
        private HK416AudioController _audio;
        private HK416BrassCasing _casings;
        private DeviceAdaptationController _device;
        private HK416DisassemblyController _disassembly;

        private bool _triggerHeld;
        private bool _semiShotConsumed;
        private float _fireCooldown;

        // Animated mechanical state (0..1 or meters)
        private float _boltTravel;          // 0 = battery, 1 = fully back (-0.092m)
        private float _boltVel;
        private float _pistonStroke;        // 0..1 short-stroke gas piston & op-rod pulse
        private float _chargingHandlePull;  // 0..1
        private float _triggerPull;         // 0..1
        private float _hammerAngle;         // 0 = upright (fired), -68 = cocked
        private float _dustCoverAngle;      // 0 = closed, 95 = open
        private float _selectorAngle;       // 0 = Safe, 90 = Semi, 180 = Auto
        private float _boltCatchTilt;       // 0 = rest, 18 = engaged
        private float _forwardAssistPush;   // 0..1
        private float _magInsertOffset;     // 0 = seated, -0.22 = dropped
        private float _flashTimer;
        private float _smokeTimer;
        private Vector3 _recoilPosOffset;
        private Vector3 _recoilRotOffset;
        private float _pressCheckTimer;

        public void Initialize(
            HK416Rig rig,
            HK416AudioController audioCtrl,
            HK416BrassCasing casings,
            DeviceAdaptationController device,
            HK416DisassemblyController disassembly)
        {
            _rig = rig;
            _audio = audioCtrl;
            _casings = casings;
            _device = device;
            _disassembly = disassembly;

            _hammerAngle = -68f;
            _selectorAngle = 90f;
            HK416ModelBuilder.SetWindowMagazine(_rig, WindowMagEnabled);
            ApplyAttachmentVisibility();
            UpdateMagazineVisuals();
        }

        public void SetDisassemblyLockState(bool magPresent)
        {
            MagazineInserted = magPresent;
            if (!magPresent) _magInsertOffset = 0f;
        }

        public void SetTriggerHeld(bool held)
        {
            if (held && !_triggerHeld)
                _semiShotConsumed = false;
            _triggerHeld = held;
        }

        public void CycleFireMode()
        {
            int next = ((int)CurrentFireMode + 1) % 3;
            SetFireMode((FireMode)next);
        }

        public void SetFireMode(FireMode mode)
        {
            if (CurrentFireMode == mode) return;
            CurrentFireMode = mode;
            _audio.Play(SfxType.SelectorClick, 0.85f, 0.05f, false);
            _device.TriggerHaptic(HapticKind.SelectorTick);

            string modeName = mode == FireMode.Safe ? "保险 (SAFE)" :
                              mode == FireMode.Semi ? "半自动单发 (SEMI)" : "全自动 850RPM (AUTO)";
            OnStatusMessage?.Invoke("快慢机已切换至: " + modeName);
        }

        public void SetFinish(FinishStyle finish)
        {
            CurrentFinish = finish;
            HK416ModelBuilder.ApplyFinish(_rig, finish);
        }

        public void SetXRay(float amount)
        {
            XRayAmount = Mathf.Clamp01(amount);
            HK416ModelBuilder.SetXRayCutaway(_rig, XRayAmount);
        }

        public void SetSlowMo(float scale)
        {
            SlowMoScale = Mathf.Clamp(scale, 0.05f, 1.0f);
            _audio.SlowMoTimeScale = SlowMoScale;
            _casings.SetTimeScale(SlowMoScale);
        }

        public void ToggleWindowMagazine()
        {
            WindowMagEnabled = !WindowMagEnabled;
            HK416ModelBuilder.SetWindowMagazine(_rig, WindowMagEnabled);
            OnStatusMessage?.Invoke(WindowMagEnabled ? "已切换透明视窗弹匣" : "已切换钢制标准弹匣");
        }

        public void CycleStockPosition()
        {
            StockPosition = (StockPosition % HK416Constants.MaxStockPositions) + 1;
            _audio.Play(SfxType.PinPop, 0.65f, 0.05f, false);
            _device.TriggerHaptic(HapticKind.PinPop);
            OnStatusMessage?.Invoke($"伸缩枪托已调至第 {StockPosition}/6 档");
        }

        public void ToggleAttachment(AttachmentSlot slot)
        {
            if (_disassembly != null && _disassembly.HasRemovedParts)
            {
                OnStatusMessage?.Invoke("请先复原枪械零件后再切换战术配件");
                return;
            }

            switch (slot)
            {
                case AttachmentSlot.Suppressor:
                    HasSuppressor = !HasSuppressor;
                    break;
                case AttachmentSlot.HoloSightEXPS3:
                    HasHoloSight = !HasHoloSight;
                    break;
                case AttachmentSlot.PEQ15Laser:
                    HasPEQ15 = !HasPEQ15;
                    break;
                case AttachmentSlot.VerticalForegrip:
                    HasForegrip = !HasForegrip;
                    break;
                case AttachmentSlot.IronSights:
                    IronSightsUp = !IronSightsUp;
                    break;
            }
            _audio.Play(HasSuppressor || HasHoloSight ? SfxType.PartAttach : SfxType.PartDetach, 0.78f, 0.05f, false);
            _device.TriggerHaptic(HapticKind.MagClick);
            ApplyAttachmentVisibility();
        }

        public void ToggleLaserBeam()
        {
            if (!HasPEQ15)
            {
                HasPEQ15 = true;
                ApplyAttachmentVisibility();
            }
            LaserBeamOn = !LaserBeamOn;
            _audio.Play(SfxType.SelectorClick, 0.55f, 0.03f, false);
            OnStatusMessage?.Invoke(LaserBeamOn ? "PEQ-15 红色战术激光开启" : "PEQ-15 激光关闭");
        }

        public void ApplyAttachmentVisibility()
        {
            if (_rig.Suppressor != null && !IsPartDetached(PartId.Suppressor))
                _rig.Suppressor.gameObject.SetActive(HasSuppressor);
            if (_rig.HoloSightEXPS3 != null && !IsPartDetached(PartId.HoloSightEXPS3))
                _rig.HoloSightEXPS3.gameObject.SetActive(HasHoloSight);
            if (_rig.PEQ15Laser != null && !IsPartDetached(PartId.PEQ15Laser))
                _rig.PEQ15Laser.gameObject.SetActive(HasPEQ15);
            if (_rig.VerticalForegrip != null && !IsPartDetached(PartId.VerticalForegrip))
                _rig.VerticalForegrip.gameObject.SetActive(HasForegrip);
        }

        private bool IsPartDetached(PartId id)
        {
            return _disassembly != null && _disassembly.IsRemoved(id);
        }

        public void CloseDustCover()
        {
            if (DustCoverClosed) return;
            DustCoverClosed = true;
            _audio.Play(SfxType.SelectorClick, 0.7f, 0.04f, false);
            _device.TriggerHaptic(HapticKind.SelectorTick);
            OnStatusMessage?.Invoke("防尘盖已合上");
        }

        public void PressForwardAssist()
        {
            if (!CanOperateAction()) return;
            _forwardAssistPush = 1.0f;
            _audio.Play(SfxType.BoltRelease, 0.65f, 0.06f, false);
            _device.TriggerHaptic(HapticKind.PinPop);

            if (!BoltInBattery && !BoltLockedBack)
            {
                BoltInBattery = true;
                _boltTravel = 0f;
                OnStatusMessage?.Invoke("按压助推器：枪机已强行推入闭锁到位！");
            }
            else
            {
                OnStatusMessage?.Invoke("按压枪机助推器确认闭锁");
            }
        }

        public void TriggerOutOfBatteryMalfunction()
        {
            if (!CanOperateAction()) return;
            if (BoltLockedBack || !ChamberLoaded)
            {
                OnStatusMessage?.Invoke("请先上膛一发子弹后再演练未闭锁故障");
                return;
            }
            BoltInBattery = false;
            _boltTravel = 0.16f;
            OnStatusMessage?.Invoke("模拟积碳未闭锁故障：请按「助推器」或「拉机柄」排障");
        }

        public void PressBoltCatch()
        {
            if (!CanOperateAction()) return;

            if (BoltLockedBack)
            {
                ReleaseBoltCatch();
            }
            else
            {
                // Manually lock bolt back if charging handle pulled or user taps catch
                BoltLockedBack = true;
                BoltInBattery = false;
                _boltTravel = 0.92f;
                DustCoverClosed = false;
                _audio.Play(SfxType.PinPop, 0.75f, 0.05f, false);
                _device.TriggerHaptic(HapticKind.PinPop);
                OnStatusMessage?.Invoke("已手动锁定空仓挂机");
            }
        }

        private void ReleaseBoltCatch()
        {
            BoltLockedBack = false;
            _boltTravel = 0.92f;
            _boltVel = -14.5f;
            DustCoverClosed = false;
            _audio.Play(SfxType.BoltRelease, 0.95f, 0.04f, true);
            _device.TriggerHaptic(HapticKind.BoltSlam);

            if (!ChamberLoaded && MagazineInserted && MagAmmo > 0)
            {
                MagAmmo--;
                ChamberLoaded = true;
                UpdateMagazineVisuals();
                OnStatusMessage?.Invoke("拍下空仓挂机钮：枪机复进推弹上膛完成");
            }
            else
            {
                OnStatusMessage?.Invoke("枪机复进闭锁");
            }
            BoltInBattery = true;
            HammerCocked = true;
        }

        public void RackChargingHandle()
        {
            if (!CanOperateAction()) return;
            StopCoroutine(nameof(RackRoutine));
            StartCoroutine(RackRoutine());
        }

        public void PressCheckChamber()
        {
            if (!CanOperateAction()) return;
            if (BoltLockedBack)
            {
                OnStatusMessage?.Invoke(ChamberLoaded ? "膛内有弹" : "空膛（已挂机）");
                return;
            }
            DustCoverClosed = false;
            _pressCheckTimer = 1.15f;
            _audio.Play(SfxType.BoltPull, 0.55f, 0.03f, false);
            OnStatusMessage?.Invoke(ChamberLoaded ? "轻拉验枪：膛内有实弹（铜壳可见）" : "轻拉验枪：膛内无弹");
        }

        public void StartReload()
        {
            if (!CanOperateAction() || IsReloading) return;
            StartCoroutine(ReloadRoutine());
        }

        public void ToggleMagazineManual()
        {
            if (!CanOperateAction() || IsReloading) return;
            if (MagazineInserted)
            {
                MagazineInserted = false;
                _magInsertOffset = -0.22f;
                _audio.Play(SfxType.MagOut, 0.9f, 0.04f, false);
                _device.TriggerHaptic(HapticKind.MagClick);
                OnStatusMessage?.Invoke("弹匣已卸下");
            }
            else
            {
                MagazineInserted = true;
                MagAmmo = HK416Constants.MagCapacity;
                _magInsertOffset = 0f;
                UpdateMagazineVisuals();
                _audio.Play(SfxType.MagIn, 0.95f, 0.04f, false);
                _device.TriggerHaptic(HapticKind.MagClick);
                OnStatusMessage?.Invoke($"已装入满弹匣 ({MagAmmo}/{HK416Constants.MagCapacity})");
            }
        }

        private bool CanOperateAction()
        {
            if (_disassembly != null && !_disassembly.IsReadyToOperate)
            {
                OnStatusMessage?.Invoke("部分核心零件处于拆解状态，请先复原再操作");
                return false;
            }
            return true;
        }

        private IEnumerator RackRoutine()
        {
            _audio.Play(SfxType.BoltPull, 0.9f, 0.03f, true);
            _device.TriggerHaptic(HapticKind.PinPop);
            DustCoverClosed = false;

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime * 6.5f * SlowMoScale;
                _chargingHandlePull = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
                _boltTravel = Mathf.Max(_boltTravel, _chargingHandlePull * 0.96f);
                yield return null;
            }

            // Eject existing live round if chambered
            if (ChamberLoaded)
            {
                ChamberLoaded = false;
                EjectCasing(true);
            }

            BoltLockedBack = false;
            HammerCocked = true;
            _audio.Play(SfxType.BoltRelease, 0.95f, 0.04f, true);
            _device.TriggerHaptic(HapticKind.BoltSlam);

            if (MagazineInserted && MagAmmo > 0)
            {
                MagAmmo--;
                ChamberLoaded = true;
                UpdateMagazineVisuals();
            }
            BoltInBattery = true;

            t = 1f;
            while (t > 0f)
            {
                t -= Time.deltaTime * 9.5f * SlowMoScale;
                _chargingHandlePull = Mathf.Clamp01(t);
                _boltTravel = Mathf.Clamp01(t * 0.96f);
                yield return null;
            }
            _chargingHandlePull = 0f;
            _boltTravel = 0f;
            OnStatusMessage?.Invoke(ChamberLoaded ? "拉动拉机柄：已推弹上膛待击发" : "拉动拉机柄：清枪完成（空膛）");
        }

        private IEnumerator ReloadRoutine()
        {
            IsReloading = true;
            bool tacticalReload = ChamberLoaded;

            // 1. Drop current magazine
            if (MagazineInserted)
            {
                _audio.Play(SfxType.MagOut, 0.92f, 0.04f, true);
                _device.TriggerHaptic(HapticKind.MagClick);
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime * 4.5f;
                    _magInsertOffset = Mathf.Lerp(0f, -0.24f, t);
                    yield return null;
                }
                MagazineInserted = false;
                yield return new WaitForSeconds(0.14f);
            }

            // 2. Insert fresh 30rd magazine
            MagAmmo = HK416Constants.MagCapacity;
            UpdateMagazineVisuals();
            MagazineInserted = true;
            float ins = 0f;
            while (ins < 1f)
            {
                ins += Time.deltaTime * 4.8f;
                _magInsertOffset = Mathf.Lerp(-0.24f, 0f, ins);
                yield return null;
            }
            _magInsertOffset = 0f;
            _audio.Play(SfxType.MagIn, 0.96f, 0.03f, true);
            _device.TriggerHaptic(HapticKind.MagClick);

            // 3. If empty reload (bolt locked back or empty chamber), slam bolt catch!
            if (!tacticalReload)
            {
                yield return new WaitForSeconds(0.16f);
                if (BoltLockedBack)
                {
                    ReleaseBoltCatch();
                }
                else
                {
                    IsReloading = false;
                    yield return RackRoutine();
                    yield break;
                }
            }
            else
            {
                OnStatusMessage?.Invoke($"战术换弹完成：30+1 发 ({MagAmmo}+1)");
            }

            IsReloading = false;
        }

        private void Update()
        {
            float simDt = Time.deltaTime * SlowMoScale;

            if (_fireCooldown > 0f)
                _fireCooldown -= simDt;

            if (_triggerHeld && !IsReloading)
            {
                if (CurrentFireMode == FireMode.Safe)
                {
                    if (!_semiShotConsumed)
                    {
                        _semiShotConsumed = true;
                        _triggerPull = 0.25f;
                        OnStatusMessage?.Invoke("当前处于保险 (SAFE) 状态，无法扣下扳机");
                    }
                }
                else if (CurrentFireMode == FireMode.Semi)
                {
                    if (!_semiShotConsumed && _fireCooldown <= 0f)
                    {
                        _semiShotConsumed = true;
                        TryFireSingleRound();
                    }
                }
                else if (CurrentFireMode == FireMode.Auto)
                {
                    if (_fireCooldown <= 0f)
                        TryFireSingleRound();
                }
            }

            UpdateKinematics(simDt, Time.deltaTime);
            UpdateLaserSight();
        }

        private void TryFireSingleRound()
        {
            if (!CanOperateAction())
            {
                _semiShotConsumed = true;
                return;
            }

            _triggerPull = 1.0f;

            if (BoltLockedBack || !BoltInBattery)
            {
                _audio.Play(SfxType.DryFire, 0.65f, 0.05f, true);
                _device.TriggerHaptic(HapticKind.DryFire);
                _fireCooldown = 0.18f;
                if (!BoltInBattery && !BoltLockedBack)
                    OnStatusMessage?.Invoke("枪机未闭锁到位！请按「助推器」强行闭锁");
                return;
            }

            if (!ChamberLoaded || !HammerCocked)
            {
                HammerCocked = false;
                _hammerAngle = 0f;
                _audio.Play(SfxType.DryFire, 0.85f, 0.04f, true);
                _device.TriggerHaptic(HapticKind.DryFire);
                _fireCooldown = 0.16f;
                if (!ChamberLoaded)
                    OnStatusMessage?.Invoke("空仓/空膛！请换弹或拉动拉机柄上膛");
                return;
            }

            // Fire live 5.56x45mm NATO round!
            _fireCooldown = HK416Constants.ShotInterval;
            ChamberLoaded = false;
            DustCoverClosed = false;

            // Hammer drops and immediately gets recocked by BCG rearward stroke
            _hammerAngle = 0f;
            _pistonStroke = 1.0f;
            _boltTravel = 0.04f;
            _boltVel = 22.0f;

            // Sound + Haptic
            _audio.Play(HasSuppressor ? SfxType.ShotSuppressed : SfxType.ShotUnsuppressed, 1.0f, 0.03f, true);
            _device.TriggerHaptic(HasSuppressor ? HapticKind.SuppressedShot : HapticKind.Gunshot);

            // Recoil impulse
            float kickScale = HasSuppressor ? 0.72f : 1.0f;
            if (HasForegrip) kickScale *= 0.84f;
            _recoilPosOffset += new Vector3(-0.022f, 0.004f, 0f) * kickScale;
            _recoilRotOffset += new Vector3(
                UnityEngine.Random.Range(-0.9f, 0.9f),
                UnityEngine.Random.Range(-0.7f, 0.7f),
                UnityEngine.Random.Range(2.1f, 3.3f)) * kickScale;
            OnCameraRecoilKick?.Invoke(kickScale);

            // Muzzle flash & smoke
            if (_rig.MuzzleFlashGroup != null)
            {
                Transform anchor = HasSuppressor ? _rig.SuppressorMuzzleAnchor : _rig.StandardMuzzleAnchor;
                _rig.MuzzleFlashGroup.position = anchor.position;
                _rig.MuzzleFlashGroup.rotation = anchor.rotation * Quaternion.Euler(UnityEngine.Random.Range(0f, 360f), 0f, 0f);
                _rig.MuzzleFlashGroup.localScale = HasSuppressor ? Vector3.one * 0.28f : Vector3.one * UnityEngine.Random.Range(0.9f, 1.25f);
                _rig.MuzzleFlashGroup.gameObject.SetActive(true);
                _flashTimer = HasSuppressor ? 0.022f : 0.042f;
            }
            if (_rig.MuzzleSmokePuff != null)
            {
                Transform anchor = HasSuppressor ? _rig.SuppressorMuzzleAnchor : _rig.StandardMuzzleAnchor;
                _rig.MuzzleSmokePuff.position = anchor.position;
                _rig.MuzzleSmokePuff.localScale = Vector3.one * 0.035f;
                _rig.MuzzleSmokePuff.gameObject.SetActive(true);
                _smokeTimer = 0.28f;
            }

            // Eject brass casing
            EjectCasing(false);

            // Strip next round from magazine or lock bolt back on last round!
            if (MagazineInserted && MagAmmo > 0)
            {
                MagAmmo--;
                ChamberLoaded = true;
                UpdateMagazineVisuals();
                BoltLockedBack = false;
            }
            else
            {
                BoltLockedBack = true;
                BoltInBattery = false;
                OnStatusMessage?.Invoke("末发空仓挂机！请换入满弹匣并拍下挂机解脱钮");
            }
            HammerCocked = true;
        }

        private void EjectCasing(bool liveRound)
        {
            if (_casings == null || _rig.EjectionPortTransform == null) return;
            Transform ej = _rig.EjectionPortTransform;
            _casings.SpawnEjected(ej.position, ej.rotation, -ej.forward, ej.up, ej.right, liveRound);
        }

        private void UpdateMagazineVisuals()
        {
            if (_rig == null) return;
            float fillRatio = Mathf.Clamp01((float)MagAmmo / HK416Constants.MagCapacity);
            if (_rig.MagazineFollower != null)
                _rig.MagazineFollower.localPosition = new Vector3(0f, Mathf.Lerp(-0.165f, -0.015f, fillRatio), 0f);

            int visibleCount = Mathf.CeilToInt(fillRatio * _rig.VisibleMagRounds.Count);
            for (int i = 0; i < _rig.VisibleMagRounds.Count; i++)
            {
                if (_rig.VisibleMagRounds[i] != null)
                    _rig.VisibleMagRounds[i].gameObject.SetActive(i < visibleCount);
            }
        }

        private void UpdateKinematics(float simDt, float uiDt)
        {
            if (_rig == null) return;

            // Disassembly mode owns transforms when parts are removed or exploded
            if (_disassembly != null && (_disassembly.HasRemovedParts || _disassembly.ExplodedAmount > 0.01f))
                return;

            // Flash & smoke timers
            if (_flashTimer > 0f)
            {
                _flashTimer -= simDt;
                if (_flashTimer <= 0f && _rig.MuzzleFlashGroup != null)
                    _rig.MuzzleFlashGroup.gameObject.SetActive(false);
            }
            if (_smokeTimer > 0f && _rig.MuzzleSmokePuff != null)
            {
                _smokeTimer -= simDt;
                _rig.MuzzleSmokePuff.position += Vector3.up * (0.28f * simDt);
                _rig.MuzzleSmokePuff.localScale += Vector3.one * (0.22f * simDt);
                if (_smokeTimer <= 0f)
                    _rig.MuzzleSmokePuff.gameObject.SetActive(false);
            }

            // Bolt carrier spring dynamics
            if (_pressCheckTimer > 0f)
            {
                _pressCheckTimer -= simDt;
                _boltTravel = Mathf.Lerp(_boltTravel, 0.28f, simDt * 18f);
                _chargingHandlePull = Mathf.Lerp(_chargingHandlePull, 0.28f, simDt * 18f);
                if (_pressCheckTimer <= 0f)
                {
                    _boltTravel = 0f;
                    _chargingHandlePull = 0f;
                }
            }
            else if (BoltLockedBack)
            {
                _boltTravel = Mathf.Lerp(_boltTravel, 0.90f, simDt * 24f);
                _boltVel = 0f;
            }
            else if (!BoltInBattery)
            {
                _boltTravel = Mathf.Lerp(_boltTravel, 0.16f, simDt * 20f);
                _boltVel = 0f;
            }
            else if (_chargingHandlePull < 0.01f)
            {
                // Spring return to battery
                _boltTravel += _boltVel * simDt;
                if (_boltTravel >= 1.0f)
                {
                    _boltTravel = 1.0f;
                    _boltVel = -20.5f;
                }
                else if (_boltTravel > 0.001f)
                {
                    _boltVel -= 480f * simDt;
                }
                if (_boltTravel <= 0f)
                {
                    _boltTravel = 0f;
                    _boltVel = 0f;
                }
            }

            // Short-stroke gas piston & op-rod pulse
            _pistonStroke = Mathf.MoveTowards(_pistonStroke, 0f, simDt * 18f);

            // Trigger, hammer, dust cover, selector, bolt catch, forward assist
            _triggerPull = Mathf.MoveTowards(_triggerPull, _triggerHeld ? 0.65f : 0f, simDt * 16f);
            float targetHammer = HammerCocked ? -68f : 0f;
            _hammerAngle = Mathf.Lerp(_hammerAngle, targetHammer, simDt * 35f);
            float targetDust = DustCoverClosed ? 0f : -95f;
            _dustCoverAngle = Mathf.Lerp(_dustCoverAngle, targetDust, simDt * 26f);
            float targetSelector = CurrentFireMode == FireMode.Safe ? 0f : (CurrentFireMode == FireMode.Semi ? -90f : -180f);
            _selectorAngle = Mathf.Lerp(_selectorAngle, targetSelector, uiDt * 20f);
            _boltCatchTilt = Mathf.Lerp(_boltCatchTilt, BoltLockedBack ? 16f : 0f, simDt * 25f);
            _forwardAssistPush = Mathf.MoveTowards(_forwardAssistPush, 0f, simDt * 10f);

            // Recoil spring recovery
            _recoilPosOffset = Vector3.Lerp(_recoilPosOffset, Vector3.zero, simDt * 18f);
            _recoilRotOffset = Vector3.Lerp(_recoilRotOffset, Vector3.zero, simDt * 16f);
            _rig.RecoilPivot.localPosition = _recoilPosOffset;
            _rig.RecoilPivot.localRotation = Quaternion.Euler(_recoilRotOffset);

            // Apply transforms to weapon parts
            var bcgTag = _rig.BoltCarrier.GetComponent<HK416PartTag>();
            float bcgStroke = _boltTravel * 0.092f;
            _rig.BoltCarrier.localPosition = bcgTag.assembledLocalPos + new Vector3(-bcgStroke, 0f, 0f);

            // Rotating 7-lug bolt head twists 25 deg as it unlocks in first 15% of travel
            float unlockT = Mathf.Clamp01(_boltTravel / 0.15f);
            _rig.BoltHead.localRotation = Quaternion.Euler(unlockT * 25.7f, 0f, 0f);

            // Buffer weight & recoil spring compress in sync with BCG!
            var bufTag = _rig.BufferWeight.GetComponent<HK416PartTag>();
            _rig.BufferWeight.localPosition = bufTag.assembledLocalPos + new Vector3(-bcgStroke, 0f, 0f);
            var springTag = _rig.RecoilSpring.GetComponent<HK416PartTag>();
            float springScaleX = Mathf.Lerp(1.0f, 0.42f, _boltTravel);
            _rig.RecoilSpring.localScale = new Vector3(springScaleX, 1f, 1f);
            _rig.RecoilSpring.localPosition = springTag.assembledLocalPos + new Vector3(-bcgStroke * 0.45f, 0f, 0f);

            // Short-stroke gas piston & op-rod (moves 15mm rearward)
            float pistonBack = _pistonStroke * 0.016f;
            var gpTag = _rig.GasPiston.GetComponent<HK416PartTag>();
            var opTag = _rig.OperatingRod.GetComponent<HK416PartTag>();
            var psTag = _rig.PistonReturnSpring.GetComponent<HK416PartTag>();
            _rig.GasPiston.localPosition = gpTag.assembledLocalPos + new Vector3(-pistonBack * 0.7f, 0f, 0f);
            _rig.OperatingRod.localPosition = opTag.assembledLocalPos + new Vector3(-pistonBack, 0f, 0f);
            _rig.PistonReturnSpring.localScale = new Vector3(Mathf.Lerp(1f, 0.72f, _pistonStroke), 1f, 1f);

            // Charging handle
            var chTag = _rig.ChargingHandle.GetComponent<HK416PartTag>();
            _rig.ChargingHandle.localPosition = chTag.assembledLocalPos + new Vector3(-_chargingHandlePull * 0.092f, 0f, 0f);

            // Controls & internals
            _rig.Trigger.localRotation = Quaternion.Euler(0f, 0f, _triggerPull * 18f);
            _rig.InternalHammer.localRotation = Quaternion.Euler(0f, 0f, _hammerAngle);
            _rig.DustCover.localRotation = Quaternion.Euler(_dustCoverAngle, 0f, 0f);
            _rig.FireSelectorLeft.localRotation = Quaternion.Euler(0f, 0f, _selectorAngle);
            _rig.FireSelectorRight.localRotation = Quaternion.Euler(0f, 0f, _selectorAngle);
            _rig.BoltCatchPaddle.localRotation = Quaternion.Euler(_boltCatchTilt, 0f, 0f);
            var faTag = _rig.ForwardAssist.GetComponent<HK416PartTag>();
            _rig.ForwardAssist.localPosition = faTag.assembledLocalPos + new Vector3(_forwardAssistPush * 0.010f, 0f, -_forwardAssistPush * 0.003f);

            // Magazine & chambered round
            _rig.MagazineRoot.gameObject.SetActive(MagazineInserted || _magInsertOffset > -0.21f);
            var magTag = _rig.MagazineRoot.GetComponent<HK416PartTag>();
            _rig.MagazineRoot.localPosition = magTag.assembledLocalPos + new Vector3(0f, _magInsertOffset, 0f);

            if (_rig.ChamberedRound != null)
                _rig.ChamberedRound.gameObject.SetActive(ChamberLoaded);

            // 6-Position Buttstock
            var stockTag = _rig.Buttstock.GetComponent<HK416PartTag>();
            float stockExtend = (StockPosition - 1) * -0.017f;
            _rig.Buttstock.localPosition = stockTag.assembledLocalPos + new Vector3(stockExtend, 0f, 0f);

            // Flip-up Iron Sights
            float ironAngle = IronSightsUp ? 0f : -90f;
            _rig.IronSightFrontPivot.localRotation = Quaternion.Lerp(
                _rig.IronSightFrontPivot.localRotation, Quaternion.Euler(0f, 0f, ironAngle), uiDt * 14f);
            _rig.IronSightRearPivot.localRotation = Quaternion.Lerp(
                _rig.IronSightRearPivot.localRotation, Quaternion.Euler(0f, 0f, -ironAngle), uiDt * 14f);
        }

        private void UpdateLaserSight()
        {
            if (_rig.LaserBeam == null || _rig.LaserDot == null) return;
            bool show = HasPEQ15 && LaserBeamOn && !IsPartDetached(PartId.PEQ15Laser) && _rig.PEQ15Laser.gameObject.activeInHierarchy;
            _rig.LaserBeam.enabled = show;
            _rig.LaserDot.gameObject.SetActive(show);
            if (!show) return;

            Vector3 origin = _rig.LaserBeam.transform.position;
            Vector3 dir = _rig.WeaponRoot.right;
            Vector3 end = origin + dir * 3.5f;
            _rig.LaserBeam.SetPosition(0, origin);
            _rig.LaserBeam.SetPosition(1, end);
            _rig.LaserDot.position = end;
        }
    }
}