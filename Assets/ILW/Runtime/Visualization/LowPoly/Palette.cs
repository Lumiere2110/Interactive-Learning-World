using System.Collections.Generic;
using UnityEngine;

namespace ILW.Visualization.LowPoly
{
    /// <summary>
    /// 色ごとのマテリアルを使い回す。基になるマテリアルは Resources/ILW/ILW_Lit（Standard シェーダー、
    /// エディタスクリプト ILW.Editor.ProjectSetup が作る）。ビルドに Standard シェーダーを確実に含めるため、
    /// Shader.Find ではなくこのアセットを基にする。
    /// </summary>
    public static class Palette
    {
        public const string BaseMaterialPath = "ILW/ILW_Lit";

        // 研究施設の配色（自作）
        public static readonly Color Floor = new Color(0.68f, 0.72f, 0.76f);
        public static readonly Color FloorAccent = new Color(0.56f, 0.61f, 0.67f);
        public static readonly Color Wall = new Color(0.90f, 0.92f, 0.94f);
        public static readonly Color Trim = new Color(0.25f, 0.32f, 0.40f);
        public static readonly Color Metal = new Color(0.55f, 0.60f, 0.66f);
        public static readonly Color Coat = new Color(0.95f, 0.96f, 0.97f);
        public static readonly Color Shirt = new Color(0.20f, 0.42f, 0.70f);
        public static readonly Color Pants = new Color(0.22f, 0.24f, 0.30f);
        public static readonly Color Skin = new Color(0.96f, 0.80f, 0.68f);
        public static readonly Color Hair = new Color(0.20f, 0.15f, 0.12f);
        public static readonly Color Shoes = new Color(0.12f, 0.12f, 0.14f);

        /// <summary>分野ごとの色（ゾーンの床・ブースの光）。</summary>
        public static readonly Color Mathematics = new Color(0.25f, 0.55f, 0.95f);
        public static readonly Color Physics = new Color(0.95f, 0.45f, 0.25f);
        public static readonly Color Information = new Color(0.30f, 0.80f, 0.45f);
        public static readonly Color Engineering = new Color(0.85f, 0.70f, 0.20f);

        private static Material baseMaterial;
        private static readonly Dictionary<(Color, float), Material> Cache = new Dictionary<(Color, float), Material>();

        /// <summary>色（と発光の強さ）に対応するマテリアル。同じ指定なら同じインスタンスを返す。</summary>
        public static Material Get(Color color, float emission = 0f)
        {
            if (Cache.TryGetValue((color, emission), out var m) && m != null) return m;
            m = new Material(Base) { name = "ILW_" + ColorUtility.ToHtmlStringRGB(color) + (emission > 0 ? "_E" : "") };
            m.color = color;
            m.SetFloat("_Glossiness", 0.25f);
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            Cache[(color, emission)] = m;
            return m;
        }

        private static Material Base
        {
            get
            {
                if (baseMaterial != null) return baseMaterial;
                baseMaterial = Resources.Load<Material>(BaseMaterialPath);
                if (baseMaterial == null)
                {
                    // エディタでセットアップ前に動かした場合の代わり（ビルドでは使われない想定）
                    Debug.LogWarning("[ILW] " + BaseMaterialPath + " が無いので Standard シェーダーを直接使う。ILW > Setup Project を実行すること。");
                    baseMaterial = new Material(Shader.Find("Standard"));
                }
                return baseMaterial;
            }
        }

        /// <summary>メッシュを持つ GameObject を作る。</summary>
        public static GameObject CreateMeshObject(string name, Mesh mesh, Color color, Transform parent, float emission = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Get(color, emission);
            return go;
        }
    }
}
