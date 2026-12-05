using System.Collections.Generic;
using UnityEngine;
using HK416Simulator.Core;
using HK416Simulator.Model;

namespace HK416Simulator.Simulation
{
    /// <summary>
    /// Pooled ballistic 5.56x45mm brass casing ejection & workbench bounce simulator.
    /// Zero allocations during rapid full-auto fire.
    /// </summary>
    public class HK416BrassCasing : MonoBehaviour
    {
        private class CasingInstance
        {
            public Transform tr;
            public Vector3 velocity;
            public Vector3 angularVel;
            public float age;
            public bool active;
            public bool bounced;
        }

        private readonly List<CasingInstance> _pool = new List<CasingInstance>();
        private HK416AudioController _audio;
        private Mesh _spentCaseMesh;
        private Mesh _liveCartridgeMesh;
        private Material _brassMat;
        private float _timeScale = 1f;

        public void Initialize(HK416Rig rig, HK416AudioController audioCtrl)
        {
            _audio = audioCtrl;
            _brassMat = rig.MatBrass;

            // Spent 5.56mm brass casing profile (no projectile)
            _spentCaseMesh = HK416MeshLibrary.CreateLatheAlongX(new[]
            {
                new Vector2(0.0047f, -0.0225f),
                new Vector2(0.0047f, -0.0212f),
                new Vector2(0.0039f, -0.0205f),
                new Vector2(0.0047f, -0.0192f),
                new Vector2(0.0045f,  0.0035f),
                new Vector2(0.0031f,  0.0085f),
                new Vector2(0.0031f,  0.0165f)
            }, 12, true);
            _liveCartridgeMesh = HK416MeshLibrary.CreateCartridge556();

            for (int i = 0; i < 24; i++)
            {
                var go = new GameObject($"BrassCasing_{i}");
                go.transform.SetParent(transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _spentCaseMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _brassMat;
                go.SetActive(false);

                _pool.Add(new CasingInstance
                {
                    tr = go.transform,
                    active = false
                });
            }
        }

        public void SetTimeScale(float scale)
        {
            _timeScale = Mathf.Clamp(scale, 0.02f, 1.0f);
        }

        public void SpawnEjected(Vector3 worldPos, Quaternion worldRot, Vector3 rightAxis, Vector3 upAxis, Vector3 forwardAxis, bool liveRound = false)
        {
            CasingInstance slot = null;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].active)
                {
                    slot = _pool[i];
                    break;
                }
            }
            if (slot == null) slot = _pool[0];

            var mf = slot.tr.GetComponent<MeshFilter>();
            if (mf != null)
                mf.sharedMesh = liveRound ? _liveCartridgeMesh : _spentCaseMesh;

            slot.tr.position = worldPos;
            slot.tr.rotation = worldRot;
            slot.tr.gameObject.SetActive(true);
            slot.active = true;
            slot.bounced = false;
            slot.age = 0f;

            // Authentic HK416 3-4 o'clock deflector ejection arc
            float ejectSpeed = liveRound ? Random.Range(0.75f, 1.05f) : Random.Range(1.45f, 2.05f);
            slot.velocity = rightAxis * ejectSpeed
                          + upAxis * Random.Range(0.85f, 1.35f)
                          - forwardAxis * Random.Range(0.35f, 0.75f);
            slot.angularVel = new Vector3(
                Random.Range(-720f, 720f),
                Random.Range(520f, 1180f),
                Random.Range(-640f, 640f));
        }

        private void Update()
        {
            float dt = Time.deltaTime * _timeScale;
            if (dt <= 0f) return;

            float floorY = HK416Constants.WorkbenchSurfaceY + 0.012f;
            for (int i = 0; i < _pool.Count; i++)
            {
                var c = _pool[i];
                if (!c.active) continue;

                c.age += dt;
                if (c.age >= 3.2f)
                {
                    c.active = false;
                    c.tr.gameObject.SetActive(false);
                    continue;
                }

                c.velocity.y -= 9.81f * dt;
                Vector3 nextPos = c.tr.position + c.velocity * dt;

                if (nextPos.y <= floorY)
                {
                    nextPos.y = floorY;
                    if (!c.bounced && Mathf.Abs(c.velocity.y) > 0.35f)
                    {
                        c.bounced = true;
                        if (_audio != null)
                            _audio.Play(SfxType.BrassClink, 0.32f, 0.12f, true);
                    }
                    c.velocity.y = Mathf.Abs(c.velocity.y) * 0.42f;
                    c.velocity.x *= 0.72f;
                    c.velocity.z *= 0.72f;
                    c.angularVel *= 0.55f;
                    if (c.velocity.y < 0.08f)
                    {
                        c.velocity.y = 0f;
                        c.angularVel = Vector3.zero;
                    }
                }

                c.tr.position = nextPos;
                c.tr.Rotate(c.angularVel * dt, Space.Self);
            }
        }
    }
}