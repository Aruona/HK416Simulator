using System;
using System.Collections.Generic;
using UnityEngine;
using HK416Simulator.Core;
using HK416Simulator.Model;

namespace HK416Simulator.Simulation
{
    /// <summary>
    /// Manages full 12-stage authentic HK416A5 field-strip & BCG detail-strip with physical
    /// lock-dependency validation, workbench mat placement, continuous 0..100% exploded view,
    /// guided step-by-step hints, and timed disassembly quiz mode.
    /// </summary>
    public class HK416DisassemblyController : MonoBehaviour
    {
        public bool QuizMode { get; private set; }
        public float ExplodedAmount { get; private set; }
        public int QuizErrors { get; private set; }
        public float QuizElapsedSec { get; private set; }
        public bool QuizCompleted { get; private set; }

        public bool HasRemovedParts => _removed.Count > 0;
        public bool IsReadyToOperate => _removed.Count == 0;

        public event Action<string> OnHintToast;
        public event Action OnDisassemblyStateChanged;

        private static readonly PartId[] GuidedOrder =
        {
            PartId.Magazine,
            PartId.RearTakedownPin,
            PartId.FrontPivotPin,
            PartId.UpperReceiver,
            PartId.ChargingHandle,
            PartId.BoltCarrier,
            PartId.FiringPinRetainingPin,
            PartId.FiringPin,
            PartId.CamPin,
            PartId.BoltHead,
            PartId.HandguardBolt,
            PartId.QuadRailHandguard,
            PartId.PistonReturnSpring,
            PartId.OperatingRod,
            PartId.GasPiston,
            PartId.BufferWeight,
            PartId.RecoilSpring,
            PartId.Buttstock
        };

        private readonly HashSet<PartId> _removed = new HashSet<PartId>();
        private HK416Rig _rig;
        private HK416AudioController _audio;
        private DeviceAdaptationController _device;
        private HK416MechanicsController _mechanics;

        private float _upperHingeAngle;

        public void Initialize(
            HK416Rig rig,
            HK416AudioController audioCtrl,
            DeviceAdaptationController device,
            HK416MechanicsController mechanics)
        {
            _rig = rig;
            _audio = audioCtrl;
            _device = device;
            _mechanics = mechanics;
        }

        public bool IsRemoved(PartId id) => _removed.Contains(id);

        public int RemovedCount => _removed.Count;
        public int TotalStrippableCount => GuidedOrder.Length;

        public PartId GetNextGuidedPart()
        {
            for (int i = 0; i < GuidedOrder.Length; i++)
            {
                if (!_removed.Contains(GuidedOrder[i]))
                    return GuidedOrder[i];
            }
            return PartId.None;
        }

        public void SetQuizMode(bool enabled)
        {
            QuizMode = enabled;
            QuizErrors = 0;
            QuizElapsedSec = 0f;
            QuizCompleted = false;
            if (enabled) ReassembleAll();
            OnDisassemblyStateChanged?.Invoke();
        }

        public void SetExplodedAmount(float amount)
        {
            ExplodedAmount = Mathf.Clamp01(amount);
            if (_rig == null || HasRemovedParts) return;

            foreach (var kv in _rig.PartTags)
            {
                var meta = HK416Constants.GetPart(kv.Key);
                if (meta == null) continue;
                HK416PartTag tag = kv.Value;
                if (tag == null) continue;

                tag.transform.localPosition = tag.assembledLocalPos + meta.explodedOffset * ExplodedAmount;
                tag.transform.localRotation = tag.assembledLocalRot;
            }
        }

        public bool TryTogglePart(PartId id)
        {
            if (id == PartId.None) return false;
            var meta = HK416Constants.GetPart(id);
            if (meta == null || !meta.removable)
            {
                OnHintToast?.Invoke($"[{meta?.cnName ?? id.ToString()}] 为基准承力/不可拆解结构件");
                return false;
            }

            if (_removed.Contains(id))
            {
                return TryReinstallPart(id, meta);
            }
            else
            {
                return TryRemovePart(id, meta);
            }
        }

        private bool TryRemovePart(PartId id, PartMetadata meta)
        {
            // Special safety check for Rear Takedown Pin: require SAFE or empty magwell
            if (id == PartId.RearTakedownPin && _mechanics != null && _mechanics.CurrentFireMode != FireMode.Safe && !_removed.Contains(PartId.Magazine))
            {
                RegisterMistake(meta.lockHintCn);
                return false;
            }

            // Check mechanical prerequisite dependencies
            if (meta.prerequisites != null)
            {
                for (int i = 0; i < meta.prerequisites.Length; i++)
                {
                    PartId req = meta.prerequisites[i];
                    // External attachments only block if currently active on gun
                    if (IsAttachmentInactive(req)) continue;

                    if (!_removed.Contains(req))
                    {
                        RegisterMistake(string.IsNullOrEmpty(meta.lockHintCn)
                            ? $"需先拆下前置零件: {HK416Constants.GetPart(req)?.cnName}"
                            : meta.lockHintCn);
                        return false;
                    }
                }
            }

            // Execute detachment onto workbench mat
            _removed.Add(id);
            MovePartToWorkbench(id, meta);

            if (id == PartId.Magazine && _mechanics != null)
                _mechanics.SetDisassemblyLockState(false);

            bool isPin = id == PartId.RearTakedownPin || id == PartId.FrontPivotPin || id == PartId.FiringPinRetainingPin;
            _audio.Play(isPin ? SfxType.PinPop : SfxType.PartDetach, 0.88f, 0.05f, false);
            _device.TriggerHaptic(isPin ? HapticKind.PinPop : HapticKind.MagClick);

            OnHintToast?.Invoke($"已拆下: {meta.cnName}");
            if (_removed.Count >= GuidedOrder.Length && QuizMode)
            {
                QuizCompleted = true;
                OnHintToast?.Invoke($"考核完成！耗时 {QuizElapsedSec:F1} 秒 · 错误 {QuizErrors} 次");
            }
            OnDisassemblyStateChanged?.Invoke();
            return true;
        }

