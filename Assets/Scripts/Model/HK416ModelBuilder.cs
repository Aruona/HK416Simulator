using System;
using System.Collections.Generic;
using UnityEngine;
using HK416Simulator.Core;

namespace HK416Simulator.Model
{
    /// <summary>
    /// Runtime container holding references to every articulated HK416A5 assembly,
    /// pivots, hinges, visual FX, and lookup tables for raycast & animation.
    /// </summary>
    public class HK416Rig
    {
        public Transform WeaponRoot;
        public Transform RecoilPivot;
        public Transform WorkbenchMat;

        // Core assemblies & pivots
        public Transform LowerReceiver;
        public Transform UpperHingePivot;
        public Transform UpperReceiver;
        public Transform QuadRailHandguard;
        public Transform HandguardBolt;
        public Transform Barrel145;
        public Transform FlashHider;
        public Transform GasBlock;
        public Transform GasPiston;
        public Transform OperatingRod;
        public Transform PistonReturnSpring;

        // BCG & charging
        public Transform ChargingHandle;
        public Transform BoltCarrier;
        public Transform BoltHead;
        public Transform CamPin;
        public Transform FiringPin;
        public Transform FiringPinRetainingPin;

        // Lower internals & controls
        public Transform BufferTube;
        public Transform BufferWeight;
        public Transform RecoilSpring;
        public Transform Buttstock;
        public Transform PistolGrip;
        public Transform Trigger;
        public Transform TriggerGuard;
        public Transform InternalHammer;
        public Transform FireSelectorLeft;
        public Transform FireSelectorRight;
        public Transform MagReleaseButton;
        public Transform BoltCatchPaddle;
        public Transform RearTakedownPin;
        public Transform FrontPivotPin;
        public Transform DustCover;
        public Transform ForwardAssist;

        // Magazine & Ammunition
        public Transform MagazineRoot;
        public Renderer MagazineShellRenderer;
        public Transform MagazineFollower;
        public readonly List<Transform> VisibleMagRounds = new List<Transform>();
        public Transform ChamberedRound;

        // Tactical Attachments
        public Transform Suppressor;
        public Transform HoloSightEXPS3;
        public Transform HoloReticleQuad;
        public Transform IronSightFrontPivot;
        public Transform IronSightRearPivot;
        public Transform PEQ15Laser;
        public LineRenderer LaserBeam;
        public Transform LaserDot;
        public Transform VerticalForegrip;

        // VFX
        public Transform MuzzleFlashGroup;
        public Light MuzzleFlashLight;
        public Transform MuzzleSmokePuff;
        public Transform EjectionPortTransform;
        public Transform SuppressorMuzzleAnchor;
        public Transform StandardMuzzleAnchor;

        // Materials & Tag registry
        public Material MatReceiverBody;
        public Material MatHandguard;
        public Material MatSteelDark;
        public Material MatBoltChrome;
        public Material MatPolymer;
        public Material MatBrass;
        public Material MatCopper;
        public Material MatXRayShell;
        public Material MatWindowMag;
        public Material MatFlashEmissive;
        public Material MatLaserEmissive;

        public readonly Dictionary<PartId, HK416PartTag> PartTags = new Dictionary<PartId, HK416PartTag>();
        public readonly List<HK416PartTag> AllTags = new List<HK416PartTag>();
    }

    /// <summary>
    /// Assembles a studio-grade, proportionally accurate HK416A5 (14.5") 3D firearm rig
    /// with full internal mechanism, gunsmith workbench, and interactive colliders.
    /// </summary>
    public static class HK416ModelBuilder
    {
        public static HK416Rig BuildCompleteRig(Transform parentRoot)
        {
            var rig = new HK416Rig();
            CreateMaterials(rig);

            // Studio gunsmith workbench & backdrop
            BuildWorkbench(parentRoot, rig);

            // Weapon hierarchy
            var weaponGo = new GameObject("HK416A5_WeaponRoot");
            weaponGo.transform.SetParent(parentRoot, false);
            weaponGo.transform.localPosition = Vector3.zero;
            rig.WeaponRoot = weaponGo.transform;

            var recoilGo = new GameObject("RecoilPivot");
            recoilGo.transform.SetParent(rig.WeaponRoot, false);
            rig.RecoilPivot = recoilGo.transform;

            BuildLowerAssembly(rig);
            BuildUpperAssembly(rig);
            BuildBCGAndCharging(rig);
            BuildMagazineAndAmmo(rig);
            BuildAttachments(rig);
            BuildVFX(rig);

            for (int i = 0; i < rig.AllTags.Count; i++)
            {
                var t = rig.AllTags[i];
                t.CacheRestTransform(t.partId, t.supportsXRay, rig.MatXRayShell);
            }

            ApplyFinish(rig, FinishStyle.TwoTone);
            return rig;
        }

        private static void CreateMaterials(HK416Rig rig)
        {
            Shader pbr = Shader.Find("Custom/HK416MetalPBR") ?? Shader.Find("AGY/NeonLit") ?? Shader.Find("Standard");
            Shader xray = Shader.Find("Custom/HK416XRay") ?? Shader.Find("Transparent/Diffuse");
            Shader neon = Shader.Find("AGY/NeonLit") ?? pbr;

            Texture2D metalTex = HK416ProceduralTextures.GetMetalGrainTexture();
            Texture2D metalBump = HK416ProceduralTextures.GetMetalBumpTexture();
            Texture2D knurlTex = HK416ProceduralTextures.GetKnurlTexture();
            Texture2D knurlBump = HK416ProceduralTextures.GetKnurlBumpTexture();

            rig.MatReceiverBody = MakeMetalMat(pbr, new Color(0.11f, 0.115f, 0.125f), metalTex, metalBump, 0.88f, 0.56f, 0.14f);
            rig.MatHandguard = MakeMetalMat(pbr, new Color(0.125f, 0.13f, 0.14f), metalTex, metalBump, 0.86f, 0.52f, 0.16f);
            rig.MatSteelDark = MakeMetalMat(pbr, new Color(0.08f, 0.085f, 0.095f), metalTex, metalBump, 0.92f, 0.60f, 0.18f);
            rig.MatBoltChrome = MakeMetalMat(pbr, new Color(0.55f, 0.57f, 0.60f), metalTex, metalBump, 0.96f, 0.80f, 0.08f);
            rig.MatPolymer = MakeMetalMat(pbr, new Color(0.10f, 0.105f, 0.11f), knurlTex, knurlBump, 0.06f, 0.34f, 0.04f);
            rig.MatBrass = MakeMetalMat(pbr, new Color(0.84f, 0.65f, 0.24f), metalTex, metalBump, 0.94f, 0.78f, 0.05f);
            rig.MatCopper = MakeMetalMat(pbr, new Color(0.76f, 0.41f, 0.21f), metalTex, metalBump, 0.90f, 0.72f, 0.04f);

            rig.MatXRayShell = new Material(xray);
            rig.MatXRayShell.SetColor("_Color", new Color(0.16f, 0.58f, 0.92f, 0.16f));
            rig.MatXRayShell.SetColor("_RimColor", new Color(0.42f, 0.88f, 1.0f, 1.0f));
            rig.MatXRayShell.SetFloat("_Alpha", 0.15f);
            rig.MatXRayShell.SetFloat("_FresnelPower", 2.3f);
            rig.MatXRayShell.SetFloat("_Emission", 0.5f);

            rig.MatWindowMag = new Material(xray);
            rig.MatWindowMag.SetColor("_Color", new Color(0.16f, 0.18f, 0.20f, 0.36f));
            rig.MatWindowMag.SetColor("_RimColor", new Color(0.48f, 0.52f, 0.58f, 0.85f));
            rig.MatWindowMag.SetFloat("_Alpha", 0.36f);
            rig.MatWindowMag.SetFloat("_FresnelPower", 1.8f);
            rig.MatWindowMag.SetFloat("_Emission", 0.15f);

            rig.MatFlashEmissive = new Material(neon);
            rig.MatFlashEmissive.SetColor("_BaseColor", new Color(1.0f, 0.72f, 0.25f, 1f));
            rig.MatFlashEmissive.SetColor("_EmissionColor", new Color(1.0f, 0.58f, 0.12f, 1f));

            rig.MatLaserEmissive = new Material(neon);
            rig.MatLaserEmissive.SetColor("_BaseColor", new Color(1.0f, 0.10f, 0.10f, 1f));
            rig.MatLaserEmissive.SetColor("_EmissionColor", new Color(1.0f, 0.08f, 0.08f, 1f));
        }

