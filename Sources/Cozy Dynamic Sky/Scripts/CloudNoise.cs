using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// The random values behind the noise of the clouds, in a small texture made once. Computing them in the shader took
    /// four hashes for each octave of each cloud layer, in every pixel of the sky.
    /// </summary>
    internal static class CloudNoise
    {
        // The same as COZY_CLOUDS_NOISE_SIZE in CozyClouds.hlsl.
        private const int Size = 256;

        private static Texture2D texture;

        public static Texture2D Texture
        {
            get
            {
                if (texture == null)
                {
                    texture = Create();
                }
                return texture;
            }
        }

        private static Texture2D Create()
        {
            byte[] values = new byte[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    values[y * Size + x] = (byte)Mathf.RoundToInt(Hash(ToCell(x), ToCell(y)) * 255f);
                }
            }

            // Every texel holds the four corners of its cell, so the shader reads only one.
            Color32[] corners = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                int nextY = (y + 1) % Size;
                for (int x = 0; x < Size; x++)
                {
                    int nextX = (x + 1) % Size;
                    corners[y * Size + x] = new Color32(
                        values[y * Size + x], values[y * Size + nextX],
                        values[nextY * Size + x], values[nextY * Size + nextX]);
                }
            }

            Texture2D result = new Texture2D(Size, Size, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "Cozy Cloud Noise",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            result.SetPixels32(corners);
            result.Apply(updateMipmaps: false, makeNoLongerReadable: true);
#if UNITY_EDITOR
            // Unity forgets the static field when scripts reload, but keeps the texture.
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += () => Object.DestroyImmediate(result);
#endif
            return result;
        }

        /// <summary>
        /// The noise cell a texel stands for: -32 to 223. More of them are positive because the shader shifts the finer
        /// octaves that way.
        /// </summary>
        private static int ToCell(int texel)
        {
            return texel < Size - 32 ? texel : texel - Size;
        }

        /// <summary> The hash the shader used to compute, so the clouds keep their shapes. </summary>
        private static float Hash(float x, float y)
        {
            x = Fraction(x * 123.34f);
            y = Fraction(y * 456.21f);
            float mix = x * (x + 45.32f) + y * (y + 45.32f);
            return Fraction((x + mix) * (y + mix));
        }

        private static float Fraction(float value)
        {
            return value - Mathf.Floor(value);
        }
    }
}
