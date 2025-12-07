using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace TideWaterSystem
{
    public static class VolumeLight
    {
        static int CalculateMipCount(int width, int height)
        {
            int minDim = Mathf.Min(width, height);
            return 1 + (int)Mathf.Floor(Mathf.Log(minDim, 2));
        }
        static int GetMipSize(int original, int mipLevel)
        {
            return Mathf.Max(1, original >> mipLevel);
        }
        static Vector2Int GetMipDimensions(int width, int height, int mipLevel)
        {
            int w = GetMipSize(width, mipLevel);
            int h = GetMipSize(height, mipLevel);
            return new Vector2Int(w, h);
        }
        public static void RenderingVolumeLight(TideRenderingData tideRenderingData, VolumeLightConfig volumeLightConfig, Light mainLight, RenderTexture volumeOriginRT)
        {
            CommandBuffer cmd = tideRenderingData.cmd;
            Camera cam = tideRenderingData.camera;
            ComputeShader computeShader = ResourceManager.Instance.volumeLight;
            RenderTexture tempRT = GPUResourceManager.Instance.GetAdjustableRT("VolumeTempRT", tideRenderingData.targetRT.width, tideRenderingData.targetRT.height,
                RenderTextureFormat.ARGBFloat, useMipMap: true, mipCount: CalculateMipCount(tideRenderingData.targetRT.width, tideRenderingData.targetRT.height), filterMode: FilterMode.Point, wrapMode: TextureWrapMode.Clamp);
            cmd.Blit(volumeOriginRT, tempRT);
            Vector2Int size = GetMipDimensions(tempRT.width, tempRT.height, volumeLightConfig.mipLevel);
            RenderTexture tempRT2 = GPUResourceManager.Instance.GetAdjustableRT("VolumeTempRT_2", size.x, size.y, RenderTextureFormat.ARGBFloat, wrapMode: TextureWrapMode.Clamp);
            cmd.GenerateMips(tempRT);
            int kernelVolumeLight = computeShader.FindKernel("VolumeLight");
            int kernelHandleResult = computeShader.FindKernel("HandleResult");
            cmd.SetComputeTextureParam(computeShader, kernelVolumeLight, "_TargetRT", tempRT2);
            cmd.SetComputeTextureParam(computeShader, kernelVolumeLight, "_ActiveRT", tempRT);
            cmd.SetComputeTextureParam(computeShader, kernelVolumeLight, "_DepthRT", tideRenderingData.depthRT);
            cmd.SetComputeTextureParam(computeShader, kernelVolumeLight, "_NoiseTex", ResourceManager.Instance.noiseTex_Gaussian_256);
            cmd.SetComputeIntParam(computeShader, "_NoiseTex_Size", ResourceManager.Instance.noiseTex_Gaussian_256.width);
            cmd.SetComputeIntParam(computeShader, "_MipLevel", volumeLightConfig.mipLevel);
            cmd.SetComputeIntParam(computeShader, "_MaxSample", volumeLightConfig.maxSample);
            
            cmd.SetComputeFloatParam(computeShader, "_Density", volumeLightConfig.density);
            cmd.SetComputeFloatParam(computeShader, "_Weight", volumeLightConfig.weight);
            cmd.SetComputeFloatParam(computeShader, "_Decay", volumeLightConfig.decay);
            cmd.SetComputeFloatParam(computeShader, "_Exposure", volumeLightConfig.exposure);
            cmd.SetComputeFloatParam(computeShader, "_Jitter", volumeLightConfig.jitter);
            
            Vector3 lightDir = mainLight.transform.forward; 

            float largeDist = 10000f; 
            Vector3 lightWorldPos = cam.transform.position - lightDir * largeDist;

            Vector3 lightViewportPos = cam.WorldToViewportPoint(lightWorldPos);
            float lightFade = lightViewportPos.z > 0f ? 1f : -1f;
            Vector4 lightScreenPos = new Vector4(lightViewportPos.x * size.x, lightViewportPos.y * size.y, lightViewportPos.z, lightFade);
            cmd.SetComputeVectorParam(computeShader, "_LightScreenPos", lightScreenPos);
            cmd.SetComputeVectorParam(computeShader, "_ComputeSize", new Vector2(tempRT2.width, tempRT2.height));
            CommandBufferHelper.DispatchCompute_RT(cmd, computeShader, tempRT2, kernelVolumeLight, 8);
            cmd.SetComputeTextureParam(computeShader, kernelHandleResult, "_TargetRT", tideRenderingData.targetRT);
            cmd.SetComputeTextureParam(computeShader, kernelHandleResult, "_ActiveRT", tempRT2);
            cmd.SetComputeVectorParam(computeShader, "_ComputeSize", new Vector2(tempRT.width, tempRT.height));
            CommandBufferHelper.DispatchCompute_RT(cmd, computeShader, tempRT, kernelHandleResult, 8);
        }
    }
    [Serializable]
    public class VolumeLightConfig
    {
        public float density = 0.8f;
        public float weight = 0.5f;
        public float decay = 0.9f;
        public float exposure = 0.6f;
        public float jitter = 1f;
        public int mipLevel = 1;
        public int maxSample = 64;
    }
}