        private static Material MakeMetalMat(Shader sh, Color col, Texture2D mainTex, Texture2D bump, float metallic, float smooth, float wear)
        {
            var m = new Material(sh);
            m.SetColor("_Color", col);
            m.SetColor("_BaseColor", col);
            if (mainTex != null) m.SetTexture("_MainTex", mainTex);
            if (bump != null) m.SetTexture("_BumpMap", bump);
            m.SetFloat("_BumpScale", 0.35f);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_WearAmount", wear);
            m.SetFloat("_HighlightStrength", 0f);
            return m;
        }

        private static void BuildWorkbench(Transform parent, HK416Rig rig)
        {
            var bench = new GameObject("GunsmithWorkbench");
            bench.transform.SetParent(parent, false);
            bench.transform.localPosition = new Vector3(0.02f, HK416Constants.WorkbenchSurfaceY, 0.03f);
            rig.WorkbenchMat = bench.transform;

            var matMesh = HK416MeshLibrary.CreateBeveledBox(1.18f, 0.012f, 0.72f, 0.004f);
            var mf = bench.AddComponent<MeshFilter>();
            mf.sharedMesh = matMesh;
            var mr = bench.AddComponent<MeshRenderer>();

            Shader unlitOrLit = Shader.Find("Custom/HK416MetalPBR") ?? Shader.Find("Standard");
            var benchMat = new Material(unlitOrLit);
            benchMat.SetColor("_Color", Color.white);
            benchMat.SetTexture("_MainTex", HK416ProceduralTextures.GetWorkbenchMatTexture());
            benchMat.SetFloat("_Metallic", 0.05f);
            benchMat.SetFloat("_Smoothness", 0.22f);
            benchMat.SetFloat("_WearAmount", 0f);
            mr.sharedMaterial = benchMat;
        }

