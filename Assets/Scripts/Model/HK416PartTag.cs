using System.Collections.Generic;
using UnityEngine;
using HK416Simulator.Core;

namespace HK416Simulator.Model
{
    /// <summary>
    /// Attached to every interactive/inspectable HK416 sub-assembly to store its PartId,
    /// assembled rest transform, original materials, and runtime highlight/X-Ray state.
    /// </summary>
    public class HK416PartTag : MonoBehaviour
    {
        public PartId partId;
        public Transform assembledParent;
        public Vector3 assembledLocalPos;
        public Quaternion assembledLocalRot;
        public bool supportsXRay;
        public bool isExternalAttachment;

        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly List<Material> _normalMaterials = new List<Material>();
        private Material _xrayMaterial;
        private bool _xrayActive;
        private float _highlightStrength;
        private Color _highlightColor = new Color(1.0f, 0.68f, 0.15f, 1.0f);

        public void CacheRestTransform(PartId id, bool xrayShell, Material xrayMat)
        {
            partId = id;
            assembledParent = transform.parent;
            assembledLocalPos = transform.localPosition;
            assembledLocalRot = transform.localRotation;
            supportsXRay = xrayShell;
            if (xrayMat != null)
                _xrayMaterial = xrayMat;

            _renderers.Clear();
            _normalMaterials.Clear();
            var rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                // Do not override child parts that have their own HK416PartTag
                var ownTag = rends[i].GetComponentInParent<HK416PartTag>();
                if (ownTag != this) continue;
                _renderers.Add(rends[i]);
                _normalMaterials.Add(rends[i].sharedMaterial);
            }
        }

        public void UpdateBaseMaterial(Material mat)
        {
            for (int i = 0; i < _normalMaterials.Count; i++)
            {
                _normalMaterials[i] = mat;
                if (!_xrayActive && _renderers[i] != null)
                    _renderers[i].sharedMaterial = mat;
            }
        }

        public void SetXRayAmount(float amount)
        {
            if (!supportsXRay || _xrayMaterial == null) return;
            bool enable = amount > 0.05f;
            if (enable != _xrayActive)
            {
                _xrayActive = enable;
                for (int i = 0; i < _renderers.Count; i++)
                {
                    if (_renderers[i] == null) continue;
                    _renderers[i].sharedMaterial = enable ? _xrayMaterial : _normalMaterials[i];
                }
            }
        }

        public void SetHighlight(bool active, Color color, float strength = 0.85f)
        {
            _highlightStrength = active ? strength : 0f;
            _highlightColor = color;
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].GetPropertyBlock(block);
                block.SetColor("_HighlightColor", _highlightColor);
                block.SetFloat("_HighlightStrength", _highlightStrength);
                _renderers[i].SetPropertyBlock(block);
            }
        }
    }
}