        private bool TryReinstallPart(PartId id, PartMetadata meta)
        {
            // Cannot reinstall inner part if outer locking part is already put back in first, or wait:
            // Actually reverse order: allow reinstalling as long as parent assembly is present or return to assembledParent!
            _removed.Remove(id);
            RestorePartToGun(id);

            if (id == PartId.Magazine && _mechanics != null)
                _mechanics.SetDisassemblyLockState(true);

            _audio.Play(SfxType.PartAttach, 0.88f, 0.05f, false);
            _device.TriggerHaptic(HapticKind.MagClick);
            OnHintToast?.Invoke($"已装回: {meta.cnName}");
            OnDisassemblyStateChanged?.Invoke();
            return true;
        }

        private bool IsAttachmentInactive(PartId req)
        {
            if (_mechanics == null) return false;
            switch (req)
            {
                case PartId.Suppressor: return !_mechanics.HasSuppressor;
                case PartId.HoloSightEXPS3: return !_mechanics.HasHoloSight;
                case PartId.PEQ15Laser: return !_mechanics.HasPEQ15;
                case PartId.VerticalForegrip: return !_mechanics.HasForegrip;
                default: return false;
            }
        }

        private void RegisterMistake(string hint)
        {
            if (QuizMode && !QuizCompleted)
                QuizErrors++;
            _audio.Play(SfxType.DryFire, 0.55f, 0.04f, false);
            _device.TriggerHaptic(HapticKind.DryFire);
            OnHintToast?.Invoke(hint);
            OnDisassemblyStateChanged?.Invoke();
        }

        public void AutoNextStep()
        {
            ExplodedAmount = 0f;
            if (_mechanics != null && _mechanics.CurrentFireMode != FireMode.Safe)
                _mechanics.SetFireMode(FireMode.Safe);

            PartId next = GetNextGuidedPart();
            if (next != PartId.None)
            {
                TryTogglePart(next);
            }
            else
            {
                OnHintToast?.Invoke("全枪核心组件已全部拆解完毕！");
            }
        }

        public void ReassembleAll()
        {
            ExplodedAmount = 0f;
            var toRestore = new List<PartId>(_removed);
            _removed.Clear();
            for (int i = 0; i < toRestore.Count; i++)
                RestorePartToGun(toRestore[i]);

            foreach (var kv in _rig.PartTags)
            {
                var tag = kv.Value;
                if (tag == null) continue;
                tag.transform.SetParent(tag.assembledParent, false);
                tag.transform.localPosition = tag.assembledLocalPos;
                tag.transform.localRotation = tag.assembledLocalRot;
                tag.transform.localScale = Vector3.one;
            }

            if (_rig.UpperHingePivot != null)
                _rig.UpperHingePivot.localRotation = Quaternion.identity;

            if (_mechanics != null)
            {
                _mechanics.SetDisassemblyLockState(true);
                _mechanics.ApplyAttachmentVisibility();
            }

            _audio?.Play(SfxType.BoltRelease, 0.8f, 0.04f, false);
            OnHintToast?.Invoke("全枪已一键复原组装完毕");
            OnDisassemblyStateChanged?.Invoke();
        }

        private void MovePartToWorkbench(PartId id, PartMetadata meta)
        {
            if (!_rig.PartTags.TryGetValue(id, out var tag) || tag == null) return;
            tag.transform.SetParent(_rig.WeaponRoot, true);
            tag.transform.localPosition = meta.workbenchLocalPos;
            tag.transform.localRotation = Quaternion.Euler(meta.workbenchLocalEuler);
        }

        private void RestorePartToGun(PartId id)
        {
            if (!_rig.PartTags.TryGetValue(id, out var tag) || tag == null) return;
            tag.transform.SetParent(tag.assembledParent, false);
            tag.transform.localPosition = tag.assembledLocalPos;
            tag.transform.localRotation = tag.assembledLocalRot;
        }

        private void Update()
        {
            if (QuizMode && !QuizCompleted && _removed.Count > 0)
                QuizElapsedSec += Time.deltaTime;

            if (_rig == null || _rig.UpperHingePivot == null) return;

            // Authentic HK416 receiver hinge open when RearTakedownPin is removed & FrontPivotPin is still in!
            bool hingedOpen = _removed.Contains(PartId.RearTakedownPin)
                              && !_removed.Contains(PartId.FrontPivotPin)
                              && !_removed.Contains(PartId.UpperReceiver);
            float targetHinge = hingedOpen ? 30f : 0f;
            _upperHingeAngle = Mathf.Lerp(_upperHingeAngle, targetHinge, Time.deltaTime * 10f);
            _rig.UpperHingePivot.localRotation = Quaternion.Euler(0f, 0f, _upperHingeAngle);
        }
    }
}