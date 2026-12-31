using System;
using System.Collections.Generic;
using Game.Rendering;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace TurkishSignBuilder.Geometry.Unity
{
    /// <summary>
    /// Opak HDRP malzemeleri. Oyunun derlenmiş HDRP/Lit'inde alfa, çift yüz ve normal map varyantları yoktur; bu yüzden
    /// yalnızca _BaseColor, _BaseColorMap, _Metallic ve _Smoothness kullanılır.
    /// Emisyon haritasının varyantı da yoktur. Levhalar bunun yerine _AlbedoAffectEmissive ile kendi dokularından parlar;
    /// bu terim her varyantta hesaplandığı için ek doku, çizim veya anahtar sözcük gerektirmez.
    /// Çıkartmaları (şerit çizgileri, zemin yüzeyleri) kapatan varyant da yoktur: shader o pikseldeki çıkartmayı hep okur.
    /// Levha bu yüzden çıkartmalardan önceki derinlik geçişine girmeli ve hiçbirinin hedeflemediği katmanda olmalıdır.
    /// </summary>
    internal sealed class SignMaterials
    {
        private const string LitShader = "HDRP/Lit";

        /// <summary>
        /// HDRenderQueue.Priority.OpaqueDecal. Shader'ın kendi kuyruğu 2000'dir ve oyun çıkartmaları yansıtmadan önce yalnızca
        /// 2225-2500 arasının derinliğini çizer; 2000'de kalan levhanın üstünde arkasındaki yolun çizgileri görünür.
        /// </summary>
        private const int OpaqueDecalQueue = 2225;

        /// <summary>Oyunun kendi yüzey shader'ı; aynı özellik adlarını kullanır.</summary>
        private const string FallbackShader = "BH/SG_DefaultShader";

        private static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int s_BaseColorMap = Shader.PropertyToID("_BaseColorMap");
        private static readonly int s_Metallic = Shader.PropertyToID("_Metallic");
        private static readonly int s_Smoothness = Shader.PropertyToID("_Smoothness");

        /// <summary>Oyunun shader'a eklediği tam sayı; bitleri float olarak verilir (ManagedBatchSystem de böyle yazar).</summary>
        private static readonly int s_DecalLayerMask = Shader.PropertyToID("colossal_DecalLayerMask");
        private static readonly float s_NoDecals = math.asfloat((int)DecalLayers.Other);
        private static readonly int s_EmissiveColor = Shader.PropertyToID("_EmissiveColor");
        private static readonly int s_AlbedoAffectEmissive = Shader.PropertyToID("_AlbedoAffectEmissive");
        private static readonly int s_EmissiveExposureWeight = Shader.PropertyToID("_EmissiveExposureWeight");

        private readonly Shader m_Shader;
        private readonly List<Material> m_Faces = new List<Material>();

        /// <summary>Levhanın beyaz yerlerinin kendi ışığı (cd/m²).</summary>
        private float m_Glow;

        public Material Steel { get; }
        public Material Concrete { get; }

        private static readonly Color s_HoverColor = new Color(1, 0.9f, 0.3f);
        private static readonly Color s_SelectionColor = new Color(1, 0.45f, 0.05f);

        // Tonlar yalnızca o çizim için geçerlidir; malzemeler tüm tabelalarda ortak kalır.
        private readonly MaterialPropertyBlock m_NoTint = CreateBlock();
        private readonly MaterialPropertyBlock m_GhostTint = CreateTint(new Color(0.62f, 0.85f, 1));
        private readonly MaterialPropertyBlock m_HoverTint = CreateTint(s_HoverColor);
        private readonly MaterialPropertyBlock m_SelectionTint = CreateTint(s_SelectionColor);
        private readonly Material m_HoverFrame;
        private readonly Material m_SelectionFrame;

        /// <summary>İmlecin altındaki ve okunmuş yol noktasının işaretleri; gece de seçilsin diye kendileri parlar.</summary>
        public Material RoadHover { get; }
        public Material RoadRead { get; }

        public string ShaderName => m_Shader.name;

        public SignMaterials()
        {
            m_Shader = Shader.Find(LitShader);
            if (m_Shader == null)
                m_Shader = Shader.Find(FallbackShader);
            if (m_Shader == null)
                throw new InvalidOperationException($"Neither {LitShader} nor {FallbackShader} is available");

            Steel = Create("Steel", new Color(0.62f, 0.64f, 0.66f), 0.35f, 0.4f);
            Concrete = Create("Concrete", new Color(0.55f, 0.54f, 0.52f), 0, 0.12f);
            m_HoverFrame = Create("HoverFrame", s_HoverColor, 0, 0.3f);
            m_SelectionFrame = Create("SelectionFrame", s_SelectionColor, 0, 0.3f);
            RoadHover = CreateMarker("RoadHover", new Color(1, 0.8f, 0.1f));
            RoadRead = CreateMarker("RoadRead", new Color(0.1f, 0.6f, 1));
        }

        private Material CreateMarker(string name, Color color)
        {
            const float luminance = 2; // cd/m²; gündüz pozlamasında görünmez, gece rengi okutur.

            var material = Create(name, color, 0, 0.1f);
            if (material.HasProperty(s_EmissiveColor))
                material.SetColor(s_EmissiveColor, color * luminance);
            return material;
        }

        /// <summary>Rengi değiştirmeyen çizim özellikleri; her çizim bir blok kullanır, yoksa çıkartma katmanı belirsiz kalır.</summary>
        public MaterialPropertyBlock NoTint => m_NoTint;

        /// <summary>Taşıyıcının rengi.</summary>
        public MaterialPropertyBlock GetTint(SignLook look)
        {
            switch (look)
            {
                case SignLook.Ghost: return m_GhostTint;
                case SignLook.Hovered: return m_HoverTint;
                case SignLook.Selected: return m_SelectionTint;
                default: return m_NoTint;
            }
        }

        /// <summary>Levhayı saran çerçevenin malzemesi; vurgulanmayan tabelada null.</summary>
        public Material GetFrame(SignLook look)
        {
            return look == SignLook.Hovered ? m_HoverFrame : look == SignLook.Selected ? m_SelectionFrame : null;
        }

        private static MaterialPropertyBlock CreateTint(Color color)
        {
            var tint = CreateBlock();
            tint.SetColor(s_BaseColor, color);
            return tint;
        }

        /// <summary>
        /// Özellik shader'ın listesinde bulunmadığından malzemede kaybolabilir; blok, adını shader'ın kendi tablosunda arar.
        /// </summary>
        private static MaterialPropertyBlock CreateBlock()
        {
            var block = new MaterialPropertyBlock();
            block.SetFloat(s_DecalLayerMask, s_NoDecals);
            return block;
        }

        public Material CreateFace(Texture2D texture)
        {
            var material = Create("Face", Color.white, 0, 0.3f);
            material.SetTexture(s_BaseColorMap, texture);
            if (material.HasProperty(s_AlbedoAffectEmissive))
                material.SetFloat(s_AlbedoAffectEmissive, 1);
            if (material.HasProperty(s_EmissiveExposureWeight))
                material.SetFloat(s_EmissiveExposureWeight, 1); // Fiziksel birim: gündüz pozlaması ışığı kendiliğinden yok eder.
            ApplyGlow(material);
            m_Faces.Add(material);
            return material;
        }

        public void DestroyFace(Material material)
        {
            m_Faces.Remove(material);
            Object.Destroy(material);
        }

        /// <summary>Tüm levhaların gece parlaklığı; değer değişmediyse hiçbir şey yapmaz.</summary>
        public void SetGlow(float glow)
        {
            if (m_Glow == glow)
                return;

            m_Glow = glow;
            m_Faces.ForEach(ApplyGlow);
        }

        private void ApplyGlow(Material material)
        {
            // Rengin levhanın dokusundan gelmediği bir shader'da düz beyaz parlamaktansa hiç parlamaz.
            if (material.HasProperty(s_EmissiveColor) && material.HasProperty(s_AlbedoAffectEmissive))
                material.SetColor(s_EmissiveColor, new Color(m_Glow, m_Glow, m_Glow));
        }

        private Material Create(string name, Color color, float metallic, float smoothness)
        {
            var material = new Material(m_Shader) { name = "TurkishSign" + name, hideFlags = HideFlags.HideAndDontSave };
            material.SetColor(s_BaseColor, color);
            material.SetFloat(s_Metallic, metallic);
            material.SetFloat(s_Smoothness, smoothness);
            material.SetFloat(s_DecalLayerMask, s_NoDecals);
            if (m_Shader.name == LitShader)
            {
                HDMaterial.ValidateMaterial(material); // Anahtar sözcükleri ve stencil değerlerini özelliklerden kurar; kuyruğa dokunmaz.
                material.renderQueue = OpaqueDecalQueue;
            }

            return material;
        }

        public void Destroy()
        {
            Object.Destroy(Steel);
            Object.Destroy(Concrete);
            Object.Destroy(m_HoverFrame);
            Object.Destroy(m_SelectionFrame);
            Object.Destroy(RoadHover);
            Object.Destroy(RoadRead);
        }
    }
}
