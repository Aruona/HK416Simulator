using System;
using System.Collections.Generic;
using UnityEngine;

namespace HK416Simulator.Core
{
    public enum FireMode
    {
        Safe = 0,
        Semi = 1,
        Auto = 2
    }

    public enum SimMode
    {
        Shoot = 0,
        Inspect = 1,
        Disassembly = 2,
        Attachments = 3
    }

    public enum FinishStyle
    {
        MatteBlack = 0,
        RAL8000_FDE = 1,
        TwoTone = 2
    }

    public enum CameraPreset
    {
        FullOverview = 0,
        ReceiverSelector = 1,
        EjectionPortBCG = 2,
        GasPistonSystem = 3,
        MuzzleGasBlock = 4,
        MagazineAmmo = 5,
        ADS_IronSights = 6,
        ADS_HoloSight = 7,
        WorkbenchTopDown = 8
    }

    public enum PartId
    {
        None = 0,
        LowerReceiver,
        UpperReceiver,
        QuadRailHandguard,
        HandguardBolt,
        Barrel145,
        FlashHider,
        GasBlock,
        GasPiston,
        OperatingRod,
        PistonReturnSpring,
        ChargingHandle,
        BoltCarrier,
        BoltHead,
        CamPin,
        FiringPin,
        FiringPinRetainingPin,
        BufferTube,
        BufferWeight,
        RecoilSpring,
        Buttstock,
        PistolGrip,
        Trigger,
        TriggerGuard,
        InternalHammer,
        FireSelector,
        MagReleaseButton,
        BoltCatchPaddle,
        RearTakedownPin,
        FrontPivotPin,
        DustCover,
        ForwardAssist,
        Magazine,
        Suppressor,
        HoloSightEXPS3,
        IronSights,
        PEQ15Laser,
        VerticalForegrip
    }

    public enum AttachmentSlot
    {
        Suppressor = 0,
        HoloSightEXPS3 = 1,
        PEQ15Laser = 2,
        VerticalForegrip = 3,
        IronSights = 4
    }

    public enum HapticKind
    {
        Gunshot = 0,
        SuppressedShot = 1,
        SelectorTick = 2,
        BoltSlam = 3,
        MagClick = 4,
        PinPop = 5,
        DryFire = 6
    }

    [Serializable]
    public class PartMetadata
    {
        public PartId id;
        public string cnName;
        public string enName;
        public string materialSpec;
        public string functionDesc;
        public bool removable;
        public int stepOrder;
        public PartId[] prerequisites;
        public Vector3 explodedOffset;
        public Vector3 workbenchLocalPos;
        public Vector3 workbenchLocalEuler;
        public string lockHintCn;
    }

    /// <summary>
    /// Authentic HK416A5 (14.5") mechanical specifications, part metadata, disassembly dependency graph,
    /// exploded-view offsets, and workbench tray coordinates.
    /// </summary>
    public static class HK416Constants
    {
        public const float CyclicRateRPM = 850f;
        public const float ShotInterval = 60f / CyclicRateRPM;
        public const int MagCapacity = 30;
        public const int MaxStockPositions = 6;
        public const float WorkbenchSurfaceY = -0.22f;

        // Pivot / axis constants in weapon local space (barrel points +X, top is +Y, ejection port is -Z)
        public static readonly Vector3 FrontPivotLocalPos = new Vector3(0.115f, -0.015f, 0f);
        public static readonly Vector3 RearTakedownLocalPos = new Vector3(-0.088f, -0.014f, 0f);
        public static readonly Vector3 EjectionPortLocalPos = new Vector3(0.032f, 0.030f, -0.026f);

        private static Dictionary<PartId, PartMetadata> _parts;

        public static IReadOnlyDictionary<PartId, PartMetadata> Parts
        {
            get
            {
                if (_parts == null) BuildCatalog();
                return _parts;
            }
        }

        public static PartMetadata GetPart(PartId id)
        {
            if (Parts.TryGetValue(id, out var meta))
                return meta;
            return null;
        }

        private static void Add(
            PartId id,
            string cn,
            string en,
            string mat,
            string desc,
            bool removable,
            int stepOrder,
            PartId[] prereqs,
            Vector3 exploded,
            Vector3 benchPos,
            Vector3 benchEuler,
            string lockHint = "")
        {
            _parts[id] = new PartMetadata
            {
                id = id,
                cnName = cn,
                enName = en,
                materialSpec = mat,
                functionDesc = desc,
                removable = removable,
                stepOrder = stepOrder,
                prerequisites = prereqs ?? Array.Empty<PartId>(),
                explodedOffset = exploded,
                workbenchLocalPos = benchPos,
                workbenchLocalEuler = benchEuler,
                lockHintCn = lockHint
            };
        }

