using System;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace TurkishSignBuilder.Geometry.Unity
{
    /// <summary>
    /// Opak HDRP malzemeleri. Oyunun derlenmiş HDRP/Lit'inde alfa, çift yüz ve normal map varyantları yoktur; bu yüzden
    /// yalnızca _BaseColor, _BaseColorMap, _Metallic ve _Smoothness kullanılır.
    /// </summary>
    internal sealed class SignMaterials
    {
        private const string LitShader = "HDRP/Lit";

        /// <summary>Oyunun kendi yüzey shader'ı; aynı özellik adlarını kullanır.</summary>
        private const string FallbackShader = "BH/SG_DefaultShader";

        private static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int s_BaseColorMap = Shader.PropertyToID("_BaseColorMap");
        private static readonly int s_Metallic = Shader.PropertyToID("_Metallic");
        private static readonly int s_Smoothness = Shader.PropertyToID("_Smoothness");

        private readonly Shader m_Shader;

        public Material Steel { get; }
        public Material Concrete { get; }

        private static readonly Color s_HoverColor = new Color(1, 0.9f, 0.3f);
        private static readonly Color s_SelectionColor = new Color(1, 0.45f, 0.05f);

        // Tonlar yalnızca o çizim için geçerlidir; malzemeler tüm tabelalarda ortak kalır.
        private readonly MaterialPropertyBlock m_GhostTint = CreateTint(new Color(0.62f, 0.85f, 1));
        private readonly MaterialPropertyBlock m_HoverTint = CreateTint(s_HoverColor);
        private readonly MaterialPropertyBlock m_SelectionTint = CreateTint(s_SelectionColor);
        private readonly Material m_HoverFrame;
        private readonly Material m_SelectionFrame;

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
        }

        /// <summary>Taşıyıcının rengi; normal tabelada null.</summary>
        public MaterialPropertyBlock GetTint(SignLook look)
        {
            switch (look)
            {
                case SignLook.Ghost: return m_GhostTint;
                case SignLook.Hovered: return m_HoverTint;
                case SignLook.Selected: return m_SelectionTint;
                default: return null;
            }
        }

        /// <summary>Levhayı saran çerçevenin malzemesi; vurgulanmayan tabelada null.</summary>
        public Material GetFrame(SignLook look)
        {
            return look == SignLook.Hovered ? m_HoverFrame : look == SignLook.Selected ? m_SelectionFrame : null;
        }

        private static MaterialPropertyBlock CreateTint(Color color)
        {
            var tint = new MaterialPropertyBlock();
            tint.SetColor(s_BaseColor, color);
            return tint;
        }

        public Material CreateFace(Texture2D texture)
        {
            var material = Create("Face", Color.white, 0, 0.3f);
            material.SetTexture(s_BaseColorMap, texture);
            return material;
        }

        private Material Create(string name, Color color, float metallic, float smoothness)
        {
            var material = new Material(m_Shader) { name = "TurkishSign" + name, hideFlags = HideFlags.HideAndDontSave };
            material.SetColor(s_BaseColor, color);
            material.SetFloat(s_Metallic, metallic);
            material.SetFloat(s_Smoothness, smoothness);
            if (m_Shader.name == LitShader)
                HDMaterial.ValidateMaterial(material); // Anahtar sözcükleri ve stencil değerlerini özelliklerden kurar.
            return material;
        }

        public void Destroy()
        {
            Object.Destroy(Steel);
            Object.Destroy(Concrete);
            Object.Destroy(m_HoverFrame);
            Object.Destroy(m_SelectionFrame);
        }
    }
}
