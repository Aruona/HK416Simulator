using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using HK416Simulator.CameraCtrl;
using HK416Simulator.Core;
using HK416Simulator.Model;
using HK416Simulator.Simulation;

namespace HK416Simulator.UI
{
    /// <summary>
    /// Programmatic high-DPI tactical tablet HUD adapted for 7:5 OnePlus Pad OPD2513
    /// (3392x2400 @ 144Hz, 79px rounded-corner safe insets) and Chinese CJK font rendering.
    /// </summary>
    public class HK416HUDController : MonoBehaviour
    {
        private DeviceAdaptationController _device;
        private HK416MechanicsController _mechanics;
        private HK416DisassemblyController _disassembly;
        private HK416CameraController _cameraCtrl;
        private HK416AudioController _audio;

        private SimMode _currentMode = SimMode.Shoot;
        private Font _font;
        private Sprite _panelSprite;

        private RectTransform _safeContainer;
        private readonly Dictionary<SimMode, Button> _modeButtons = new Dictionary<SimMode, Button>();

        private GameObject _panelShoot;
        private GameObject _panelInspect;
        private GameObject _panelDisassembly;
        private GameObject _panelAttachments;

        // Live labels & dynamic widgets
        private Text _telemetryText;
        private Text _toastText;
        private CanvasGroup _toastGroup;
        private float _toastTimer;

        private Text _ammoBigText;
        private Text _weaponStateText;
        private Text _fireModeBtnText;
        private Text _stockBtnText;
        private Text _adsBtnText;
        private Text _soundBtnText;
        private Text _hapticBtnText;
        private Text _xrayQuickBtnText;
        private Text _slowMoQuickBtnText;

        // Inspect mode detail card
        private GameObject _partCardGo;
        private Text _partCardTitle;
        private Text _partCardSub;
        private Text _partCardMat;
        private Text _partCardDesc;
        private Slider _inspectXRaySlider;

        // Disassembly mode widgets
        private Text _disasmGuideText;
        private Text _disasmStatsText;
        private Text _quizToggleText;
        private Slider _explodedSlider;

        // Attachments button labels
        private readonly Dictionary<AttachmentSlot, Text> _attachBtnTexts = new Dictionary<AttachmentSlot, Text>();
        private Text _laserBtnText;
        private Text _winMagBtnText;

        private static readonly Color ColBgDark = new Color(0.065f, 0.075f, 0.095f, 0.86f);
        private static readonly Color ColBtnNormal = new Color(0.14f, 0.165f, 0.205f, 0.92f);
        private static readonly Color ColBtnAccent = new Color(0.84f, 0.49f, 0.12f, 0.96f);
        private static readonly Color ColBtnFire = new Color(0.76f, 0.18f, 0.14f, 0.96f);
        private static readonly Color ColBtnActive = new Color(0.16f, 0.52f, 0.72f, 0.95f);
        private static readonly Color ColTextMain = new Color(0.94f, 0.96f, 0.98f, 1f);
        private static readonly Color ColTextDim = new Color(0.68f, 0.74f, 0.82f, 1f);
        private static readonly Color ColTextGold = new Color(0.98f, 0.76f, 0.28f, 1f);

        public void Initialize(
            DeviceAdaptationController device,
            HK416MechanicsController mechanics,
            HK416DisassemblyController disassembly,
            HK416CameraController cameraCtrl,
            HK416AudioController audioCtrl)
        {
            _device = device;
            _mechanics = mechanics;
            _disassembly = disassembly;
            _cameraCtrl = cameraCtrl;
            _audio = audioCtrl;

            _font = LoadBestFont();
            _panelSprite = HK416ProceduralTextures.GetRoundedPanelSprite();

            EnsureEventSystem();
            BuildCanvasHierarchy();

            _mechanics.OnStatusMessage += ShowToast;
            _disassembly.OnHintToast += ShowToast;
            _disassembly.OnDisassemblyStateChanged += RefreshDisassemblyUI;
            _cameraCtrl.OnPartInspected += OnPartInspected;

            SwitchMode(SimMode.Shoot);
            ShowToast("HK416A5 模拟器就绪 · 单指旋转 / 双指缩放 / 点击零件直接交互");
        }

