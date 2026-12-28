using System;
using Brickora.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Brickora
{
    /// <summary>Toy plastic finishes: opaque, plus gold, clear and glitter. Caller caches and destroys returned materials.</summary>
    public static class BrickoraFinish
    {
        public static Color Palette(Ink ink)
        {
            var (r,g,b)=InkPalette.Rgb(ink);
            return new Color32(r,g,b,255);
        }
        public static Color BoardColor => new Color32(202,207,212,255);
        public static Color StudColor => new Color32(220,224,227,255);

        // Keep the board visually subordinate to the molded ABS-like parts.
        public static Material Plastic(Ink ink)
        {
            var m=Opaque(Palette(ink),ink==Ink.Gold?.86f:ink==Ink.Clear?.92f:ink==Ink.Glitter?.72f:.64f);
            if(ink==Ink.Gold&&m.HasProperty("_Metal"))m.SetFloat("_Metal",1);
            if(ink==Ink.Glitter&&m.HasProperty("_Sparkle"))m.SetFloat("_Sparkle",1);
            if(ink==Ink.Clear)SeeThrough(m);
            return m;
        }
        // Drawn after the opaque parts, without depth or a shadow of its own,
        // so the scene shows through. Other shaders keep it opaque.
        public static void SeeThrough(Material m)
        {
            if(!m.HasProperty("_Clear"))return;
            m.SetFloat("_Clear",1);
            m.SetFloat("_SrcBlend",(float)BlendMode.One);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.SetFloat("_ZWrite",0);
            m.SetOverrideTag("RenderType","Transparent");m.renderQueue=(int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster",false);
        }
        public static Material Board() => Opaque(BoardColor,.20f);
        public static Material Stud() => Opaque(StudColor,.30f);

        // Does not change render pipeline settings. URP shader availability
        // and build inclusion must be verified by the release owner.
        public static Material Opaque(Color color,float smoothness)
        {
            bool urp=GraphicsSettings.currentRenderPipeline!=null &&
                GraphicsSettings.currentRenderPipeline.GetType().Name=="UniversalRenderPipelineAsset";
            var template=urp?null:Resources.Load<Material>("BrickoraPlastic");
            var shader=template!=null?template.shader:Shader.Find(urp?"Universal Render Pipeline/Lit":"Standard");
            if(shader==null||!shader.isSupported)
                throw new InvalidOperationException("Brickora opaque material shader is unavailable.");
            var m=template!=null?new Material(template):new Material(shader);
            m.name="Brickora opaque finish";
            m.enableInstancing=true;
            // The serialized template is editable in Unity. Explicitly restore the
            // opaque dielectric contract so imported template state cannot turn
            // the board or brick bank into transparent or non-reflective objects.
            color.a=1f;
            if(m.HasProperty("_Mode"))m.SetFloat("_Mode",0);
            if(m.HasProperty("_Surface"))m.SetFloat("_Surface",0);
            if(m.HasProperty("_AlphaClip"))m.SetFloat("_AlphaClip",0);
            if(m.HasProperty("_SrcBlend"))m.SetInt("_SrcBlend",(int)BlendMode.One);
            if(m.HasProperty("_DstBlend"))m.SetInt("_DstBlend",(int)BlendMode.Zero);
            if(m.HasProperty("_ZWrite"))m.SetInt("_ZWrite",1);
            if(m.HasProperty("_SpecularHighlights"))m.SetFloat("_SpecularHighlights",1);
            if(m.HasProperty("_GlossyReflections"))m.SetFloat("_GlossyReflections",1);
            if(m.HasProperty("_EnvironmentReflections"))m.SetFloat("_EnvironmentReflections",1);
            foreach(string keyword in new[]{"_ALPHATEST_ON","_ALPHABLEND_ON","_ALPHAPREMULTIPLY_ON",
                "_SURFACE_TYPE_TRANSPARENT","_SPECULARHIGHLIGHTS_OFF","_GLOSSYREFLECTIONS_OFF","_ENVIRONMENTREFLECTIONS_OFF"})
                m.DisableKeyword(keyword);
            m.SetOverrideTag("RenderType","Opaque");
            m.renderQueue=(int)RenderQueue.Geometry;
            if(m.HasProperty("_Color"))m.SetColor("_Color",color);
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);
            if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",0);
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",Mathf.Clamp01(smoothness));
            if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",Mathf.Clamp01(smoothness));
            return m;
        }
    }
}