        private static void BuildLowerAssembly(HK416Rig rig)
        {
            // Lower receiver anchored at origin
            rig.LowerReceiver = CreatePartRoot(rig, PartId.LowerReceiver, rig.RecoilPivot, Vector3.zero, Quaternion.identity, true);
            Vector2[] lowerProfile =
            {
                new Vector2(-0.105f, -0.024f),
                new Vector2(-0.105f,  0.008f),
                new Vector2( 0.125f,  0.008f),
                new Vector2( 0.125f, -0.024f),
                new Vector2( 0.085f, -0.064f), // angled flared magwell
                new Vector2( 0.010f, -0.064f),
                new Vector2( 0.002f, -0.028f),
                new Vector2(-0.072f, -0.028f)
            };
            AddMeshPart(rig.LowerReceiver, "LowerBodyMesh",
                HK416MeshLibrary.CreateExtrudedProfile(lowerProfile, 0.036f),
                rig.MatReceiverBody, Vector3.zero, Quaternion.identity);

            // Buffer tower reinforcement boss
            AddMeshPart(rig.LowerReceiver, "BufferBoss",
                HK416MeshLibrary.CreateBeveledBox(0.032f, 0.040f, 0.038f, 0.005f),
                rig.MatReceiverBody, new Vector3(-0.102f, 0.004f, 0f), Quaternion.identity);
            AddColliderBox(rig.LowerReceiver, new Vector3(0.01f, -0.02f, 0f), new Vector3(0.24f, 0.075f, 0.044f));

            // Winter Trigger Guard
            rig.TriggerGuard = CreatePartRoot(rig, PartId.TriggerGuard, rig.LowerReceiver, new Vector3(-0.018f, -0.046f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.TriggerGuard, "TriggerGuardMesh",
                HK416MeshLibrary.CreateBeveledBox(0.052f, 0.007f, 0.013f, 0.002f),
                rig.MatPolymer, Vector3.zero, Quaternion.Euler(0f, 0f, -6f));
            AddColliderBox(rig.TriggerGuard, Vector3.zero, new Vector3(0.056f, 0.016f, 0.02f));

            // Two-Stage Trigger
            rig.Trigger = CreatePartRoot(rig, PartId.Trigger, rig.LowerReceiver, new Vector3(-0.020f, -0.018f, 0f), Quaternion.identity, false);
            Vector2[] trigProfile =
            {
                new Vector2(-0.004f,  0.000f),
                new Vector2( 0.006f,  0.000f),
                new Vector2( 0.003f, -0.018f),
                new Vector2(-0.008f, -0.027f),
                new Vector2(-0.012f, -0.024f),
                new Vector2(-0.004f, -0.013f)
            };
            AddMeshPart(rig.Trigger, "TriggerBlade",
                HK416MeshLibrary.CreateExtrudedProfile(trigProfile, 0.007f),
                rig.MatSteelDark, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.Trigger, new Vector3(-0.004f, -0.015f, 0f), new Vector3(0.026f, 0.032f, 0.024f));

            // Internal Hammer (visible in X-Ray or when upper hinges open!)
            rig.InternalHammer = CreatePartRoot(rig, PartId.InternalHammer, rig.LowerReceiver, new Vector3(-0.012f, -0.008f, 0f), Quaternion.identity, false);
            Vector2[] hammerProfile =
            {
                new Vector2(-0.007f, -0.005f),
                new Vector2( 0.007f, -0.005f),
                new Vector2( 0.005f,  0.022f),
                new Vector2(-0.003f,  0.026f),
                new Vector2(-0.016f,  0.018f)
            };
            AddMeshPart(rig.InternalHammer, "HammerMesh",
                HK416MeshLibrary.CreateExtrudedProfile(hammerProfile, 0.009f),
                rig.MatBoltChrome, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.InternalHammer, new Vector3(0f, 0.01f, 0f), new Vector3(0.024f, 0.03f, 0.016f));

            // HK 15-degree Ergonomic Pistol Grip
            rig.PistolGrip = CreatePartRoot(rig, PartId.PistolGrip, rig.LowerReceiver, new Vector3(-0.070f, -0.022f, 0f), Quaternion.identity, false);
            Vector2[] gripProfile =
            {
                new Vector2(-0.028f,  0.002f),
                new Vector2( 0.016f,  0.002f),
                new Vector2( 0.002f, -0.098f),
                new Vector2(-0.044f, -0.104f)
            };
            AddMeshPart(rig.PistolGrip, "PistolGripMesh",
                HK416MeshLibrary.CreateExtrudedProfile(gripProfile, 0.031f),
                rig.MatPolymer, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.PistolGrip, new Vector3(-0.014f, -0.052f, 0f), new Vector3(0.048f, 0.105f, 0.036f));

            // Ambidextrous 3-Position Fire Selector (Left & Right linked)
            var selectorRoot = CreatePartRoot(rig, PartId.FireSelector, rig.LowerReceiver, new Vector3(-0.052f, -0.006f, 0f), Quaternion.identity, false);
            rig.FireSelectorLeft = new GameObject("SelectorLeft").transform;
            rig.FireSelectorLeft.SetParent(selectorRoot, false);
            rig.FireSelectorLeft.localPosition = new Vector3(0f, 0f, 0.020f);
            AddMeshPart(rig.FireSelectorLeft, "SelDrumL",
                HK416MeshLibrary.CreateLatheAlongX(new[] { new Vector2(0.007f, -0.003f), new Vector2(0.007f, 0.003f) }, 14),
                rig.MatSteelDark, Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            AddMeshPart(rig.FireSelectorLeft, "SelLeverL",
                HK416MeshLibrary.CreateBeveledBox(0.022f, 0.006f, 0.005f, 0.0015f),
                rig.MatSteelDark, new Vector3(-0.009f, 0f, 0.002f), Quaternion.identity);

            rig.FireSelectorRight = new GameObject("SelectorRight").transform;
            rig.FireSelectorRight.SetParent(selectorRoot, false);
            rig.FireSelectorRight.localPosition = new Vector3(0f, 0f, -0.020f);
            AddMeshPart(rig.FireSelectorRight, "SelLeverR",
                HK416MeshLibrary.CreateBeveledBox(0.020f, 0.006f, 0.005f, 0.0015f),
                rig.MatSteelDark, new Vector3(-0.008f, 0f, -0.002f), Quaternion.identity);
            AddColliderBox(selectorRoot, Vector3.zero, new Vector3(0.036f, 0.028f, 0.054f));

            // Ambidextrous Magazine Release Button
            rig.MagReleaseButton = CreatePartRoot(rig, PartId.MagReleaseButton, rig.LowerReceiver, new Vector3(0.032f, -0.012f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.MagReleaseButton, "MagReleaseR",
                HK416MeshLibrary.CreateBeveledBox(0.015f, 0.009f, 0.006f, 0.0015f),
                rig.MatSteelDark, new Vector3(0f, 0f, -0.020f), Quaternion.identity);
            AddMeshPart(rig.MagReleaseButton, "MagReleaseL",
                HK416MeshLibrary.CreateBeveledBox(0.015f, 0.009f, 0.006f, 0.0015f),
                rig.MatSteelDark, new Vector3(0f, 0f, 0.020f), Quaternion.identity);
            AddColliderBox(rig.MagReleaseButton, Vector3.zero, new Vector3(0.026f, 0.022f, 0.052f));

            // Ambidextrous Bolt Catch Paddle ("拍大饼")
            rig.BoltCatchPaddle = CreatePartRoot(rig, PartId.BoltCatchPaddle, rig.LowerReceiver, new Vector3(0.024f, 0.006f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.BoltCatchPaddle, "BoltCatchL",
                HK416MeshLibrary.CreateBeveledBox(0.014f, 0.024f, 0.006f, 0.0015f),
                rig.MatSteelDark, new Vector3(0f, 0f, 0.020f), Quaternion.identity);
            AddMeshPart(rig.BoltCatchPaddle, "BoltCatchR",
                HK416MeshLibrary.CreateBeveledBox(0.012f, 0.018f, 0.005f, 0.0012f),
                rig.MatSteelDark, new Vector3(0f, 0f, -0.020f), Quaternion.identity);
            AddColliderBox(rig.BoltCatchPaddle, Vector3.zero, new Vector3(0.026f, 0.032f, 0.052f));

            // Rear Takedown Pin & Front Pivot Pin
            Mesh pinMesh = HK416MeshLibrary.CreateLatheAlongX(new[]
            {
                new Vector2(0.0046f, -0.022f),
                new Vector2(0.0046f,  0.022f)
            }, 14);
            rig.RearTakedownPin = CreatePartRoot(rig, PartId.RearTakedownPin, rig.LowerReceiver, HK416Constants.RearTakedownLocalPos, Quaternion.identity, false);
            AddMeshPart(rig.RearTakedownPin, "RearPinMesh", pinMesh, rig.MatSteelDark, Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            AddColliderBox(rig.RearTakedownPin, Vector3.zero, new Vector3(0.022f, 0.022f, 0.055f));

            rig.FrontPivotPin = CreatePartRoot(rig, PartId.FrontPivotPin, rig.LowerReceiver, HK416Constants.FrontPivotLocalPos, Quaternion.identity, false);
            AddMeshPart(rig.FrontPivotPin, "FrontPinMesh", pinMesh, rig.MatSteelDark, Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            AddColliderBox(rig.FrontPivotPin, Vector3.zero, new Vector3(0.022f, 0.022f, 0.055f));

            // 6-Position Buffer Tube
            rig.BufferTube = CreatePartRoot(rig, PartId.BufferTube, rig.LowerReceiver, new Vector3(-0.118f, 0.014f, 0f), Quaternion.identity, true);
            Mesh tubeMesh = HK416MeshLibrary.CreateLatheAlongX(new[]
            {
                new Vector2(0.0165f, -0.185f),
                new Vector2(0.0165f,  0.000f),
                new Vector2(0.0195f,  0.004f),
                new Vector2(0.0195f,  0.015f)
            }, 22);
            AddMeshPart(rig.BufferTube, "BufferTubeMesh", tubeMesh, rig.MatReceiverBody, Vector3.zero, Quaternion.identity);
            AddMeshPart(rig.BufferTube, "PositionTrack",
                HK416MeshLibrary.CreateBeveledBox(0.165f, 0.009f, 0.009f, 0.0015f),
                rig.MatReceiverBody, new Vector3(-0.092f, -0.018f, 0f), Quaternion.identity);
            AddColliderBox(rig.BufferTube, new Vector3(-0.09f, 0f, 0f), new Vector3(0.19f, 0.042f, 0.040f));

            // Internal Buffer Weight + Helical Recoil Spring
            rig.RecoilSpring = CreatePartRoot(rig, PartId.RecoilSpring, rig.BufferTube, new Vector3(-0.110f, 0f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.RecoilSpring, "RecoilSpringMesh",
                HK416MeshLibrary.CreateHelicalSpring(0.0115f, 0.0016f, 0.145f, 18),
                rig.MatBoltChrome, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.RecoilSpring, Vector3.zero, new Vector3(0.15f, 0.028f, 0.028f));

            rig.BufferWeight = CreatePartRoot(rig, PartId.BufferWeight, rig.BufferTube, new Vector3(-0.042f, 0f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.BufferWeight, "BufferWeightMesh",
                HK416MeshLibrary.CreateLatheAlongX(new[]
                {
                    new Vector2(0.013f, -0.042f),
                    new Vector2(0.013f,  0.032f),
                    new Vector2(0.010f,  0.036f)
                }, 18),
                rig.MatBrass, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.BufferWeight, Vector3.zero, new Vector3(0.085f, 0.028f, 0.028f));

            // HK Slimline Buttstock (6-position sliding along buffer tube)
            rig.Buttstock = CreatePartRoot(rig, PartId.Buttstock, rig.BufferTube, new Vector3(-0.115f, -0.014f, 0f), Quaternion.identity, false);
            Vector2[] stockProfile =
            {
                new Vector2(-0.118f, -0.088f), // toe
                new Vector2(-0.118f,  0.032f), // heel
                new Vector2( 0.068f,  0.032f), // top cheek rest front
                new Vector2( 0.055f, -0.004f),
                new Vector2(-0.062f, -0.062f)
            };
            AddMeshPart(rig.Buttstock, "StockBodyMesh",
                HK416MeshLibrary.CreateExtrudedProfile(stockProfile, 0.038f),
                rig.MatPolymer, Vector3.zero, Quaternion.identity);
            AddMeshPart(rig.Buttstock, "RubberButtpad",
                HK416MeshLibrary.CreateBeveledBox(0.014f, 0.122f, 0.041f, 0.004f),
                rig.MatSteelDark, new Vector3(-0.123f, -0.028f, 0f), Quaternion.identity);
            AddColliderBox(rig.Buttstock, new Vector3(-0.03f, -0.025f, 0f), new Vector3(0.20f, 0.125f, 0.046f));
        }

        private static void BuildUpperAssembly(HK416Rig rig)
        {
            // Pivot anchored at FrontPivotLocalPos so UpperReceiver rotates open cleanly when RearTakedownPin is out
            var hingeGo = new GameObject("UpperHingePivot");
            hingeGo.transform.SetParent(rig.RecoilPivot, false);
            hingeGo.transform.localPosition = HK416Constants.FrontPivotLocalPos;
            rig.UpperHingePivot = hingeGo.transform;

            rig.UpperReceiver = CreatePartRoot(rig, PartId.UpperReceiver, rig.UpperHingePivot, -HK416Constants.FrontPivotLocalPos, Quaternion.identity, true);

            // Upper Receiver body (taller HK416 profile)
            Vector2[] upperProfile =
            {
                new Vector2(-0.105f, 0.008f),
                new Vector2(-0.105f, 0.054f),
                new Vector2( 0.130f, 0.054f),
                new Vector2( 0.130f, 0.008f)
            };
            AddMeshPart(rig.UpperReceiver, "UpperBodyMesh",
                HK416MeshLibrary.CreateExtrudedProfile(upperProfile, 0.038f),
                rig.MatReceiverBody, Vector3.zero, Quaternion.identity);

            // Top MIL-STD-1913 Picatinny Rail
            AddMeshPart(rig.UpperReceiver, "UpperTopRail",
                HK416MeshLibrary.CreatePicatinnyRail(21, 0.0105f, 0.021f, 0.0085f),
                rig.MatReceiverBody, new Vector3(0.012f, 0.054f, 0f), Quaternion.identity);

            // Brass Deflector bump behind ejection port
            AddMeshPart(rig.UpperReceiver, "BrassDeflector",
                HK416MeshLibrary.CreateBeveledBox(0.018f, 0.022f, 0.014f, 0.003f),
                rig.MatReceiverBody, new Vector3(-0.022f, 0.028f, -0.023f), Quaternion.Euler(0f, 18f, 0f));

            AddColliderBox(rig.UpperReceiver, new Vector3(0.012f, 0.032f, 0f), new Vector3(0.24f, 0.056f, 0.044f));

            // Hinged Spring-Loaded Dust Cover
            rig.DustCover = CreatePartRoot(rig, PartId.DustCover, rig.UpperReceiver, new Vector3(0.032f, 0.018f, -0.0205f), Quaternion.identity, false);
            AddMeshPart(rig.DustCover, "DustCoverPlate",
                HK416MeshLibrary.CreateBeveledBox(0.072f, 0.021f, 0.003f, 0.001f),
                rig.MatSteelDark, new Vector3(0f, 0.0105f, 0f), Quaternion.identity);
            AddColliderBox(rig.DustCover, new Vector3(0f, 0.011f, 0f), new Vector3(0.076f, 0.026f, 0.014f));

            // Teardrop Forward Assist
            rig.ForwardAssist = CreatePartRoot(rig, PartId.ForwardAssist, rig.UpperReceiver, new Vector3(-0.058f, 0.025f, -0.024f), Quaternion.identity, false);
            AddMeshPart(rig.ForwardAssist, "ForwardAssistHousing",
                HK416MeshLibrary.CreateLatheAlongX(new[]
                {
                    new Vector2(0.0075f, -0.024f),
                    new Vector2(0.0075f,  0.010f)
                }, 14),
                rig.MatSteelDark, Vector3.zero, Quaternion.Euler(0f, 16f, 0f));
            AddColliderBox(rig.ForwardAssist, Vector3.zero, new Vector3(0.038f, 0.020f, 0.020f));

            // 14.5" Cold Hammer-Forged Heavy Barrel
            rig.Barrel145 = CreatePartRoot(rig, PartId.Barrel145, rig.UpperReceiver, new Vector3(0.130f, 0.026f, 0f), Quaternion.identity, false);
            Mesh barrelMesh = HK416MeshLibrary.CreateLatheAlongX(new[]
            {
                new Vector2(0.0130f, 0.000f), // barrel extension
                new Vector2(0.0130f, 0.034f),
                new Vector2(0.0105f, 0.036f), // heavy profile under handguard
                new Vector2(0.0105f, 0.178f),
                new Vector2(0.0095f, 0.180f), // gas block journal
                new Vector2(0.0095f, 0.228f),
                new Vector2(0.0085f, 0.230f), // front profile
                new Vector2(0.0085f, 0.365f)
            }, 22);
            AddMeshPart(rig.Barrel145, "BarrelTubeMesh", barrelMesh, rig.MatSteelDark, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.Barrel145, new Vector3(0.18f, 0f, 0f), new Vector3(0.36f, 0.028f, 0.028f));

            // 4-Prong / Birdcage Flash Hider
            rig.FlashHider = CreatePartRoot(rig, PartId.FlashHider, rig.Barrel145, new Vector3(0.365f, 0f, 0f), Quaternion.identity, false);
            Mesh fhMesh = HK416MeshLibrary.CreateLatheAlongX(new[]
            {
                new Vector2(0.0110f, 0.000f),
                new Vector2(0.0110f, 0.015f),
                new Vector2(0.0106f, 0.017f),
                new Vector2(0.0106f, 0.048f),
                new Vector2(0.0075f, 0.049f)
            }, 18);
            AddMeshPart(rig.FlashHider, "FlashHiderBody", fhMesh, rig.MatSteelDark, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.FlashHider, new Vector3(0.025f, 0f, 0f), new Vector3(0.055f, 0.026f, 0.026f));

            // Gas Block on Barrel
            rig.GasBlock = CreatePartRoot(rig, PartId.GasBlock, rig.Barrel145, new Vector3(0.195f, 0.009f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.GasBlock, "GasBlockBody",
                HK416MeshLibrary.CreateBeveledBox(0.036f, 0.040f, 0.024f, 0.004f),
                rig.MatSteelDark, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.GasBlock, Vector3.zero, new Vector3(0.040f, 0.044f, 0.028f));

            // HK416 Signature Short-Stroke Gas Piston System
            rig.GasPiston = CreatePartRoot(rig, PartId.GasPiston, rig.UpperReceiver, new Vector3(0.308f, 0.048f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.GasPiston, "GasPistonHead",
                HK416MeshLibrary.CreateLatheAlongX(new[]
                {
                    new Vector2(0.0068f, -0.018f),
                    new Vector2(0.0068f,  0.018f),
                    new Vector2(0.0050f,  0.022f)
                }, 16),
                rig.MatBoltChrome, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.GasPiston, Vector3.zero, new Vector3(0.045f, 0.020f, 0.020f));

            rig.OperatingRod = CreatePartRoot(rig, PartId.OperatingRod, rig.UpperReceiver, new Vector3(0.205f, 0.048f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.OperatingRod, "OperatingRodMesh",
                HK416MeshLibrary.CreateLatheAlongX(new[]
                {
                    new Vector2(0.0042f, -0.095f),
                    new Vector2(0.0042f,  0.085f),
                    new Vector2(0.0056f,  0.088f)
                }, 14),
                rig.MatBoltChrome, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.OperatingRod, Vector3.zero, new Vector3(0.18f, 0.018f, 0.018f));

            rig.PistonReturnSpring = CreatePartRoot(rig, PartId.PistonReturnSpring, rig.UpperReceiver, new Vector3(0.168f, 0.048f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.PistonReturnSpring, "PistonSpringMesh",
                HK416MeshLibrary.CreateHelicalSpring(0.0056f, 0.0011f, 0.068f, 11),
                rig.MatBoltChrome, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.PistonReturnSpring, Vector3.zero, new Vector3(0.072f, 0.018f, 0.018f));

            // Free-Float Quad-Rail Handguard
            rig.QuadRailHandguard = CreatePartRoot(rig, PartId.QuadRailHandguard, rig.UpperReceiver, new Vector3(0.252f, 0.027f, 0f), Quaternion.identity, true);
            AddMeshPart(rig.QuadRailHandguard, "QuadRailMesh",
                HK416MeshLibrary.CreateQuadRailHandguard(0.236f),
                rig.MatHandguard, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.QuadRailHandguard, Vector3.zero, new Vector3(0.24f, 0.056f, 0.056f));

            // Handguard Cross-Bolt
            rig.HandguardBolt = CreatePartRoot(rig, PartId.HandguardBolt, rig.UpperReceiver, new Vector3(0.146f, 0.011f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.HandguardBolt, "CrossBoltMesh",
                HK416MeshLibrary.CreateLatheAlongX(new[]
                {
                    new Vector2(0.0052f, -0.026f),
                    new Vector2(0.0052f,  0.026f)
                }, 12),
                rig.MatSteelDark, Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            AddColliderBox(rig.HandguardBolt, Vector3.zero, new Vector3(0.022f, 0.022f, 0.056f));
        }

        private static void BuildBCGAndCharging(HK416Rig rig)
        {
            // Ambidextrous Charging Handle
            rig.ChargingHandle = CreatePartRoot(rig, PartId.ChargingHandle, rig.UpperReceiver, new Vector3(-0.025f, 0.044f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.ChargingHandle, "CHStem",
                HK416MeshLibrary.CreateBeveledBox(0.175f, 0.006f, 0.014f, 0.0015f),
                rig.MatReceiverBody, Vector3.zero, Quaternion.identity);
            AddMeshPart(rig.ChargingHandle, "CHLatchT",
                HK416MeshLibrary.CreateBeveledBox(0.016f, 0.011f, 0.058f, 0.0025f),
                rig.MatSteelDark, new Vector3(-0.088f, 0f, 0f), Quaternion.identity);
            AddColliderBox(rig.ChargingHandle, new Vector3(-0.045f, 0f, 0f), new Vector3(0.12f, 0.020f, 0.062f));

            // Bolt Carrier Group (BCG)
            rig.BoltCarrier = CreatePartRoot(rig, PartId.BoltCarrier, rig.UpperReceiver, new Vector3(0.010f, 0.026f, 0f), Quaternion.identity, false);
            Mesh carrierBody = HK416MeshLibrary.CreateLatheAlongX(new[]
            {
                new Vector2(0.0120f, -0.088f),
                new Vector2(0.0120f,  0.052f),
                new Vector2(0.0105f,  0.056f)
            }, 18);
            AddMeshPart(rig.BoltCarrier, "CarrierCylinder", carrierBody, rig.MatBoltChrome, Vector3.zero, Quaternion.identity);
            // Integral HK416 piston strike lug on top of carrier
            AddMeshPart(rig.BoltCarrier, "PistonStrikeKey",
                HK416MeshLibrary.CreateBeveledBox(0.058f, 0.012f, 0.011f, 0.002f),
                rig.MatSteelDark, new Vector3(0.022f, 0.015f, 0f), Quaternion.identity);
            AddColliderBox(rig.BoltCarrier, new Vector3(-0.015f, 0.002f, 0f), new Vector3(0.15f, 0.032f, 0.028f));

            // 7-Lug Rotating Bolt Head
            rig.BoltHead = CreatePartRoot(rig, PartId.BoltHead, rig.BoltCarrier, new Vector3(0.056f, 0f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.BoltHead, "BoltHeadMesh", HK416MeshLibrary.CreateBoltHead7Lug(), rig.MatBoltChrome, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.BoltHead, Vector3.zero, new Vector3(0.055f, 0.020f, 0.020f));

            // Cam Pin
            rig.CamPin = CreatePartRoot(rig, PartId.CamPin, rig.BoltCarrier, new Vector3(0.034f, 0.011f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.CamPin, "CamPinMesh",
                HK416MeshLibrary.CreateBeveledBox(0.009f, 0.016f, 0.008f, 0.0015f),
                rig.MatSteelDark, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.CamPin, Vector3.zero, new Vector3(0.016f, 0.022f, 0.016f));

            // Firing Pin
            rig.FiringPin = CreatePartRoot(rig, PartId.FiringPin, rig.BoltCarrier, new Vector3(-0.022f, 0f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.FiringPin, "FiringPinMesh",
                HK416MeshLibrary.CreateLatheAlongX(new[]
                {
                    new Vector2(0.0048f, -0.058f),
                    new Vector2(0.0048f, -0.054f),
                    new Vector2(0.0022f, -0.052f),
                    new Vector2(0.0022f,  0.042f),
                    new Vector2(0.0009f,  0.058f)
                }, 12),
                rig.MatBoltChrome, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.FiringPin, Vector3.zero, new Vector3(0.115f, 0.014f, 0.014f));

            // Firing Pin Retaining Pin
            rig.FiringPinRetainingPin = CreatePartRoot(rig, PartId.FiringPinRetainingPin, rig.BoltCarrier, new Vector3(-0.055f, 0f, 0f), Quaternion.identity, false);
            AddMeshPart(rig.FiringPinRetainingPin, "RetainingPinMesh",
                HK416MeshLibrary.CreateLatheAlongX(new[]
                {
                    new Vector2(0.0024f, -0.015f),
                    new Vector2(0.0024f,  0.015f)
                }, 10),
                rig.MatSteelDark, Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            AddColliderBox(rig.FiringPinRetainingPin, Vector3.zero, new Vector3(0.015f, 0.015f, 0.032f));
        }

        private static void BuildMagazineAndAmmo(HK416Rig rig)
        {
            rig.MagazineRoot = CreatePartRoot(rig, PartId.Magazine, rig.LowerReceiver, new Vector3(0.046f, -0.025f, 0f), Quaternion.identity, false);
            var magBodyGo = AddMeshPart(rig.MagazineRoot, "MagazineBodyMesh",
                HK416MeshLibrary.CreateCurvedMagazine(0.062f, 0.023f, 0.42f, 0.195f),
                rig.MatSteelDark, Vector3.zero, Quaternion.identity);
            rig.MagazineShellRenderer = magBodyGo.GetComponent<Renderer>();
            AddColliderBox(rig.MagazineRoot, new Vector3(0.012f, -0.095f, 0f), new Vector3(0.078f, 0.20f, 0.030f));

            // Follower & visible 5.56 rounds inside magazine
            var followerGo = AddMeshPart(rig.MagazineRoot, "MagFollower",
                HK416MeshLibrary.CreateBeveledBox(0.054f, 0.008f, 0.018f, 0.0015f),
                rig.MatPolymer, new Vector3(0f, -0.018f, 0f), Quaternion.identity);
            rig.MagazineFollower = followerGo.transform;

            Mesh cartMesh = HK416MeshLibrary.CreateCartridge556();
            for (int i = 0; i < 6; i++)
            {
                var rnd = AddMeshPart(rig.MagazineRoot, $"MagRound_{i}", cartMesh, rig.MatBrass,
                    new Vector3(0.004f + i * 0.001f, -0.012f - i * 0.013f, (i % 2 == 0 ? -0.003f : 0.003f)),
                    Quaternion.identity);
                rig.VisibleMagRounds.Add(rnd.transform);
            }

            // Chambered round inside barrel extension
            var chamberGo = AddMeshPart(rig.UpperReceiver, "ChamberedRound", cartMesh, rig.MatBrass,
                new Vector3(0.092f, 0.026f, 0f), Quaternion.identity);
            rig.ChamberedRound = chamberGo.transform;
        }

        private static void BuildAttachments(HK416Rig rig)
        {
            // SureFire SOCOM556-RC2 Suppressor
            rig.Suppressor = CreatePartRoot(rig, PartId.Suppressor, rig.Barrel145, new Vector3(0.365f, 0f, 0f), Quaternion.identity, false);
            rig.Suppressor.GetComponent<HK416PartTag>().isExternalAttachment = true;
            Mesh supMesh = HK416MeshLibrary.CreateLatheAlongX(new[]
            {
                new Vector2(0.0195f, 0.000f),
                new Vector2(0.0215f, 0.006f), // locking collar
                new Vector2(0.0215f, 0.022f),
                new Vector2(0.0190f, 0.024f),
                new Vector2(0.0190f, 0.158f), // main tube
                new Vector2(0.0170f, 0.162f)
            }, 24);
            AddMeshPart(rig.Suppressor, "SuppressorTube", supMesh, rig.MatSteelDark, Vector3.zero, Quaternion.identity);
            AddColliderBox(rig.Suppressor, new Vector3(0.08f, 0f, 0f), new Vector3(0.165f, 0.044f, 0.044f));

            // EOTech EXPS3 Holographic Sight
            rig.HoloSightEXPS3 = CreatePartRoot(rig, PartId.HoloSightEXPS3, rig.UpperReceiver, new Vector3(0.045f, 0.062f, 0f), Quaternion.identity, false);
            rig.HoloSightEXPS3.GetComponent<HK416PartTag>().isExternalAttachment = true;
            AddMeshPart(rig.HoloSightEXPS3, "HoloBase",
                HK416MeshLibrary.CreateBeveledBox(0.088f, 0.016f, 0.032f, 0.003f),
                rig.MatReceiverBody, new Vector3(0f, 0.008f, 0f), Quaternion.identity);
            AddMeshPart(rig.HoloSightEXPS3, "HoloHoodLeft",
                HK416MeshLibrary.CreateBeveledBox(0.062f, 0.036f, 0.005f, 0.0015f),
                rig.MatSteelDark, new Vector3(-0.004f, 0.032f, 0.016f), Quaternion.identity);
            AddMeshPart(rig.HoloSightEXPS3, "HoloHoodRight",
                HK416MeshLibrary.CreateBeveledBox(0.062f, 0.036f, 0.005f, 0.0015f),
                rig.MatSteelDark, new Vector3(-0.004f, 0.032f, -0.016f), Quaternion.identity);
            AddMeshPart(rig.HoloSightEXPS3, "HoloHoodTop",
                HK416MeshLibrary.CreateBeveledBox(0.062f, 0.005f, 0.037f, 0.0015f),
                rig.MatSteelDark, new Vector3(-0.004f, 0.050f, 0f), Quaternion.identity);

            // Emissive holographic reticle window
            var reticleGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(reticleGo.GetComponent<Collider>());
            reticleGo.name = "HoloReticle";
            reticleGo.transform.SetParent(rig.HoloSightEXPS3, false);
            reticleGo.transform.localPosition = new Vector3(-0.004f, 0.032f, 0f);
            reticleGo.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            reticleGo.transform.localScale = new Vector3(0.025f, 0.025f, 1f);
            var retMat = new Material(Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default"));
            retMat.mainTexture = HK416ProceduralTextures.GetHoloReticleTexture();
            retMat.color = new Color(1f, 0.25f, 0.2f, 0.95f);
            reticleGo.GetComponent<Renderer>().sharedMaterial = retMat;
            rig.HoloReticleQuad = reticleGo.transform;
            AddColliderBox(rig.HoloSightEXPS3, new Vector3(0f, 0.028f, 0f), new Vector3(0.092f, 0.056f, 0.040f));

            // HK416 Flip-up Iron Sights (Front on Handguard, Rear on Upper)
            var ironRoot = CreatePartRoot(rig, PartId.IronSights, rig.UpperReceiver, new Vector3(0f, 0.062f, 0f), Quaternion.identity, false);
            rig.IronSightRearPivot = new GameObject("RearIronPivot").transform;
            rig.IronSightRearPivot.SetParent(ironRoot, false);
            rig.IronSightRearPivot.localPosition = new Vector3(-0.072f, 0f, 0f);
            AddMeshPart(rig.IronSightRearPivot, "RearDrumSight",
                HK416MeshLibrary.CreateBeveledBox(0.024f, 0.030f, 0.022f, 0.003f),
                rig.MatSteelDark, new Vector3(0f, 0.015f, 0f), Quaternion.identity);

            rig.IronSightFrontPivot = new GameObject("FrontIronPivot").transform;
            rig.IronSightFrontPivot.SetParent(rig.QuadRailHandguard, false);
            rig.IronSightFrontPivot.localPosition = new Vector3(0.096f, 0.030f, 0f);
            AddMeshPart(rig.IronSightFrontPivot, "FrontPostSight",
                HK416MeshLibrary.CreateBeveledBox(0.020f, 0.032f, 0.020f, 0.003f),
                rig.MatSteelDark, new Vector3(0f, 0.016f, 0f), Quaternion.identity);
            AddColliderBox(ironRoot, new Vector3(-0.072f, 0.015f, 0f), new Vector3(0.030f, 0.036f, 0.028f));

            // AN/PEQ-15 Laser Module
            rig.PEQ15Laser = CreatePartRoot(rig, PartId.PEQ15Laser, rig.QuadRailHandguard, new Vector3(0.052f, 0.032f, -0.004f), Quaternion.identity, false);
            rig.PEQ15Laser.GetComponent<HK416PartTag>().isExternalAttachment = true;
            AddMeshPart(rig.PEQ15Laser, "PEQ15Body",
                HK416MeshLibrary.CreateBeveledBox(0.082f, 0.022f, 0.044f, 0.004f),
                rig.MatPolymer, new Vector3(0f, 0.011f, 0f), Quaternion.identity);
            AddColliderBox(rig.PEQ15Laser, new Vector3(0f, 0.012f, 0f), new Vector3(0.086f, 0.028f, 0.048f));

            var beamGo = new GameObject("LaserBeam");
            beamGo.transform.SetParent(rig.PEQ15Laser, false);
            beamGo.transform.localPosition = new Vector3(0.042f, 0.012f, -0.012f);
            rig.LaserBeam = beamGo.AddComponent<LineRenderer>();
            rig.LaserBeam.useWorldSpace = true;
            rig.LaserBeam.positionCount = 2;
            rig.LaserBeam.startWidth = 0.0022f;
            rig.LaserBeam.endWidth = 0.0014f;
            rig.LaserBeam.sharedMaterial = rig.MatLaserEmissive;
            rig.LaserBeam.enabled = false;

            var dotGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.Destroy(dotGo.GetComponent<Collider>());
            dotGo.name = "LaserHitDot";
            dotGo.transform.SetParent(rig.WeaponRoot, false);
            dotGo.transform.localScale = Vector3.one * 0.010f;
            dotGo.GetComponent<Renderer>().sharedMaterial = rig.MatLaserEmissive;
            dotGo.SetActive(false);
            rig.LaserDot = dotGo.transform;

            // TangoDown Vertical Foregrip
            rig.VerticalForegrip = CreatePartRoot(rig, PartId.VerticalForegrip, rig.QuadRailHandguard, new Vector3(-0.022f, -0.030f, 0f), Quaternion.identity, false);
            rig.VerticalForegrip.GetComponent<HK416PartTag>().isExternalAttachment = true;
            AddMeshPart(rig.VerticalForegrip, "ForegripShaft",
                HK416MeshLibrary.CreateLatheAlongX(new[]
                {
                    new Vector2(0.0155f, -0.095f),
                    new Vector2(0.0155f, -0.012f),
                    new Vector2(0.0190f,  0.000f)
                }, 16),
                rig.MatPolymer, Vector3.zero, Quaternion.Euler(0f, 0f, 90f));
            AddColliderBox(rig.VerticalForegrip, new Vector3(0f, -0.048f, 0f), new Vector3(0.042f, 0.100f, 0.042f));
        }

        private static void BuildVFX(HK416Rig rig)
        {
            var stdAnchor = new GameObject("StandardMuzzleAnchor").transform;
            stdAnchor.SetParent(rig.FlashHider, false);
            stdAnchor.localPosition = new Vector3(0.052f, 0f, 0f);
            rig.StandardMuzzleAnchor = stdAnchor;

            var supAnchor = new GameObject("SuppressorMuzzleAnchor").transform;
            supAnchor.SetParent(rig.Suppressor, false);
            supAnchor.localPosition = new Vector3(0.165f, 0f, 0f);
            rig.SuppressorMuzzleAnchor = supAnchor;

            var ejAnchor = new GameObject("EjectionPortAnchor").transform;
            ejAnchor.SetParent(rig.UpperReceiver, false);
            ejAnchor.localPosition = HK416Constants.EjectionPortLocalPos;
            rig.EjectionPortTransform = ejAnchor;

            var flashGroup = new GameObject("MuzzleFlashGroup").transform;
            flashGroup.SetParent(stdAnchor, false);
            rig.MuzzleFlashGroup = flashGroup;

            // 4-star muzzle flash geometry
            Mesh spike = HK416MeshLibrary.CreateLatheAlongX(new[]
            {
                new Vector2(0.002f, 0.000f),
                new Vector2(0.028f, 0.025f),
                new Vector2(0.001f, 0.145f)
            }, 8);
            AddMeshPart(flashGroup, "FlashCore", spike, rig.MatFlashEmissive, Vector3.zero, Quaternion.identity);
            AddMeshPart(flashGroup, "FlashCrossA", spike, rig.MatFlashEmissive, Vector3.zero, Quaternion.Euler(0f, 32f, 0f));
            AddMeshPart(flashGroup, "FlashCrossB", spike, rig.MatFlashEmissive, Vector3.zero, Quaternion.Euler(0f, -32f, 0f));
            AddMeshPart(flashGroup, "FlashCrossC", spike, rig.MatFlashEmissive, Vector3.zero, Quaternion.Euler(0f, 0f, 32f));
            AddMeshPart(flashGroup, "FlashCrossD", spike, rig.MatFlashEmissive, Vector3.zero, Quaternion.Euler(0f, 0f, -32f));

            var lightGo = new GameObject("MuzzleFlashLight");
            lightGo.transform.SetParent(flashGroup, false);
            lightGo.transform.localPosition = new Vector3(0.04f, 0.02f, 0f);
            rig.MuzzleFlashLight = lightGo.AddComponent<Light>();
            rig.MuzzleFlashLight.type = LightType.Point;
            rig.MuzzleFlashLight.color = new Color(1.0f, 0.68f, 0.25f);
            rig.MuzzleFlashLight.range = 3.2f;
            rig.MuzzleFlashLight.intensity = 4.0f;

            var smokeGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.Destroy(smokeGo.GetComponent<Collider>());
            smokeGo.name = "MuzzleSmokePuff";
            smokeGo.transform.SetParent(stdAnchor, false);
            smokeGo.transform.localScale = Vector3.one * 0.045f;
            var smokeMat = new Material(rig.MatXRayShell);
            smokeMat.SetColor("_Color", new Color(0.65f, 0.68f, 0.72f, 0.25f));
            smokeMat.SetColor("_RimColor", new Color(0.75f, 0.78f, 0.82f, 0.35f));
            smokeMat.SetFloat("_Alpha", 0.20f);
            smokeGo.GetComponent<Renderer>().sharedMaterial = smokeMat;
            smokeGo.SetActive(false);
            rig.MuzzleSmokePuff = smokeGo.transform;

            flashGroup.gameObject.SetActive(false);
        }

        public static void ApplyFinish(HK416Rig rig, FinishStyle finish)
        {
            Color receiverCol;
            Color handguardCol;
            Color polymerCol;

            switch (finish)
            {
                case FinishStyle.RAL8000_FDE:
                    receiverCol = new Color(0.42f, 0.34f, 0.22f);
                    handguardCol = new Color(0.45f, 0.36f, 0.23f);
                    polymerCol = new Color(0.38f, 0.31f, 0.21f);
                    break;
                case FinishStyle.TwoTone:
                    receiverCol = new Color(0.115f, 0.12f, 0.13f);
                    handguardCol = new Color(0.44f, 0.36f, 0.24f);
                    polymerCol = new Color(0.28f, 0.24f, 0.18f);
                    break;
                case FinishStyle.MatteBlack:
                default:
                    receiverCol = new Color(0.105f, 0.11f, 0.12f);
                    handguardCol = new Color(0.12f, 0.125f, 0.135f);
                    polymerCol = new Color(0.095f, 0.10f, 0.105f);
                    break;
            }

            rig.MatReceiverBody.SetColor("_Color", receiverCol);
            rig.MatHandguard.SetColor("_Color", handguardCol);
            rig.MatPolymer.SetColor("_Color", polymerCol);
        }

        public static void SetXRayCutaway(HK416Rig rig, float amount)
        {
            if (rig.MatXRayShell != null)
            {
                float alpha = Mathf.Lerp(0.32f, 0.11f, amount);
                rig.MatXRayShell.SetFloat("_Alpha", alpha);
            }
            for (int i = 0; i < rig.AllTags.Count; i++)
                rig.AllTags[i].SetXRayAmount(amount);
        }

        public static void SetWindowMagazine(HK416Rig rig, bool translucent)
        {
            if (rig.MagazineShellRenderer == null) return;
            var tag = rig.MagazineRoot.GetComponent<HK416PartTag>();
            Material targetMat = translucent ? rig.MatWindowMag : rig.MatSteelDark;
            rig.MagazineShellRenderer.sharedMaterial = targetMat;
            if (tag != null) tag.UpdateBaseMaterial(targetMat);
        }

        private static Transform CreatePartRoot(HK416Rig rig, PartId id, Transform parent, Vector3 localPos, Quaternion localRot, bool xrayShell)
        {
            var go = new GameObject(id.ToString());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var tag = go.AddComponent<HK416PartTag>();
            tag.partId = id;
            tag.supportsXRay = xrayShell;
            // Renderers added right after; CacheRestTransform called after child meshes? Let's refresh via helper in AddMeshPart or finalize below
            // We'll cache parent/pos/rot immediately and update renderers dynamically in RegisterRenderer!
            tag.CacheRestTransform(id, xrayShell, rig.MatXRayShell);
            rig.PartTags[id] = tag;
            rig.AllTags.Add(tag);
            return go.transform;
        }

        private static GameObject AddMeshPart(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            // Re-cache renderers on owning HK416PartTag
            var tag = parent.GetComponent<HK416PartTag>();
            if (tag != null)
            {
                tag.CacheRestTransform(tag.partId, tag.supportsXRay, null);
                // Preserve MatXRayShell by fetching via parent? Wait — passing null would overwrite _xrayMaterial!
            }
            return go;
        }

        private static void AddColliderBox(Transform parent, Vector3 center, Vector3 size)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }
    }
}