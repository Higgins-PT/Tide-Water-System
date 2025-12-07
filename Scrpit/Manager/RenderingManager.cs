using System;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace TideWaterSystem
{
    public class RenderingManager : TideSingleton<RenderingManager>
    {
        public OceanConfig oceanConfig;
        public FogConfig fogConfig;
        public VolumeLightConfig volumeLightConfig;
        public Color oceanColor = new Color(0.125f, 0.25f, 0.4f);
        public Color absorptionColor = new Color(0f, 0.2f, 0.35f);
        public bool enableExtremelyLongWaves = true;
        public bool enableVolumeLight = true;
        public float foamBias = 1.2f;
        public float foamExponent = 5f;
        public float foamScale = 2f;
        public float underWaterLightIntensity = 1f;
        public Light mainLight;
        private const float posEps = 1e-4f;
        private const float rotEpsDeg = 0.02f;
        private const float scaleEps = 1e-4f;
        public float oceanDepthLUTMaxDepth = 100f;
        public float fastRayMarchScale = 10;
        public float lightIntensity = 0.3f;
        public Gradient oceanDepthColor;
        public RenderTexture oceanDepthLUT;
        private int _oceanDepthColorHash = int.MinValue;
        private RenderTexture shadowRT;
        private void HandleMainLightTransformChanged(Light light, LightTransformSnapshot prev, LightTransformSnapshot curr)
        {

        }
        private static int ComputeGradientHash(Gradient g)
        {
            if (g == null) return 0;

            unchecked
            {
                int hash = 17;
                hash = hash * 31 + (int)g.mode;
                var cks = g.colorKeys;
                var aks = g.alphaKeys;
                for (int i = 0; i < cks.Length; i++)
                {
                    hash = hash * 31 + Mathf.FloatToHalf(cks[i].time);
                    hash = hash * 31 + Mathf.FloatToHalf(cks[i].color.r);
                    hash = hash * 31 + Mathf.FloatToHalf(cks[i].color.g);
                    hash = hash * 31 + Mathf.FloatToHalf(cks[i].color.b);
                }
                for (int i = 0; i < aks.Length; i++)
                {
                    hash = hash * 31 + Mathf.FloatToHalf(aks[i].time);
                    hash = hash * 31 + Mathf.FloatToHalf(aks[i].alpha);
                }
                return hash;
            }
        }
        private void EnsureOceanDepthLUTUpToDate()
        {
            int hash = ComputeGradientHash(oceanDepthColor);
            if (hash != _oceanDepthColorHash || oceanDepthLUT == null || !oceanDepthLUT.IsCreated())
            {
                _oceanDepthColorHash = hash;
                RebuildOceanDepthLUT();
            }
        }
        private void RebuildOceanDepthLUT()
        {
            const int WIDTH = 256;
            const int HEIGHT = 1;

            oceanDepthLUT = GPUResourceManager.Instance.GetRT($"OceanDepthLut", WIDTH, HEIGHT, RenderTextureFormat.ARGBFloat, TextureWrapMode.Clamp, FilterMode.Bilinear);
            oceanDepthLUT.wrapMode = TextureWrapMode.Clamp;
            oceanDepthLUT.filterMode = FilterMode.Bilinear;
            oceanDepthLUT.anisoLevel = 0;
            if (!oceanDepthLUT.IsCreated()) oceanDepthLUT.Create();
            var tex = new Texture2D(WIDTH, HEIGHT, TextureFormat.RGBAFloat, false, true);
            var cols = new Color[WIDTH];
            for (int x = 0; x < WIDTH; x++)
            {
                float t = x / 255f;
                cols[x] = (oceanDepthColor != null) ? oceanDepthColor.Evaluate(t) : Color.white;
            }
            tex.SetPixels(cols);
            tex.Apply(false, false);

            Graphics.CopyTexture(tex, 0, 0, 0, 0, WIDTH, HEIGHT, oceanDepthLUT, 0, 0, 0, 0);
            DestroyImmediate(tex);
        }
        public void GenerateShadowRT(TideRenderingData tideRenderingData, RenderTexture worldPosRT)
        {
            shadowRT = GPUResourceManager.Instance.GetAdjustableRT("ShadowRT", tideRenderingData.activeRT.width, tideRenderingData.activeRT.height, RenderTextureFormat.RFloat, TextureWrapMode.Clamp, FilterMode.Trilinear, depth: 16); // x = shadow

            CommandBuffer cmd = tideRenderingData.cmd;
            Camera camera = tideRenderingData.camera;
            float near = camera.nearClipPlane;
            float far = camera.farClipPlane;
            Vector4 zBufferParams;
            zBufferParams = new Vector4(-1 + far / near, 1, (-1 + far / near) / far, 1 / far);


            cmd.SetGlobalVector("_CameraPosition", camera.transform.position);
            cmd.SetGlobalVector("_ZBufferParamsP", zBufferParams);
            cmd.SetGlobalMatrix("_ProjectionMatrixInverse", camera.projectionMatrix.inverse);
            cmd.SetGlobalMatrix("_ViewMatrixInverse", camera.cameraToWorldMatrix);
            cmd.SetGlobalMatrix("_ProjectionMatrix", camera.projectionMatrix);
            cmd.SetGlobalMatrix("_ViewMatrix", camera.worldToCameraMatrix);
            cmd.SetGlobalTexture("_DepthRT", tideRenderingData.depthRT);
            cmd.SetGlobalTexture("_WorldPosRT", worldPosRT);
            cmd.SetRenderTarget(shadowRT);
            cmd.ClearRenderTarget(true, true, new Color(0, 0, 0, 0));
            cmd.Blit(null, shadowRT, ResourceManager.Instance.shadowMat);

        }
        private void SetComputeData(TideRenderingData tideRenderingData, ComputeShader oceanRendererCompute, int kernel, RenderTexture worldPosRT)
        {
            tideRenderingData.cmd.SetComputeBufferParam(oceanRendererCompute, kernel, "_PosOffestTex_All", ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.posOffestTex_All);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernel, "_OceanDepthLUT", oceanDepthLUT);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernel, "_NorOffestTex_All", ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.norOffestTex_All);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernel, "_TargetRT", tideRenderingData.targetRT);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernel, "_SkyBoxTex", SkyBoxManager.Instance.cubemap);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernel, "_ActiveRT", tideRenderingData.activeRT);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernel, "_DepthRT", tideRenderingData.depthRT);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernel, "_WorldPosRT", worldPosRT);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernel, "_ShadowRT", shadowRT);
            
            tideRenderingData.cmd.SetComputeVectorArrayParam(oceanRendererCompute, "_OceanRTScale", CommandBufferHelper.ToFloat4Array(oceanConfig.oceanLength.Select(value => oceanConfig.oceanTexSize / value).ToArray(), 12));
            tideRenderingData.cmd.SetComputeVectorArrayParam(oceanRendererCompute, "_OceanHeightLimit", CommandBufferHelper.ToFloat4Array(oceanConfig.oceanHeightLimit, 12));
            tideRenderingData.cmd.SetComputeVectorArrayParam(oceanRendererCompute, "_BufferOffests", CommandBufferHelper.ToFloat4Array(ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.bufferOffests, 12));
            tideRenderingData.cmd.SetComputeFloatParam(oceanRendererCompute, "_FoamBias", foamBias);
            tideRenderingData.cmd.SetComputeFloatParam(oceanRendererCompute, "_FoamExponent", foamExponent);
            tideRenderingData.cmd.SetComputeFloatParam(oceanRendererCompute, "_UnderWaterLightIntensity", underWaterLightIntensity);
            
            tideRenderingData.cmd.SetComputeFloatParam(oceanRendererCompute, "_FoamScale", foamScale);
            DecomposeLight(mainLight, out Color lightColor, out float lightIntensityD);
            tideRenderingData.cmd.SetComputeVectorParam(oceanRendererCompute, "_LightColor", lightColor);
            tideRenderingData.cmd.SetComputeVectorParam(oceanRendererCompute, "_OceanColor", oceanColor);
            tideRenderingData.cmd.SetComputeVectorParam(oceanRendererCompute, "_AbsorptionColor", absorptionColor);
            tideRenderingData.cmd.SetComputeFloatParam(oceanRendererCompute, "_LightIntenstiy", lightIntensityD * lightIntensity);
            tideRenderingData.cmd.SetComputeFloatParam(oceanRendererCompute, "_OceanMaxRefrectDepth", oceanDepthLUTMaxDepth);
            tideRenderingData.cmd.SetComputeFloatParam(oceanRendererCompute, "_FastRMScale", fastRayMarchScale);
            if (mainLight != null)
            {
                tideRenderingData.cmd.SetComputeVectorParam(oceanRendererCompute, "_LightDirection", -mainLight.transform.forward);
            }
            else
            {
                tideRenderingData.cmd.SetComputeVectorParam(oceanRendererCompute, "_LightDirection", new Vector3(1, 1, 1));
            }
            tideRenderingData.cmd.SetComputeIntParam(oceanRendererCompute, "_CascadeCount", enableExtremelyLongWaves ? oceanConfig.oceanCascadeCount - 1 : oceanConfig.oceanCascadeCount);
            tideRenderingData.cmd.SetComputeIntParam(oceanRendererCompute, "_ExLongWave", enableExtremelyLongWaves ? 1 : 0);
            HZBManager.Instance.SetScreenTraceData(tideRenderingData, oceanRendererCompute, kernel, tideRenderingData.camera);
            tideRenderingData.SetScreenSpaceUtilitiesCSData(oceanRendererCompute, kernel);
        }
        public void RenderingVolumeLight(TideRenderingData tideRenderingData, RenderTexture volumeOriginRT)
        {
            if (enableVolumeLight)
            {
                VolumeLight.RenderingVolumeLight(tideRenderingData, volumeLightConfig, mainLight, volumeOriginRT);
            }

        }
        public void RenderingOcean(TideRenderingData tideRenderingData)
        {
            HZBManager.Instance.GenerateHZB(tideRenderingData, tideRenderingData.activeRT);
            DetectMainLightTransformChange();
           
            EnsureOceanDepthLUTUpToDate();
            ComputeShader oceanRendererCompute = ResourceManager.Instance.oceanRendererCompute;
            RenderTexture worldPosRT = GPUResourceManager.Instance.GetAdjustableRT("_WorldPosRT" + tideRenderingData.camera.GetInstanceID(), tideRenderingData.targetRT.width, tideRenderingData.targetRT.height, RenderTextureFormat.ARGBFloat);
            RenderTexture volumeOriginRT = GPUResourceManager.Instance.GetAdjustableRT("_VolumeOriginRT" + tideRenderingData.camera.GetInstanceID(), tideRenderingData.targetRT.width, tideRenderingData.targetRT.height, RenderTextureFormat.ARGBFloat);
            ImageProcessorManager.Instance.SpectrogramGenerator.GetSpectrogramCascade(tideRenderingData, new SpectrogramCascadeData()
            {
                texSize = oceanConfig.oceanTexSize,
                cascadeCount = oceanConfig.oceanCascadeCount,
                frequencyScales = oceanConfig.oceanLength,
				oceanDepth = oceanConfig.oceanDepth,
				fetch = oceanConfig.oceanFetch,
				gammar = 3.3f,
				scale = oceanConfig.oceanScale,
				swellStrength = oceanConfig.oceanSwellStrength,
				windSpeed = oceanConfig.oceanWindSpeed,
				windSpreadScale = oceanConfig.oceanWindSpreadScale,
				time = Time.time,
				windDir = oceanConfig.oceanWindDir,
				compScale = 1f,
            });
            ImageProcessorManager.Instance.SpectrogramGenerator.UpdateNextFrame(tideRenderingData);

            int kernelPositionCompute = oceanRendererCompute.FindKernel("PositionCompute");

            int kernelShadingCompute = oceanRendererCompute.FindKernel("ShadingCompute");
            tideRenderingData.cmd.SetComputeIntParam(oceanRendererCompute, "_TexSize", oceanConfig.oceanTexSize); // tile�ֱ���
            // ==== kernelPositionCompute ====
            SetComputeData(tideRenderingData, oceanRendererCompute, kernelPositionCompute, worldPosRT);
            SetComputeData(tideRenderingData, oceanRendererCompute, kernelShadingCompute, worldPosRT);

            CommandBufferHelper.DispatchCompute_RT(tideRenderingData.cmd, oceanRendererCompute, tideRenderingData.targetRT, kernelPositionCompute, 8);
            GenerateShadowRT(tideRenderingData, worldPosRT);
            tideRenderingData.cmd.SetComputeTextureParam(oceanRendererCompute, kernelShadingCompute, "_VolumeOriginRT", volumeOriginRT);
            fogConfig.SetFogParam(tideRenderingData, oceanRendererCompute, kernelShadingCompute);
            CommandBufferHelper.DispatchCompute_RT(tideRenderingData.cmd, oceanRendererCompute, tideRenderingData.targetRT, kernelShadingCompute, 8);
            RenderingVolumeLight(tideRenderingData, volumeOriginRT);
        }
        public void DecomposeLight(Light mainLight, out Color normalizedColor, out float intensity)
        {
            normalizedColor = Color.white;
            intensity = 0f;

            if (mainLight == null)
                return;
            Color baseColor = mainLight.color;
            if (mainLight.useColorTemperature)
            {
                Color tempRGB = Mathf.CorrelatedColorTemperatureToRGB(mainLight.colorTemperature);
                baseColor *= tempRGB; 
            }
            float cMax = Mathf.Max(baseColor.r, Mathf.Max(baseColor.g, baseColor.b));
            const float EPS = 1e-6f;
            intensity = mainLight.intensity * (cMax > EPS ? cMax : 1f);
            if (cMax > EPS)
                normalizedColor = new Color(baseColor.r / cMax, baseColor.g / cMax, baseColor.b / cMax, 1f);
            else
                normalizedColor = Color.white; 
            if (!Mathf.Approximately(normalizedColor.r, normalizedColor.r)) normalizedColor = Color.white;
            if (float.IsNaN(intensity) || float.IsInfinity(intensity)) intensity = 0f;
        }
        private bool _hasLightSnapshot = false;
        private LightTransformSnapshot _lastLightTf;

        public event Action<Light, LightTransformSnapshot, LightTransformSnapshot> OnMainLightTransformChanged;

        public struct LightTransformSnapshot
        {
            public Vector3 positionWS;
            public Quaternion rotationWS;
            public Vector3 lossyScaleWS;

            public static LightTransformSnapshot Capture(Light light)
            {
                var t = light.transform;
                return new LightTransformSnapshot
                {
                    positionWS = t.position,
                    rotationWS = t.rotation,
                    lossyScaleWS = t.lossyScale
                };
            }
        }

        private void DetectMainLightTransformChange()
        {
            if (mainLight == null) { _hasLightSnapshot = false; return; }

            var curr = LightTransformSnapshot.Capture(mainLight);

            if (!_hasLightSnapshot)
            {
                _lastLightTf = curr;
                _hasLightSnapshot = true;
                mainLight.transform.hasChanged = false;
                return;
            }

            bool changed = false;

            if (mainLight.transform.hasChanged)
            {
                changed = true;
                mainLight.transform.hasChanged = false;
            }
            else
            {
                if ((_lastLightTf.positionWS - curr.positionWS).sqrMagnitude > posEps * posEps)
                    changed = true;

                if (Quaternion.Angle(_lastLightTf.rotationWS, curr.rotationWS) > rotEpsDeg)
                    changed = true;

                Vector3 dScale = new Vector3(
                    Mathf.Abs(_lastLightTf.lossyScaleWS.x - curr.lossyScaleWS.x),
                    Mathf.Abs(_lastLightTf.lossyScaleWS.y - curr.lossyScaleWS.y),
                    Mathf.Abs(_lastLightTf.lossyScaleWS.z - curr.lossyScaleWS.z)
                );
                if (dScale.x > scaleEps || dScale.y > scaleEps || dScale.z > scaleEps)
                    changed = true;
            }

            if (changed)
            {
                var prev = _lastLightTf;
                _lastLightTf = curr;

                HandleMainLightTransformChanged(mainLight, prev, curr);

                OnMainLightTransformChanged?.Invoke(mainLight, prev, curr);
            }
        }
    }
}