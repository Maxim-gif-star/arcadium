using UnityEngine;

namespace Arcadium
{
    /// <summary>Runtime-safe material / primitive helpers shared by the 3D arena, boss rig and HUD.</summary>
    public static class ArcFx
    {
        public static Material Lit(Color color, float smoothness = 0.35f, float metallic = 0.05f, Texture tex = null)
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Diffuse") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.color = Color.white;
            }
            return mat;
        }

        public static Material Glow(Color color)
        {
            var shader = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            return mat;
        }

        /// <summary>Alpha-blended, tinted by color (Sprites/Default honours _Color and vertex colour).</summary>
        public static Material Translucent(Color color)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            mat.color = color;
            return mat;
        }

        public static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        public static void SafeTag(GameObject go, string tag)
        {
            try { go.tag = tag; }
            catch (UnityException) { }
        }

        public static void SafeLayer(GameObject go, string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0) go.layer = layer;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos,
            Vector3 localEuler, Vector3 localScale, Material mat, bool keepCollider = false, string layer = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = Quaternion.Euler(localEuler);
            tr.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (!keepCollider && col != null) Kill(col);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            if (!string.IsNullOrEmpty(layer)) SafeLayer(go, layer);
            return go;
        }

        public static Font UiFont()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                   ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }
}