        private Font LoadBestFont()
        {
            string[] candidates =
            {
                "NotoSansCJK-Regular",
                "Noto Sans CJK SC",
                "NotoSansSC-Regular",
                "PingFang SC",
                "DroidSansFallback",
                "Roboto"
            };
            Font f = Font.CreateDynamicFontFromOSFont(candidates, 26);
            if (f == null)
                f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f;
        }

        private void EnsureEventSystem()
        {
            var es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }
            else if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("HK416_HUD_Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1696f, 1200f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Safe area container respecting rounded screen corners
            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            _safeContainer = safeGo.AddComponent<RectTransform>();
            _safeContainer.anchorMin = Vector2.zero;
            _safeContainer.anchorMax = Vector2.one;
            ApplySafePadding();

            BuildTopBar(_safeContainer);
            BuildToastBanner(_safeContainer);

            _panelShoot = BuildShootPanel(_safeContainer);
            _panelInspect = BuildInspectPanel(_safeContainer);
            _panelDisassembly = BuildDisassemblyPanel(_safeContainer);
            _panelAttachments = BuildAttachmentsPanel(_safeContainer);
        }

        private void ApplySafePadding()
        {
            if (_safeContainer == null || _device == null) return;
            float scaleX = 1696f / Mathf.Max(1, _device.ScreenWidth);
            float scaleY = 1200f / Mathf.Max(1, _device.ScreenHeight);
            RectOffset pad = _device.SafePixelPadding;
            _safeContainer.offsetMin = new Vector2(pad.left * scaleX, pad.bottom * scaleY);
            _safeContainer.offsetMax = new Vector2(-pad.right * scaleX, -pad.top * scaleY);
        }

        private void BuildTopBar(RectTransform parent)
        {
            var bar = CreatePanel(parent, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 68f), ColBgDark);

            // Title badge left
            CreateLabel(bar, "Title", "HK416A5 · 5.56×45mm NATO", 24, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.28f, 1f), new Vector2(18f, 0f), new Vector2(0f, 0f));

            // 4 Mode tabs center
            var tabNames = new[]
            {
                (SimMode.Shoot, "射击操作"),
                (SimMode.Inspect, "细节查看"),
                (SimMode.Disassembly, "深度拆解"),
                (SimMode.Attachments, "战术配件")
            };
            float startX = 0.28f;
            float width = 0.105f;
            for (int i = 0; i < tabNames.Length; i++)
            {
                SimMode m = tabNames[i].Item1;
                string label = tabNames[i].Item2;
                float x0 = startX + i * (width + 0.008f);
                var btn = CreateAnchorButton(bar, "Tab_" + m, label, 21, ColBtnNormal, ColTextMain,
                    new Vector2(x0, 0.12f), new Vector2(x0 + width, 0.88f), () => SwitchMode(m));
                _modeButtons[m] = btn;
            }

            // Sound, Haptic, Telemetry right
            var soundBtn = CreateAnchorButton(bar, "BtnSound", "音效:开", 18, ColBtnNormal, ColTextMain,
                new Vector2(0.735f, 0.14f), new Vector2(0.805f, 0.86f), ToggleSound);
            _soundBtnText = soundBtn.GetComponentInChildren<Text>();

            var hapBtn = CreateAnchorButton(bar, "BtnHaptic", "震感:开", 18, ColBtnNormal, ColTextMain,
                new Vector2(0.812f, 0.14f), new Vector2(0.882f, 0.86f), ToggleHaptic);
            _hapticBtnText = hapBtn.GetComponentInChildren<Text>();

            _telemetryText = CreateLabel(bar, "Telemetry", "144Hz", 16, FontStyle.Normal, ColTextDim, TextAnchor.MiddleRight,
                new Vector2(0.885f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(-14f, 0f));
        }

