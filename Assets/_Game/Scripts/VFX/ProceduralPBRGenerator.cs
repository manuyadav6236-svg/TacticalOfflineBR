using UnityEngine;

namespace TacticalBR.VFX
{
    public enum ProceduralMaterialType
    {
        MilitaryGrassDirt = 0,
        DistressedConcrete = 1,
        TacticalCamo = 2,
        GunmetalSteel = 3,
        Level3HelmetPolymer = 4
    }

    /// <summary>
    /// Zero-external-asset procedural PBR texture generator (albedo + bump + metallic/smoothness).
    /// Replaces flat unshaded colors with crisp gritty BGMI-style military surfaces.
    /// </summary>
    public static class ProceduralPBRGenerator
    {
        public static Material CreatePBRMaterial(ProceduralMaterialType type, int size = 128)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);

            Texture2D albedo = GenerateAlbedo(type, size);
            Texture2D bump = GenerateNormal(size, type == ProceduralMaterialType.GunmetalSteel ? 0.5f : 1.35f);

            mat.mainTexture = albedo;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", bump);
                mat.EnableKeyword("_NORMALMAP");
            }

            switch (type)
            {
                case ProceduralMaterialType.MilitaryGrassDirt:
                    SetPbrScalars(mat, 0.0f, 0.22f);
                    break;
                case ProceduralMaterialType.DistressedConcrete:
                    SetPbrScalars(mat, 0.05f, 0.28f);
                    break;
                case ProceduralMaterialType.TacticalCamo:
                    SetPbrScalars(mat, 0.12f, 0.36f);
                    break;
                case ProceduralMaterialType.GunmetalSteel:
                    SetPbrScalars(mat, 0.85f, 0.62f);
                    break;
                case ProceduralMaterialType.Level3HelmetPolymer:
                    SetPbrScalars(mat, 0.35f, 0.50f);
                    break;
            }

            return mat;
        }

        private static void SetPbrScalars(Material mat, float metallic, float smoothness)
        {
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        }

        private static Texture2D GenerateAlbedo(ProceduralMaterialType type, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (float)x / size;
                    float ny = (float)y / size;
                    float n1 = Mathf.PerlinNoise(nx * 6f, ny * 6f);
                    float n2 = Mathf.PerlinNoise(nx * 18f + 5.2f, ny * 18f + 1.3f);
                    float g = n1 * 0.65f + n2 * 0.35f;

                    Color c = type switch
                    {
                        ProceduralMaterialType.MilitaryGrassDirt =>
                            Color.Lerp(new Color(0.22f, 0.27f, 0.16f), new Color(0.36f, 0.31f, 0.20f), g),
                        ProceduralMaterialType.DistressedConcrete =>
                            Color.Lerp(new Color(0.34f, 0.35f, 0.34f), new Color(0.56f, 0.55f, 0.51f), g * 0.9f + (n2 > 0.78f ? -0.15f : 0f)),
                        ProceduralMaterialType.TacticalCamo =>
                            g < 0.36f ? new Color(0.16f, 0.19f, 0.14f) :
                            (g < 0.66f ? new Color(0.29f, 0.31f, 0.22f) : new Color(0.45f, 0.40f, 0.28f)),
                        ProceduralMaterialType.GunmetalSteel =>
                            Color.Lerp(new Color(0.10f, 0.11f, 0.13f), new Color(0.24f, 0.26f, 0.29f), g),
                        _ => Color.Lerp(new Color(0.14f, 0.16f, 0.19f), new Color(0.26f, 0.28f, 0.31f), g)
                    };
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply(true);
            return tex;
        }

        private static Texture2D GenerateNormal(int size, float strength)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            tex.wrapMode = TextureWrapMode.Repeat;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (float)x / size;
                    float ny = (float)y / size;
                    float hL = Mathf.PerlinNoise((nx - 0.01f) * 14f, ny * 14f);
                    float hR = Mathf.PerlinNoise((nx + 0.01f) * 14f, ny * 14f);
                    float hD = Mathf.PerlinNoise(nx * 14f, (ny - 0.01f) * 14f);
                    float hU = Mathf.PerlinNoise(nx * 14f, (ny + 0.01f) * 14f);
                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
                }
            }
            tex.Apply(true);
            return tex;
        }
    }
}
