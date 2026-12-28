using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Shadows of the sky's clouds on the ground. For every camera it draws a light cookie from the same cloud
    /// code and settings as the Cozy Dynamic Sky, seen along the sun (or the moon at night), so the ground goes
    /// dark exactly where a cloud covers the sun, and the shadows move with the clouds and the time of day.
    ///
    /// The cookie goes on the light, for URP Lit and other shaders with light cookies, and in shader globals,
    /// for the Cozy shaders (see CozyCloudShadows.hlsl).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SkyController))]
    [AddComponentMenu("Cozy Shaders/Cloud Shadows")]
    public class CloudShadows : MonoBehaviour
    {
        private const string MapShaderName = "Hidden/Cozy Shaders/Cloud Shadow Map";
        private const int CloudCoverPass = 0;
        private const int LightCookiePass = 1;

        [Tooltip("How dark the shadow under a thick cloud is. 0 has no cloud shadows, 1 blocks all the sunlight.")]
        [Range(0f, 1f)]
        [SerializeField] private float strength = 0.7f;
        [Tooltip("Height of the clouds above the world, in meters. It sets the size of the shadows: higher clouds are bigger, and so are their shadows. The clouds look the same size in the sky.")]
        [Min(1f)]
        [SerializeField] private float cloudAltitude = 300f;
        [Tooltip("Width of the area around the camera that has cloud shadows, in meters. Beyond it the sunlight is evenly dimmed.")]
        [Min(10f)]
        [SerializeField] private float areaSize = 1000f;
        [Tooltip("Pixels on each side of the shadow map. Raise it with the Area Size to keep the shadow edges crisp.")]
        [Range(64, 2048)]
        [SerializeField] private int resolution = 512;
        [HideInInspector]
        [SerializeField] private Shader mapShader;

        private SkyController controller;
        private Material mapMaterial;
        private MaterialPropertyBlock mapProperties;
        private CommandBuffer commands;
        private RenderTexture cloudCoverMap;
        private RenderTexture cookie;
        // The light that has the cookie now, to take it off when the sun hands over to the moon.
        private Light cookieLight;

        private static readonly int CloudWorldScale = Shader.PropertyToID("_CozyCloudWorldScale");
        private static readonly int CloudShadowMap = Shader.PropertyToID("_CozyCloudShadowMap");
        private static readonly int CloudShadowMatrix = Shader.PropertyToID("_CozyCloudShadowMatrix");
        private static readonly int CloudShadowEnabled = Shader.PropertyToID("_CozyCloudShadowEnabled");
        private static readonly int MapToWorld = Shader.PropertyToID("_MapToWorld");
        private static readonly int TowardLight = Shader.PropertyToID("_TowardLight");
        private static readonly int GroundHeight = Shader.PropertyToID("_GroundHeight");
        private static readonly int CloudTime = Shader.PropertyToID("_CloudTime");
        private static readonly int CloudCoverMap = Shader.PropertyToID("_CloudCoverMap");
        private static readonly int LastMip = Shader.PropertyToID("_LastMip");
        private static readonly int Strength = Shader.PropertyToID("_Strength");

        private void OnEnable()
        {
            controller = GetComponent<SkyController>();
            mapProperties = new MaterialPropertyBlock();
            commands = new CommandBuffer { name = "Cozy Cloud Shadows" };
            RenderPipelineManager.beginCameraRendering += DrawForCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= DrawForCamera;
            Shader.SetGlobalFloat(CloudShadowEnabled, 0f);
            Shader.SetGlobalFloat(CloudWorldScale, 0f);
            Shader.SetGlobalTexture(CloudShadowMap, null);
            MoveCookieTo(null);
            ReleaseMaps();
            CoreUtils.Destroy(mapMaterial);
            commands?.Release();
            commands = null;
        }

        private void DrawForCamera(ScriptableRenderContext context, Camera camera)
        {
            // Reflection probes keep the map of the last camera; their six faces do not need one each.
            if (camera.cameraType == CameraType.Reflection)
            {
                return;
            }

            Light light = ActiveLight();
            SkyLook look = controller.CurrentLook;
            // Material and prefab previews have their own light and no sky.
            bool hasShadows = camera.cameraType != CameraType.Preview && light != null && strength > 0f
                && look.cloudOpacity > 0f && PrepareMaterial();

            commands.Clear();
            // The sky's clouds are drawn in units of Cloud Height. This many of them fit in one meter.
            // The sky uses it too, to move the clouds overhead as the camera moves below them.
            float worldScale = Mathf.Max(look.cloudHeight, 0.01f) / cloudAltitude;
            commands.SetGlobalFloat(CloudWorldScale, camera.cameraType == CameraType.Preview ? 0f : worldScale);
            commands.SetGlobalFloat(CloudShadowEnabled, hasShadows ? 1f : 0f);
            if (hasShadows)
            {
                PrepareMaps();
                MoveCookieTo(light);
                DrawMap(light.transform, camera.transform.position);
            }
            else if (camera.cameraType != CameraType.Preview)
            {
                MoveCookieTo(null);
            }
            context.ExecuteCommandBuffer(commands);
        }

        private void DrawMap(Transform lightTransform, Vector3 cameraPosition)
        {
            // The map is a square facing the light, with the camera in the middle. URP's light cookies use the
            // same layout, so one texture serves both. The light's own axes include its position and scale.
            Vector3 center = lightTransform.InverseTransformPoint(cameraPosition);
            Matrix4x4 mapToLight = Matrix4x4.TRS(
                new Vector3(center.x - areaSize * 0.5f, center.y - areaSize * 0.5f, center.z),
                Quaternion.identity,
                new Vector3(areaSize, areaSize, 1f));
            Matrix4x4 mapToWorld = lightTransform.localToWorldMatrix * mapToLight;

            UniversalAdditionalLightData lightData = cookieLight.GetUniversalAdditionalLightData();
            lightData.lightCookieSize = new Vector2(areaSize, areaSize);
            lightData.lightCookieOffset = new Vector2(center.x, center.y);

            mapProperties.SetMatrix(MapToWorld, mapToWorld);
            mapProperties.SetVector(TowardLight, -lightTransform.forward);
            mapProperties.SetFloat(GroundHeight, cameraPosition.y);
            // The time URP gives the sky shader's Time node.
            mapProperties.SetFloat(CloudTime, Application.isPlaying ? Time.time : Time.realtimeSinceStartup);
            mapProperties.SetTexture(CloudCoverMap, cloudCoverMap);
            mapProperties.SetFloat(LastMip, cloudCoverMap.mipmapCount - 1);
            mapProperties.SetFloat(Strength, strength);

            commands.SetRenderTarget(cloudCoverMap, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            commands.DrawProcedural(Matrix4x4.identity, mapMaterial, CloudCoverPass, MeshTopology.Triangles, 3, 1, mapProperties);
            commands.GenerateMips(cloudCoverMap);
            commands.SetRenderTarget(cookie, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            commands.DrawProcedural(Matrix4x4.identity, mapMaterial, LightCookiePass, MeshTopology.Triangles, 3, 1, mapProperties);

            commands.SetGlobalTexture(CloudShadowMap, cookie);
            commands.SetGlobalMatrix(CloudShadowMatrix, mapToWorld.inverse);
        }

        /// <summary> The sun while it shines, otherwise the moon. Null when both are off. </summary>
        private Light ActiveLight()
        {
            if (IsShining(controller.SunLight))
            {
                return controller.SunLight;
            }

            return IsShining(controller.MoonLight) ? controller.MoonLight : null;
        }

        private static bool IsShining(Light light)
        {
            return light != null && light.isActiveAndEnabled;
        }

        private void MoveCookieTo(Light light)
        {
            if (cookieLight != null && cookieLight != light && cookieLight.cookie == cookie)
            {
                cookieLight.cookie = null;
            }

            cookieLight = light;
            if (light != null && light.cookie != cookie)
            {
                light.cookie = cookie;
            }
        }

        private bool PrepareMaterial()
        {
            if (mapMaterial != null)
            {
                return true;
            }

            // The reference is filled in when the component is added, and keeps the shader in builds.
            if (mapShader == null)
            {
                mapShader = Shader.Find(MapShaderName);
            }
            if (mapShader == null || !mapShader.isSupported)
            {
                return false;
            }

            mapMaterial = CoreUtils.CreateEngineMaterial(mapShader);
            return true;
        }

        private void PrepareMaps()
        {
            if (cookie != null && cookie.width == resolution && cookie.IsCreated() && cloudCoverMap.IsCreated())
            {
                return;
            }

            MoveCookieTo(null);
            ReleaseMaps();
            cloudCoverMap = CreateMap("Cozy Cloud Cover", withMips: true);
            cookie = CreateMap("Cozy Cloud Shadows", withMips: false);
        }

        private RenderTexture CreateMap(string mapName, bool withMips)
        {
            RenderTexture map = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
            {
                name = mapName,
                // Not saved with the scene, even though the light points at it.
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = withMips,
                autoGenerateMips = false,
            };
            map.Create();
            return map;
        }

        private void ReleaseMaps()
        {
            ReleaseMap(ref cloudCoverMap);
            ReleaseMap(ref cookie);
        }

        private static void ReleaseMap(ref RenderTexture map)
        {
            if (map != null)
            {
                map.Release();
                CoreUtils.Destroy(map);
            }
            map = null;
        }
    }
}