        private static void BuildCatalog()
        {
            _parts = new Dictionary<PartId, PartMetadata>();

            // Core frames (LowerReceiver stays anchored as base reference frame)
            Add(PartId.LowerReceiver, "下机匣总成", "HK416A5 Lower Receiver",
                "7075-T6 锻造航空铝合金 · 硬质阳极氧化",
                "枪械核心承力基准件，集成双边快慢机、弹匣井、空仓挂机机构与击发组件。",
                false, 0, null,
                new Vector3(0f, -0.055f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.Magazine, "30发 STANAG 弹匣", "30rd 5.56x45mm Magazine",
                "高强度冲压钢 / 聚合物视窗",
                "容纳30发 5.56×45mm NATO 步枪弹，内置弹簧与托弹板实现持续供弹与末发空仓挂机触发。",
                true, 1, null,
                new Vector3(0.035f, -0.22f, 0f), new Vector3(-0.32f, -0.195f, -0.24f), new Vector3(90f, 18f, 0f));

            Add(PartId.Suppressor, "SOCOM556 战术消音器", "SureFire SOCOM556-RC2",
                "Inconel 718 高温合金 · 快拆锁定环",
                "降低枪口焰与脉冲噪音，内置多级导流隔板；安装后略微提高背压并呈现低沉枪声。",
                true, 2, null,
                new Vector3(0.24f, 0f, 0f), new Vector3(0.36f, -0.192f, -0.22f), new Vector3(0f, 8f, 0f));

            Add(PartId.HoloSightEXPS3, "EOTech EXPS3 全息瞄具", "EXPS3 Holographic Sight",
                "CNC 铝合金防爆护罩 · 65-MOA全息环",
                "快速近战无视差全息衍射瞄准镜，配 QD 快拆杆，投射 65-MOA 圆环与 1-MOA 中心点。",
                true, 2, null,
                new Vector3(0f, 0.14f, 0f), new Vector3(-0.08f, -0.185f, -0.25f), new Vector3(0f, -12f, 0f));

            Add(PartId.PEQ15Laser, "AN/PEQ-15 激光指示器", "ATPIAL Laser Aiming Module",
                "军规工程聚合物 · 双路激光发射头",
                "安装于顶部导轨前端，提供可见战术红色激光辅助近距离快速指向。",
                true, 2, null,
                new Vector3(0.06f, 0.11f, -0.06f), new Vector3(0.06f, -0.190f, -0.26f), new Vector3(0f, 15f, 0f));

            Add(PartId.VerticalForegrip, "TangoDown 垂直前握把", "Tactical Vertical Foregrip",
                "高抗冲增强尼龙聚合物",
                "安装于护木下导轨，改善全自动连发时的枪口上跳控制与前手握持稳定性。",
                true, 2, null,
                new Vector3(0.05f, -0.13f, 0f), new Vector3(0.18f, -0.185f, -0.25f), new Vector3(90f, 0f, 0f));

            Add(PartId.IronSights, "HK416 折叠机械瞄具", "Flip-Up BUIS Iron Sights",
                "CNC 钢制准星与鼓式照门",
                "HK416A5 一体化低矮折叠前后机械瞄具，在电子光学瞄具失效时提供可靠备用瞄准。",
                false, 0, null,
                new Vector3(0f, 0.08f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.RearTakedownPin, "后分解销", "Rear Takedown Pin",
                "渗碳淬火合金钢 · 弹簧定位销",
                "连接上下机匣尾部。需先卸下弹匣并将快慢机置于安全(SAFE)位置后顶出，使上机匣可绕前销翻折。",
                true, 3, new[] { PartId.Magazine },
                new Vector3(-0.09f, -0.01f, -0.13f), new Vector3(-0.38f, -0.205f, -0.13f), new Vector3(0f, 0f, 0f),
                "请先卸下弹匣并将快慢机拨至 SAFE，再顶出后分解销");

            Add(PartId.FrontPivotPin, "前枢轴销", "Front Pivot Pin",
                "渗碳淬火合金钢 · 枢轴定位销",
                "上下机匣前部铰链轴。在后分解销顶出、上机匣翻开后可推出，实现上下机匣彻底分离。",
                true, 4, new[] { PartId.RearTakedownPin },
                new Vector3(0.11f, -0.01f, -0.13f), new Vector3(-0.34f, -0.205f, -0.13f), new Vector3(0f, 0f, 0f),
                "需先顶出后分解销使机匣解锁，方可推出前枢轴销");

            Add(PartId.UpperReceiver, "上机匣总成", "HK416A5 Upper Receiver",
                "7075-T6 加高刚性锻造铝合金",
                "顶部带有 MIL-STD-1913 皮卡汀尼导轨，比标准 AR-15 加高 9.5mm 以容纳短行程活塞系统。",
                true, 5, new[] { PartId.RearTakedownPin, PartId.FrontPivotPin },
                new Vector3(0f, 0.145f, 0f), new Vector3(0.02f, -0.175f, 0.21f), new Vector3(0f, 0f, 0f),
                "必须先推出前枢轴销与后分解销，才能将上机匣与下机匣分离");

            Add(PartId.ChargingHandle, "加长型双边拉机柄", "Ambidextrous Charging Handle",
                "7075-T6 铝合金 · 双边防滑卡笋",
                "用于手动拉动枪机框完成上膛、清枪验枪或解除故障；射击循环中保持静止。",
                true, 6, new[] { PartId.RearTakedownPin },
                new Vector3(-0.24f, 0.08f, 0f), new Vector3(-0.24f, -0.202f, 0.12f), new Vector3(0f, 0f, 0f),
                "需先拔出后分解销打开机匣后方通道，才能向后抽出拉机柄");

            Add(PartId.BoltCarrier, "HK416 枪机框 (BCG)", "Bolt Carrier Group",
                "8620 表面硬化钢 · 整体式活塞撞击面",
                "HK416 核心运动件，后部带防倾覆滑雪橇尾翼与自润滑镀铬内膛，承受活塞推杆冲击完成自动循环。",
                true, 7, new[] { PartId.RearTakedownPin, PartId.ChargingHandle },
                new Vector3(-0.22f, 0.02f, -0.06f), new Vector3(-0.18f, -0.195f, 0.22f), new Vector3(0f, 90f, 0f),
                "请先拔出后分解销并抽出拉机柄，再向后取出枪机框总成");

            Add(PartId.FiringPinRetainingPin, "击针固定销", "Firing Pin Retaining Pin",
                "高弹性弹簧钢开口销",
                "贯穿枪机框后部侧面，将击针牢牢限位在枪机框中心孔内。",
                true, 8, new[] { PartId.BoltCarrier },
                new Vector3(-0.26f, 0.02f, -0.14f), new Vector3(-0.28f, -0.208f, 0.29f), new Vector3(0f, 0f, 0f),
                "需先将枪机框从上机匣取出，方可细拆击针固定销");

            Add(PartId.FiringPin, "钛合金/工具钢击针", "Firing Pin",
                "精磨热处理工具钢 · 镀铬表面",
                "受击锤撞击后向前冲出，刺破 5.56mm 弹药底火完成击发。",
                true, 9, new[] { PartId.FiringPinRetainingPin },
                new Vector3(-0.34f, 0.02f, -0.06f), new Vector3(-0.20f, -0.208f, 0.29f), new Vector3(0f, 0f, 0f),
                "请先拔出击针固定销，再从枪机框尾部抽出击针");

            Add(PartId.CamPin, "枪机导柱 (闭锁凸轮销)", "Bolt Cam Pin",
                "S7 高韧性工具钢",
                "嵌入枪机头方孔并沿枪机框导槽滑动，驱动 7 闭锁突笋旋转完成闭锁与开锁。",
                true, 10, new[] { PartId.FiringPin },
                new Vector3(-0.22f, 0.09f, -0.06f), new Vector3(-0.12f, -0.205f, 0.29f), new Vector3(0f, 0f, 0f),
                "必须先取出击针，使枪机导柱失去限位并旋转90°后方可拔出");

            Add(PartId.BoltHead, "7凸笋旋转枪机头", "7-Lug Rotating Bolt Head",
                "C158 航空特种钢 · 强化抽壳钩",
                "前端有7个放射状闭锁突笋与枪管节套啮合承受高压膛压，侧方装有加强型弹簧抽壳钩与顶壳挺。",
                true, 11, new[] { PartId.CamPin },
                new Vector3(-0.13f, 0.02f, -0.06f), new Vector3(-0.04f, -0.200f, 0.29f), new Vector3(0f, 0f, 0f),
                "请先拔出枪机导柱，方可从枪机框前端抽出枪机头");

            Add(PartId.HandguardBolt, "护木锁紧横栓", "Handguard Cross-Bolt",
                "高强度 12.9 级合金钢",
                "拧紧后将自由浮动四导轨护木与枪管螺母精准零间隙锁定，使用枪机头凸笋即可现场拧松。",
                true, 12, new[] { PartId.Suppressor },
                new Vector3(0.14f, -0.04f, -0.11f), new Vector3(0.08f, -0.205f, 0.14f), new Vector3(0f, 0f, 0f),
                "请先拆下消音器（若已安装），再拧松护木锁紧横栓");

            Add(PartId.QuadRailHandguard, "自由浮动四导轨护木", "Free-Float Quad-Rail Handguard",
                "6061-T6 挤出CNC铝合金 · 四面皮卡汀尼",
                "完全悬空不接触枪管，保持高精度射击散布稳定性，四面可加装战术配件。",
                true, 13, new[] { PartId.HandguardBolt, PartId.PEQ15Laser, PartId.VerticalForegrip },
                new Vector3(0.30f, 0.01f, 0f), new Vector3(0.26f, -0.175f, 0.14f), new Vector3(0f, 0f, 0f),
                "请先拆下护木外挂配件（激光器/前握把）并拧下护木锁紧横栓");

            Add(PartId.PistonReturnSpring, "活塞回位簧", "Piston Return Spring",
                "耐高温铬硅合金弹簧钢",
                "套于操作推杆外围，在火药燃气推动活塞做功后迅速将推杆复位。",
                true, 14, new[] { PartId.QuadRailHandguard },
                new Vector3(0.18f, 0.11f, 0f), new Vector3(0.14f, -0.205f, 0.25f), new Vector3(0f, 0f, 0f),
                "需先卸下四导轨护木暴露导气机构，再拆下活塞与回位簧");

            Add(PartId.OperatingRod, "短行程操作推杆", "Short-Stroke Operating Rod",
                "高强度马氏体不锈钢",
                "HK416 标志性结构：将导气活塞的瞬间动能干净利落地传递给枪机框，杜绝高温火药燃气与积碳吹入机匣！",
                true, 15, new[] { PartId.QuadRailHandguard },
                new Vector3(0.22f, 0.14f, 0f), new Vector3(0.26f, -0.205f, 0.25f), new Vector3(0f, 0f, 0f),
                "需先拆下四导轨护木，方可向上倾斜取出操作推杆");

            Add(PartId.GasPiston, "导气活塞头", "Self-Regulating Gas Piston",
                "表面氮化处理耐蚀合金钢 · 双密封气环",
                "位于枪管导气箍内，截取少量高压燃气推动操作推杆运动约 15mm。",
                true, 16, new[] { PartId.OperatingRod },
                new Vector3(0.32f, 0.11f, 0f), new Vector3(0.36f, -0.205f, 0.25f), new Vector3(0f, 0f, 0f),
                "请先抽出操作推杆，再从导气箍前方取出导气活塞头");

            Add(PartId.BufferWeight, "H2 重型钨钢缓冲配重块", "HK Buffer Weight",
                "硬质阳极铝壳 + 内部钨粉防反跳配重",
                "吸收枪机框后座至极点时的动能，防止复进闭锁瞬间产生枪机反跳 (Bolt Bounce)。",
                true, 17, new[] { PartId.RearTakedownPin },
                new Vector3(-0.34f, -0.02f, 0f), new Vector3(-0.36f, -0.198f, 0.04f), new Vector3(0f, 0f, 0f),
                "需先打开上机匣（拔出后分解销），再压下缓冲限位销抽出缓冲配重块");

            Add(PartId.RecoilSpring, "复进缓冲主弹簧", "Buffer Recoil Spring",
                "17-7PH 沉淀硬化不锈钢丝",
                "在每次射击后座压缩蓄能，随后推动缓冲配重与枪机框高速复进、推弹上膛并闭锁。",
                true, 18, new[] { PartId.BufferWeight },
                new Vector3(-0.46f, -0.02f, 0f), new Vector3(-0.34f, -0.200f, -0.03f), new Vector3(0f, 0f, 0f),
                "请先抽出缓冲配重块，随后即可取出复进簧");

            Add(PartId.Buttstock, "HK Slimline 6档伸缩枪托", "HK Slimline Telescoping Buttstock",
                "增强防弹玻璃纤维聚合物 · 橡胶防滑托底",
                "支持6档长度快速伸缩调节以适应不同臂长与战术背心厚度。",
                true, 19, null,
                new Vector3(-0.24f, -0.08f, 0f), new Vector3(-0.34f, -0.175f, 0.20f), new Vector3(0f, 10f, 0f));

            // Non-field-strip inspectable mechanical details
            Add(PartId.Barrel145, "14.5英寸冷锻精密枪管", "14.5\" Cold Hammer-Forged Barrel",
                "德国冷锻铬钼钒钢 · 内部硬镀铬膛线",
                "6条右旋膛线（1:7 缠距），寿命超 20,000 发，支撑 5.56mm NATO 弹药稳定出膛。",
                false, 0, null, new Vector3(0.16f, 0.02f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.FlashHider, "四叉鸟笼消焰器", "4-Prong / A2 Flash Hider",
                "氮化表面处理高碳钢",
                "分散并冷却枪口高温未燃燃气，大幅削减夜间射击枪口焰，并兼容 SOCOM556 快拆消音器。",
                false, 0, null, new Vector3(0.24f, 0.02f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.GasBlock, "带刺刀座导气箍", "HK Gas Block",
                "整体精铸合金钢",
                "套于枪管中部导气孔处，密封并引导火药燃气进入导气活塞室。",
                false, 0, null, new Vector3(0.16f, 0.08f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.BufferTube, "6档定位缓冲管", "6-Position Mil-Spec Receiver Extension",
                "7075-T6 锻造挤压铝合金",
                "容纳复进簧与缓冲配重块，下部带有6个档位定位槽用于枪托伸缩锁定。",
                false, 0, null, new Vector3(-0.15f, -0.03f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.PistolGrip, "HK 15° 人体工学握把", "HK Ergonomic Battle Grip",
                "防滑纹理工程聚合物 · 内部储物仓",
                "优化的 15° 握持角度缓解长时间抵肩射击时的手腕疲劳。",
                false, 0, null, new Vector3(-0.04f, -0.14f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.Trigger, "两道火战术扳机", "HK Two-Stage Trigger",
                "工具钢精密线切割",
                "扣动扳机释放内部阻铁，使击锤击打撞针完成击发。",
                false, 0, null, new Vector3(0f, -0.08f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.TriggerGuard, "冬用手套加大护圈", "Winter Trigger Guard",
                "高强度聚合物/铝合金",
                "向下微弧设计确保佩戴厚重战术手套时仍可顺畅伸入扳机护圈。",
                false, 0, null, new Vector3(0f, -0.10f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.InternalHammer, "内置击锤机构", "Internal Hammer & Sear",
                "渗碳淬火工具钢",
                "扣扳机后受击锤簧驱动高速向前旋转撞击击针；射击后座中被枪机框重新压倒待击。",
                false, 0, null, new Vector3(-0.02f, -0.03f, 0f), Vector3.zero, Vector3.zero);

            Add(PartId.FireSelector, "双边3档快慢机 (SAFE/SEMI/AUTO)", "Ambidextrous Fire Selector",
                "锻造合金钢 · 左右联动轴",
                "HK416A5 标志性双边对称快慢机：SAFE(保险)、SEMI(半自动单发)、AUTO(850发/分全自动)。",
                false, 0, null, new Vector3(-0.04f, -0.03f, -0.06f), Vector3.zero, Vector3.zero);

            Add(PartId.MagReleaseButton, "双边弹匣释放钮", "Ambidextrous Magazine Release",
                "防滑齿纹钢制按钮",
                "左右两侧均可单指按压，迅速释放弹匣实现战术换弹或空仓换弹。",
                false, 0, null, new Vector3(0.03f, -0.03f, -0.05f), Vector3.zero, Vector3.zero);

            Add(PartId.BoltCatchPaddle, "双边空仓挂机解脱钮 (拍大饼)", "Ambidextrous Bolt Catch / Release",
                "CNC 铣削高强度钢",
                "末发打空后自动向上卡住枪机框形成空仓挂机；换入满弹匣后轻拍上部即可释放枪机上膛。",
                false, 0, null, new Vector3(0.02f, 0.01f, 0.05f), Vector3.zero, Vector3.zero);

            Add(PartId.DustCover, "自动弹开防尘盖", "Spring-Loaded Ejection Port Cover",
                "弹簧钢 · 聚合物密封垫",
                "防止沙尘进入机匣；一旦拉动拉机柄或击发，在枪机框运动瞬间自动强力弹开。",
                false, 0, null, new Vector3(0.03f, 0.03f, -0.07f), Vector3.zero, Vector3.zero);

            Add(PartId.ForwardAssist, "水滴形枪机助推器", "Forward Assist Plunger",
                "磷化处理合金钢",
                "当沙尘阻力或轻拉验枪导致枪机未完全闭锁到位时，按压助推器可将枪机强行推入闭锁位置。",
                false, 0, null, new Vector3(-0.05f, 0.03f, -0.07f), Vector3.zero, Vector3.zero);
        }
    }
}