        private void BuildToastBanner(RectTransform parent)
        {
            var toast = CreatePanel(parent, "ToastBanner", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -80f), new Vector2(760f, 44f), new Color(0.08f, 0.10f, 0.14f, 0.92f));
            _toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.blocksRaycasts = false;
            _toastGroup.alpha = 0f;
            _toastText = CreateLabel(toast, "ToastText", "", 19, FontStyle.Bold, ColTextGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f));
        }

        private GameObject BuildShootPanel(RectTransform parent)
        {
            var root = CreateStretchPanel(parent, "PanelShoot");

            // Bottom-Center Live Ammo & Status Gauge
            var ammoCard = CreatePanel(root, "AmmoGauge", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 8f), new Vector2(460f, 108f), ColBgDark);
            _ammoBigText = CreateLabel(ammoCard, "AmmoBig", "30 + 1", 40, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.25f), new Vector2(0.45f, 0.95f), new Vector2(20f, 0f), Vector2.zero);
            _weaponStateText = CreateLabel(ammoCard, "WeaponState", "半自动 · 闭锁待击 · 弹匣已装", 18, FontStyle.Normal, ColTextMain, TextAnchor.MiddleLeft,
                new Vector2(0.44f, 0.08f), new Vector2(0.98f, 0.94f), Vector2.zero, new Vector2(-12f, 0f));

            // Left Quick Controls (View / X-Ray / SlowMo / Malfunction Drill)
            var leftCol = CreatePanel(root, "ShootLeftCol", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, -15f), new Vector2(188f, 460f), ColBgDark);

            var adsBtn = CreateSizedButton(leftCol, "BtnADS", "开镜瞄准 ADS", 19, ColBtnNormal,
                new Vector2(94f, -42f), new Vector2(166f, 54f), () =>
                {
                    _cameraCtrl.ToggleADS();
                    _adsBtnText.text = _cameraCtrl.IsADS ? "退出瞄准 ADS" : "开镜瞄准 ADS";
                });
            _adsBtnText = adsBtn.GetComponentInChildren<Text>();

            var xrayQuick = CreateSizedButton(leftCol, "BtnQuickXRay", "透视内构:关", 19, ColBtnNormal,
                new Vector2(94f, -108f), new Vector2(166f, 54f), () =>
                {
                    float next = _mechanics.XRayAmount > 0.1f ? 0f : 0.85f;
                    _mechanics.SetXRay(next);
                    _xrayQuickBtnText.text = next > 0.1f ? "透视内构:开" : "透视内构:关";
                });
            _xrayQuickBtnText = xrayQuick.GetComponentInChildren<Text>();

            var slowQuick = CreateSizedButton(leftCol, "BtnQuickSlow", "射速时间:1.0×", 19, ColBtnNormal,
                new Vector2(94f, -174f), new Vector2(166f, 54f), CycleSlowMoQuick);
            _slowMoQuickBtnText = slowQuick.GetComponentInChildren<Text>();

            var stockBtn = CreateSizedButton(leftCol, "BtnStock", "枪托档位:3/6", 19, ColBtnNormal,
                new Vector2(94f, -240f), new Vector2(166f, 54f), () =>
                {
                    _mechanics.CycleStockPosition();
                    _stockBtnText.text = $"枪托档位:{_mechanics.StockPosition}/6";
                });
            _stockBtnText = stockBtn.GetComponentInChildren<Text>();

            CreateSizedButton(leftCol, "BtnDustCover", "合上防尘盖", 19, ColBtnNormal,
                new Vector2(94f, -306f), new Vector2(166f, 54f), () => _mechanics.CloseDustCover());

            CreateSizedButton(leftCol, "BtnJamDrill", "模拟未闭锁故障", 18, new Color(0.32f, 0.22f, 0.14f, 0.95f),
                new Vector2(94f, -372f), new Vector2(166f, 54f), () => _mechanics.TriggerOutOfBatteryMalfunction());

            CreateSizedButton(leftCol, "BtnResetCam", "重置全景视角", 18, ColBtnNormal,
                new Vector2(94f, -430f), new Vector2(166f, 44f), () => _cameraCtrl.ApplyPreset(CameraPreset.FullOverview));

            // Right Ergonomic Firing & Manipulation Cluster
            var rightCol = CreatePanel(root, "ShootRightCol", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-8f, 8f), new Vector2(276f, 540f), ColBgDark);

            // Big Hold-to-Fire Trigger Button
            var fireBtn = CreateSizedButton(rightCol, "BtnFire", "开火 FIRE\n(长按连发)", 24, ColBtnFire,
                new Vector2(138f, -72f), new Vector2(246f, 118f), null);
            var trig = fireBtn.gameObject.AddComponent<EventTrigger>();
            var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            downEntry.callback.AddListener(_ => _mechanics.SetTriggerHeld(true));
            var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            upEntry.callback.AddListener(_ => _mechanics.SetTriggerHeld(false));
            var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ => _mechanics.SetTriggerHeld(false));
            trig.triggers.Add(downEntry);
            trig.triggers.Add(upEntry);
            trig.triggers.Add(exitEntry);

            var selBtn = CreateSizedButton(rightCol, "BtnSelector", "快慢机: SEMI", 20, ColBtnAccent,
                new Vector2(138f, -168f), new Vector2(246f, 58f), () => _mechanics.CycleFireMode());
            _fireModeBtnText = selBtn.GetComponentInChildren<Text>();

            CreateSizedButton(rightCol, "BtnReload", "战术/空仓换弹", 20, ColBtnActive,
                new Vector2(138f, -236f), new Vector2(246f, 58f), () => _mechanics.StartReload());

            CreateSizedButton(rightCol, "BtnBoltCatch", "空仓解脱 (拍大饼)", 19, ColBtnNormal,
                new Vector2(138f, -304f), new Vector2(246f, 56f), () => _mechanics.PressBoltCatch());

            CreateSizedButton(rightCol, "BtnRackCH", "拉机柄上膛/清枪", 19, ColBtnNormal,
                new Vector2(138f, -370f), new Vector2(246f, 56f), () => _mechanics.RackChargingHandle());

            CreateSizedButton(rightCol, "BtnPressCheck", "轻拉验枪", 18, ColBtnNormal,
                new Vector2(74f, -438f), new Vector2(118f, 54f), () => _mechanics.PressCheckChamber());

            CreateSizedButton(rightCol, "BtnFwdAssist", "枪机助推器", 18, ColBtnNormal,
                new Vector2(202f, -438f), new Vector2(118f, 54f), () => _mechanics.PressForwardAssist());

            CreateSizedButton(rightCol, "BtnMagToggle", "手动卸/装弹匣", 18, ColBtnNormal,
                new Vector2(138f, -502f), new Vector2(246f, 50f), () => _mechanics.ToggleMagazineManual());

            return root.gameObject;
        }

        private GameObject BuildInspectPanel(RectTransform parent)
        {
            var root = CreateStretchPanel(parent, "PanelInspect");

            var leftPanel = CreatePanel(root, "InspectLeft", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, -24f), new Vector2(268f, 680f), ColBgDark);

            CreateLabel(leftPanel, "CamHeader", "细节特写机位", 20, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -34f), new Vector2(-16f, -6f));

            var presets = new[]
            {
                (CameraPreset.FullOverview, "全枪标准视图"),
                (CameraPreset.ReceiverSelector, "机匣与双边快慢机"),
                (CameraPreset.EjectionPortBCG, "抛壳窗与枪机框(BCG)"),
                (CameraPreset.GasPistonSystem, "HK416 短行程活塞导气"),
                (CameraPreset.MuzzleGasBlock, "枪口消焰器与导气箍"),
                (CameraPreset.MagazineAmmo, "5.56mm 弹匣与供弹"),
                (CameraPreset.ADS_HoloSight, "全息瞄具目视对齐")
            };
            for (int i = 0; i < presets.Length; i++)
            {
                var p = presets[i].Item1;
                CreateSizedButton(leftPanel, "Preset_" + p, presets[i].Item2, 18, ColBtnNormal,
                    new Vector2(134f, -66f - i * 48f), new Vector2(238f, 42f), () => _cameraCtrl.ApplyPreset(p));
            }

            // X-Ray Slider
            CreateLabel(leftPanel, "XRayLbl", "机匣透视剖切 (X-Ray)", 18, FontStyle.Bold, ColTextMain, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -432f), new Vector2(-16f, -404f));
            _inspectXRaySlider = CreateSlider(leftPanel, "XRaySlider", new Vector2(134f, -456f), new Vector2(236f, 30f),
                v => _mechanics.SetXRay(v));

            // Slow-Mo buttons
            CreateLabel(leftPanel, "SlowLbl", "动作慢放倍率", 18, FontStyle.Bold, ColTextMain, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -504f), new Vector2(-16f, -478f));
            CreateSizedButton(leftPanel, "Slow1", "1.0×", 17, ColBtnNormal, new Vector2(54f, -530f), new Vector2(72f, 40f), () => _mechanics.SetSlowMo(1f));
            CreateSizedButton(leftPanel, "Slow025", "0.25×", 17, ColBtnNormal, new Vector2(134f, -530f), new Vector2(72f, 40f), () => _mechanics.SetSlowMo(0.25f));
            CreateSizedButton(leftPanel, "Slow005", "0.05×", 17, ColBtnNormal, new Vector2(214f, -530f), new Vector2(72f, 40f), () => _mechanics.SetSlowMo(0.05f));

            // Finish selector
            CreateLabel(leftPanel, "FinishLbl", "表面涂层涂装", 18, FontStyle.Bold, ColTextMain, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -582f), new Vector2(-16f, -556f));
            CreateSizedButton(leftPanel, "FinBlack", "经典黑", 16, ColBtnNormal, new Vector2(54f, -610f), new Vector2(74f, 42f), () => _mechanics.SetFinish(FinishStyle.MatteBlack));
            CreateSizedButton(leftPanel, "FinFDE", "RAL8000", 16, ColBtnNormal, new Vector2(134f, -610f), new Vector2(76f, 42f), () => _mechanics.SetFinish(FinishStyle.RAL8000_FDE));
            CreateSizedButton(leftPanel, "FinTwo", "战术双色", 16, ColBtnNormal, new Vector2(214f, -610f), new Vector2(74f, 42f), () => _mechanics.SetFinish(FinishStyle.TwoTone));

            // Right Floating Part Inspection Card
            var card = CreatePanel(root, "PartDetailCard", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-8f, -20f), new Vector2(360f, 350f), ColBgDark);
            _partCardGo = card.gameObject;
            _partCardTitle = CreateLabel(card, "PartTitle", "点击枪械任意零件查看详情", 24, FontStyle.Bold, ColTextGold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -52f), new Vector2(-18f, -14f));
            _partCardSub = CreateLabel(card, "PartEn", "Tap any 3D component to inspect", 17, FontStyle.Italic, ColTextDim, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -82f), new Vector2(-18f, -54f));
            _partCardMat = CreateLabel(card, "PartMat", "材质工艺: 7075-T6 铝合金 / 冷锻钢", 18, FontStyle.Bold, new Color(0.48f, 0.85f, 1f), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -138f), new Vector2(-18f, -92f));
            _partCardDesc = CreateLabel(card, "PartDesc", "支持双指捏合放大到微距特写，配合左侧 X-Ray 透视滑块观察内部短行程导气活塞、闭锁枪机头、击锤与复进簧机构。", 19, FontStyle.Normal, ColTextMain, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 18f), new Vector2(-18f, -148f));

            return root.gameObject;
        }

        private GameObject BuildDisassemblyPanel(RectTransform parent)
        {
            var root = CreateStretchPanel(parent, "PanelDisassembly");

            // Left Disassembly Guide & Controls
            var panel = CreatePanel(root, "DisasmPanel", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, -24f), new Vector2(310f, 520f), ColBgDark);

            CreateLabel(panel, "DisasmTitle", "HK416A5 不完全拆解与细拆", 20, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-16f, -8f));

            _disasmStatsText = CreateLabel(panel, "DisasmStats", "已拆解零件: 0 / 18", 18, FontStyle.Bold, ColTextMain, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -72f), new Vector2(-16f, -42f));

            _disasmGuideText = CreateLabel(panel, "DisasmGuide", "下一步引导: 点击枪械「30发弹匣」拆下，或点击下方自动下一步。", 18, FontStyle.Normal, new Color(0.68f, 0.90f, 1f), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -158f), new Vector2(-16f, -78f));

            CreateLabel(panel, "ExplodeLbl", "全枪爆炸视图 (Exploded View)", 18, FontStyle.Bold, ColTextMain, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -198f), new Vector2(-16f, -168f));
            _explodedSlider = CreateSlider(panel, "ExplodeSlider", new Vector2(155f, -222f), new Vector2(274f, 30f),
                v => _disassembly.SetExplodedAmount(v));

            CreateSizedButton(panel, "BtnAutoStep", "自动拆解下一步", 19, ColBtnActive,
                new Vector2(155f, -280f), new Vector2(274f, 52f), () => _disassembly.AutoNextStep());

            CreateSizedButton(panel, "BtnReassemble", "一键复原组装", 19, ColBtnAccent,
                new Vector2(155f, -342f), new Vector2(274f, 52f), () =>
                {
                    _explodedSlider.SetValueWithoutNotify(0f);
                    _disassembly.ReassembleAll();
                });

            var quizBtn = CreateSizedButton(panel, "BtnQuizMode", "当前: 引导教学模式", 18, ColBtnNormal,
                new Vector2(155f, -404f), new Vector2(274f, 50f), () =>
                {
                    _explodedSlider.SetValueWithoutNotify(0f);
                    _disassembly.SetQuizMode(!_disassembly.QuizMode);
                });
            _quizToggleText = quizBtn.GetComponentInChildren<Text>();

            CreateSizedButton(panel, "BtnTopBench", "工作台俯视视角", 18, ColBtnNormal,
                new Vector2(155f, -464f), new Vector2(274f, 46f), () => _cameraCtrl.ApplyPreset(CameraPreset.WorkbenchTopDown));

            return root.gameObject;
        }

        private GameObject BuildAttachmentsPanel(RectTransform parent)
        {
            var root = CreateStretchPanel(parent, "PanelAttachments");

            var panel = CreatePanel(root, "AttachPanel", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, -24f), new Vector2(290f, 490f), ColBgDark);

            CreateLabel(panel, "AttachHeader", "战术导轨与模块配件", 20, FontStyle.Bold, ColTextGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-16f, -8f));

            var slots = new[]
            {
                (AttachmentSlot.HoloSightEXPS3, "EOTech EXPS3 全息瞄具"),
                (AttachmentSlot.Suppressor, "SOCOM556 战术消音器"),
                (AttachmentSlot.PEQ15Laser, "AN/PEQ-15 激光器"),
                (AttachmentSlot.VerticalForegrip, "TangoDown 垂直前握把"),
                (AttachmentSlot.IronSights, "折叠机械瞄具立起/放倒")
            };

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i].Item1;
                var btn = CreateSizedButton(panel, "Att_" + slot, slots[i].Item2, 18, ColBtnNormal,
                    new Vector2(145f, -72f - i * 58f), new Vector2(256f, 48f), () =>
                    {
                        _mechanics.ToggleAttachment(slot);
                        RefreshAttachmentUI();
                    });
                _attachBtnTexts[slot] = btn.GetComponentInChildren<Text>();
            }

            var laserBtn = CreateSizedButton(panel, "AttLaserBeam", "红色激光束: 开", 18, ColBtnActive,
                new Vector2(145f, -366f), new Vector2(256f, 48f), () =>
                {
                    _mechanics.ToggleLaserBeam();
                    RefreshAttachmentUI();
                });
            _laserBtnText = laserBtn.GetComponentInChildren<Text>();

            var winBtn = CreateSizedButton(panel, "AttWinMag", "透明视窗弹匣: 开", 18, ColBtnActive,
                new Vector2(145f, -424f), new Vector2(256f, 48f), () =>
                {
                    _mechanics.ToggleWindowMagazine();
                    RefreshAttachmentUI();
                });
            _winMagBtnText = winBtn.GetComponentInChildren<Text>();

            return root.gameObject;
        }

        public void SwitchMode(SimMode mode)
        {
            _currentMode = mode;
            _panelShoot.SetActive(mode == SimMode.Shoot);
            _panelInspect.SetActive(mode == SimMode.Inspect);
            _panelDisassembly.SetActive(mode == SimMode.Disassembly);
            _panelAttachments.SetActive(mode == SimMode.Attachments);

            foreach (var kv in _modeButtons)
            {
                var img = kv.Value.GetComponent<Image>();
                if (img != null)
                    img.color = kv.Key == mode ? ColBtnAccent : ColBtnNormal;
            }

            _cameraCtrl.SetSimMode(mode);
            RefreshDisassemblyUI();
            RefreshAttachmentUI();
        }

        private void CycleSlowMoQuick()
        {
            float next = _mechanics.SlowMoScale > 0.5f ? 0.25f : (_mechanics.SlowMoScale > 0.1f ? 0.05f : 1.0f);
            _mechanics.SetSlowMo(next);
            _slowMoQuickBtnText.text = $"射速时间:{next:0.##}×";
        }

        private void ToggleSound()
        {
            _audio.Muted = !_audio.Muted;
            _soundBtnText.text = _audio.Muted ? "音效:关" : "音效:开";
        }

        private void ToggleHaptic()
        {
            _device.HapticsEnabled = !_device.HapticsEnabled;
            _hapticBtnText.text = _device.HapticsEnabled ? "震感:开" : "震感:关";
        }

        private void OnPartInspected(PartId id)
        {
            if (id == PartId.None) return;
            var meta = HK416Constants.GetPart(id);
            if (meta == null) return;
            _partCardTitle.text = meta.cnName;
            _partCardSub.text = meta.enName;
            _partCardMat.text = "材质工艺: " + meta.materialSpec;
            _partCardDesc.text = meta.functionDesc;
        }

        private void RefreshDisassemblyUI()
        {
            if (_disasmStatsText == null || _disassembly == null) return;
            if (_disassembly.QuizMode)
            {
                _disasmStatsText.text = $"考核模式 · 进度 {_disassembly.RemovedCount}/{_disassembly.TotalStrippableCount} · 错误 {_disassembly.QuizErrors} · {_disassembly.QuizElapsedSec:F1}s";
                _quizToggleText.text = "当前: 计时考核模式 (点击切回)";
                _disasmGuideText.text = "考核模式已隐藏步骤引导，请凭经验按正确机械解锁顺序点击零件拆解！";
            }
            else
            {
                _disasmStatsText.text = $"已拆解零件: {_disassembly.RemovedCount} / {_disassembly.TotalStrippableCount}";
                _quizToggleText.text = "当前: 引导教学模式 (点击切考核)";
                PartId next = _disassembly.GetNextGuidedPart();
                if (next == PartId.None)
                {
                    _disasmGuideText.text = "全枪拆解完成！点击工作台零件可装回，或点击「一键复原组装」。";
                }
                else
                {
                    var meta = HK416Constants.GetPart(next);
                    _disasmGuideText.text = $"下一步推荐拆解: 「{meta?.cnName}」\n(点击3D零件或下方自动下一步)";
                }
            }
        }

        private void RefreshAttachmentUI()
        {
            if (_mechanics == null) return;
            SetAttachText(AttachmentSlot.HoloSightEXPS3, "EXPS3 全息瞄具", _mechanics.HasHoloSight);
            SetAttachText(AttachmentSlot.Suppressor, "SOCOM556 消音器", _mechanics.HasSuppressor);
            SetAttachText(AttachmentSlot.PEQ15Laser, "PEQ-15 激光器", _mechanics.HasPEQ15);
            SetAttachText(AttachmentSlot.VerticalForegrip, "战术垂直前握把", _mechanics.HasForegrip);
            SetAttachText(AttachmentSlot.IronSights, "折叠机械瞄具", _mechanics.IronSightsUp);

            if (_laserBtnText != null)
                _laserBtnText.text = _mechanics.LaserBeamOn ? "红色激光束: 开" : "红色激光束: 关";
            if (_winMagBtnText != null)
                _winMagBtnText.text = _mechanics.WindowMagEnabled ? "透明视窗弹匣: 开" : "透明视窗弹匣: 关";
        }

        private void SetAttachText(AttachmentSlot slot, string label, bool on)
        {
            if (_attachBtnTexts.TryGetValue(slot, out var txt) && txt != null)
                txt.text = $"{label}: {(on ? "已装配" : "未装配")}";
        }

        public void ShowToast(string msg)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            _toastTimer = 2.8f;
            if (_toastGroup != null) _toastGroup.alpha = 1f;
        }

        private void Update()
        {
            if (_device != null && _telemetryText != null)
                _telemetryText.text = _device.GetTelemetryBadge();

            if (_mechanics != null && _ammoBigText != null)
            {
                string chamberStr = _mechanics.ChamberLoaded ? "+1" : "+0";
                _ammoBigText.text = _mechanics.MagazineInserted ? $"{_mechanics.MagAmmo} {chamberStr}" : $"-- {chamberStr}";

                string modeStr = _mechanics.CurrentFireMode == FireMode.Safe ? "保险" :
                                 _mechanics.CurrentFireMode == FireMode.Semi ? "半自动" : "全自动";
                string boltStr = _mechanics.BoltLockedBack ? "空仓挂机" :
                                 (!_mechanics.BoltInBattery ? "未闭锁故障" : "闭锁待击");
                string supStr = _mechanics.HasSuppressor ? "消音" : "标准";
                _weaponStateText.text = $"{modeStr} · {boltStr}\n{supStr} · 850 RPM · 5.56 NATO";

                if (_fireModeBtnText != null)
                    _fireModeBtnText.text = $"快慢机: {_mechanics.CurrentFireMode.ToString().ToUpper()}";
            }

            if (_disassembly != null && _disassembly.QuizMode && _currentMode == SimMode.Disassembly)
                RefreshDisassemblyUI();

            if (_toastTimer > 0f && _toastGroup != null)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer < 0.4f)
                    _toastGroup.alpha = Mathf.Clamp01(_toastTimer / 0.4f);
            }
        }

        // --- UI Factory Helpers ---
        private RectTransform CreateStretchPanel(RectTransform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private RectTransform CreatePanel(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            var img = go.AddComponent<Image>();
            img.sprite = _panelSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            return rt;
        }

        private Text CreateLabel(RectTransform parent, string name, string text, int fontSize, FontStyle style,
            Color color, TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private Button CreateAnchorButton(RectTransform parent, string name, string text, int fontSize, Color bgColor,
            Color textColor, Vector2 anchorMin, Vector2 anchorMax, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = go.AddComponent<Image>();
            img.sprite = _panelSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            CreateLabel(rt, "Label", text, fontSize, FontStyle.Bold, textColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));
            return btn;
        }

        private Button CreateSizedButton(RectTransform parent, string name, string text, int fontSize, Color bgColor,
            Vector2 topCenterPos, Vector2 size, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = topCenterPos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = _panelSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            CreateLabel(rt, "Label", text, fontSize, FontStyle.Bold, ColTextMain, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -4f));
            return btn;
        }

        private Slider CreateSlider(RectTransform parent, string name, Vector2 topCenterPos, Vector2 size, Action<float> onChanged)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = topCenterPos;
            rt.sizeDelta = size;

            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(rt, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.32f);
            bgRt.anchorMax = new Vector2(1f, 0.68f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = _panelSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.22f, 0.25f, 0.30f, 1f);

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(rt, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.32f);
            faRt.anchorMax = new Vector2(1f, 0.68f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(faRt, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = _panelSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = ColBtnAccent;

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(rt, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(10f, 0f);
            haRt.offsetMax = new Vector2(-10f, 0f);

            var handleGo = new GameObject("Handle");
            handleGo.transform.SetParent(haRt, false);
            var hRt = handleGo.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(26f, 26f);
            var hImg = handleGo.AddComponent<Image>();
            hImg.sprite = _panelSprite;
            hImg.type = Image.Type.Sliced;
            hImg.color = ColTextGold;

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0f;
            if (onChanged != null)
                slider.onValueChanged.AddListener(v => onChanged(v));
            return slider;
        }
    }
}